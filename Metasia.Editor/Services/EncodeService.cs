using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Metasia.Core.Encode;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Abstractions.Notification;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.Services;

public class EncodeService : IEncodeService
{
    private static readonly TimeSpan EncoderDisposeTimeout = TimeSpan.FromSeconds(15);

    private readonly object _gate = new();
    private readonly object _startGate = new();
    private readonly List<IEditorEncoder> _encoders = new();
    private readonly Dictionary<IEditorEncoder, EncodeJobState> _jobs = new();
    private readonly List<EncodeSessionLogEntry> _sessionLog = new();

    private readonly INotificationService _notificationService;
    private readonly ILogger<EncodeService> _logger;

    public int ConcurrentEncodeCount { get; }

    public IReadOnlyList<IEditorEncoder> Encoders
    {
        get
        {
            lock (_gate)
            {
                return _encoders.ToArray();
            }
        }
    }

    public IReadOnlyList<EncodeSessionLogEntry> SessionLog
    {
        get
        {
            lock (_gate)
            {
                return _sessionLog.ToArray();
            }
        }
    }

    public EncodeQueueSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return new EncodeQueueSnapshot(_encoders.ToArray(), _sessionLog.ToArray());
        }
    }

    public event EventHandler<EventArgs> QueueUpdated = delegate { };

    public EncodeService(
        INotificationService notificationService,
        ISettingsService? settingsService = null,
        ILogger<EncodeService>? logger = null)
    {
        _notificationService = notificationService;
        _logger = logger ?? NullLogger<EncodeService>.Instance;

        var configured = settingsService?.CurrentSettings.Editor.MaxConcurrentEncodes ?? 2;
        ConcurrentEncodeCount = Math.Max(1, configured);
    }

    public void QueueEncode(IEditorEncoder encoder, EncodeJobMetadata? metadata = null)
    {
        metadata ??= new EncodeJobMetadata(
            encoder.Name,
            string.Empty,
            string.Empty,
            DateTimeOffset.Now);

        lock (_gate)
        {
            _encoders.Add(encoder);
            _jobs[encoder] = new EncodeJobState(metadata);
            encoder.StatusChanged += EncoderStatusChanged;
            encoder.EncodeCompleted += OnEncodeCompleted;
            encoder.EncodeFailed += OnEncodeFailed;
        }

        QueueUpdated?.Invoke(this, EventArgs.Empty);
        StartWaitingEncoders();
    }

    public void Cancel(IEditorEncoder encoder)
    {
        try
        {
            encoder.CancelRequest();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "エンコードのキャンセル要求に失敗しました。 Encoder={Encoder}", encoder.Name);
            FinalizeJob(encoder, IEncoder.EncoderState.Failed, ex);
            return;
        }

        if (encoder.Status == IEncoder.EncoderState.Waiting)
        {
            FinalizeJob(encoder, IEncoder.EncoderState.Canceled, null);
        }
    }

    public void Delete(IEditorEncoder encoder)
    {
        if (encoder.Status is IEncoder.EncoderState.Waiting or IEncoder.EncoderState.Encoding)
        {
            Cancel(encoder);
            return;
        }

        FinalizeJob(encoder, encoder.Status, null);
    }

    public void ClearQueue()
    {
        foreach (var encoder in Encoders)
        {
            Cancel(encoder);
        }
    }

    private void StartWaitingEncoders()
    {
        lock (_startGate)
        {
            while (true)
            {
                IEditorEncoder? next = null;
                lock (_gate)
                {
                    int encodingCount = _encoders.Count(e => e.Status == IEncoder.EncoderState.Encoding);
                    if (encodingCount >= ConcurrentEncodeCount)
                    {
                        return;
                    }

                    next = _encoders.FirstOrDefault(e =>
                        e.Status == IEncoder.EncoderState.Waiting
                        && _jobs.TryGetValue(e, out var job)
                        && !job.Started);

                    if (next is null)
                    {
                        return;
                    }

                    var nextJob = _jobs[next];
                    nextJob.Started = true;
                    nextJob.StartedAt = DateTimeOffset.Now;
                }

                try
                {
                    next.Start();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "エンコードを開始できませんでした。 Encoder={Encoder}", next.Name);
                    FinalizeJob(next, IEncoder.EncoderState.Failed, ex);
                }
            }
        }
    }

    private void UnsubscribeEncoderEvents(IEditorEncoder encoder)
    {
        encoder.StatusChanged -= EncoderStatusChanged;
        encoder.EncodeCompleted -= OnEncodeCompleted;
        encoder.EncodeFailed -= OnEncodeFailed;
    }

    private void EncoderStatusChanged(object? sender, EventArgs e)
    {
        if (sender is not IEditorEncoder encoder)
        {
            return;
        }

        if (encoder.Status == IEncoder.EncoderState.Canceled)
        {
            FinalizeJob(encoder, IEncoder.EncoderState.Canceled, null);
            return;
        }

        if (encoder.Status is IEncoder.EncoderState.Completed or IEncoder.EncoderState.Failed)
        {
            StartWaitingEncoders();
        }
    }

    private void OnEncodeCompleted(object? sender, EventArgs e)
    {
        if (sender is IEditorEncoder encoder)
        {
            FinalizeJob(encoder, IEncoder.EncoderState.Completed, null);
        }
    }

    private void OnEncodeFailed(object? sender, EventArgs e)
    {
        if (sender is IEditorEncoder encoder)
        {
            var error = (encoder as IEncoderFailureInfo)?.LastError;
            FinalizeJob(encoder, IEncoder.EncoderState.Failed, error);
        }
    }

    private void FinalizeJob(IEditorEncoder encoder, IEncoder.EncoderState result, Exception? error)
    {
        EncodeSessionLogEntry entry;

        lock (_gate)
        {
            if (!_jobs.TryGetValue(encoder, out var job) || job.Finalized)
            {
                return;
            }

            job.Finalized = true;
            _encoders.Remove(encoder);
            UnsubscribeEncoderEvents(encoder);

            var finishedAt = DateTimeOffset.Now;
            var startedAt = job.StartedAt ?? job.Metadata.QueuedAt;
            var failure = error ?? (encoder as IEncoderFailureInfo)?.LastError;

            entry = new EncodeSessionLogEntry(
                job.Metadata.EncoderName,
                job.Metadata.PluginIdentifier,
                job.Metadata.TimelineId,
                encoder.OutputPath,
                job.Metadata.QueuedAt,
                startedAt,
                finishedAt,
                result,
                failure?.Message);
            _sessionLog.Add(entry);
        }

        _ = DisposeEncoderAsync(encoder);
        NotifyResult(entry);
        QueueUpdated?.Invoke(this, EventArgs.Empty);
        StartWaitingEncoders();
    }

    private void NotifyResult(EncodeSessionLogEntry entry)
    {
        var outputFilename = Path.GetFileName(entry.OutputPath);

        switch (entry.Result)
        {
            case IEncoder.EncoderState.Completed:
                _logger.LogInformation("エンコードが完了しました: {OutputPath}", entry.OutputPath);
                _notificationService.ShowSuccess(
                    "エンコード完了",
                    $"{outputFilename} のエンコードが完了しました",
                    () => OpenOutputFolder(entry.OutputPath));
                break;

            case IEncoder.EncoderState.Failed:
                _logger.LogError("エンコードに失敗しました: {OutputPath}", entry.OutputPath);
                var detail = string.IsNullOrWhiteSpace(entry.ErrorMessage)
                    ? "詳細はログを確認してください。"
                    : entry.ErrorMessage!;
                _notificationService.ShowError(
                    "エンコード失敗",
                    $"{outputFilename} のエンコードに失敗しました。\n{detail}");
                break;

            case IEncoder.EncoderState.Canceled:
                _notificationService.ShowInfo(
                    "エンコードキャンセル",
                    $"{outputFilename} のエンコードがキャンセルされました");
                break;
        }
    }

    private async Task DisposeEncoderAsync(IEditorEncoder encoder)
    {
        try
        {
            Task disposeTask = encoder is IAsyncDisposable asyncDisposable
                ? Task.Run(async () => await asyncDisposable.DisposeAsync().ConfigureAwait(false))
                : Task.Run(encoder.Dispose);

            var completed = await Task.WhenAny(disposeTask, Task.Delay(EncoderDisposeTimeout)).ConfigureAwait(false);
            if (completed != disposeTask)
            {
                _logger.LogWarning("エンコーダーの破棄がタイムアウトしました。 Encoder={Encoder}", encoder.Name);
                _ = disposeTask.ContinueWith(
                    t => _ = t.Exception,
                    TaskContinuationOptions.OnlyOnFaulted);
                return;
            }

            await disposeTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "エンコーダーの破棄に失敗しました。 Encoder={Encoder}", encoder.Name);
        }
    }

    private void OpenOutputFolder(string filePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = directory,
                    UseShellExecute = true,
                    Verb = "open"
                });
            }
        }
        catch (Exception ex)
        {
            _notificationService.ShowError(
                "フォルダを開けません",
                $"出力フォルダを開く際にエラーが発生しました。\n{ex}");
        }
    }

    private sealed class EncodeJobState
    {
        public EncodeJobMetadata Metadata { get; }
        public bool Started { get; set; }
        public DateTimeOffset? StartedAt { get; set; }
        public bool Finalized { get; set; }

        public EncodeJobState(EncodeJobMetadata metadata)
        {
            Metadata = metadata;
        }
    }
}

using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Metasia.Core.Encode;
using Metasia.Core.Media;
using Metasia.Core.Render;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Media.Output;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Services.PluginService;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Dialogs;

/// <summary>
/// 動画出力ウィンドウのViewModel
/// </summary>
public class OutputViewModel : ViewModelBase
{

    public ObservableCollection<string> OutputMethodList { get; } = [];

    public int SelectedEncoderIndex
    {
        get => _selectedEncoderIndex;
        set
        {
            if (_selectedEncoderIndex == value)
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _selectedEncoderIndex, value);
            UpdateSelectedEncoderSettings();
        }
    }

    public ObservableCollection<string> TimelineList { get; } = [];

    public int SelectedTimelineIndex
    {
        get => _selectedTimelineIndex;
        set => this.RaiseAndSetIfChanged(ref _selectedTimelineIndex, value);
    }

    public string OutputPath
    {
        get => _outputPath;
        set => this.RaiseAndSetIfChanged(ref _outputPath, value);
    }

    public ObservableCollection<EncoderQueueItemViewModel> OutputHistory { get; } = [];

    public bool HasSelectedPluginSettings => _selectedSettingsView is not null;

    public Control? SelectedSettingsView
    {
        get => _selectedSettingsView;
        private set
        {
            this.RaiseAndSetIfChanged(ref _selectedSettingsView, value);
            this.RaisePropertyChanged(nameof(HasSelectedPluginSettings));
        }
    }

    public ICommand SelectOutputPathCommand { get; }
    public ICommand OutputCommand { get; }
    public ICommand CancelCommand { get; }

    public Action? CancelAction { get; set; }

    private int _selectedEncoderIndex = 0;

    private readonly List<OutputEncoderEntry> _encoders = [];
    private int _selectedTimelineIndex = 0;
    private string _outputPath = string.Empty;
    private readonly IProjectState _projectState;
    private readonly MediaAccessorRouter _mediaAccessorRouter;
    private readonly IFileDialogService _fileDialogService;
    private readonly MediaOutputRegistry _mediaOutputRegistry;
    private readonly IEncodeService _encodeService;
    private readonly IRenderSurfaceFactory _renderSurfaceFactory;
    private readonly ILogger<OutputViewModel> _logger;
    private readonly INotificationService _notificationService;
    private readonly EventHandler<EventArgs> _queueUpdatedHandler;
    private IMediaOutputSettings? _selectedSettings;
    private Control? _selectedSettingsView;
    private bool _disposed;

    public OutputViewModel(
        IProjectState projectState,
        MediaAccessorRouter mediaAccessorRouter,
        IFileDialogService fileDialogService,
        MediaOutputRegistry mediaOutputRegistry,
        IEncodeService encodeService,
        INotificationService notificationService,
        IRenderSurfaceFactory renderSurfaceFactory,
        ILogger<OutputViewModel>? logger = null
    )
    {
        _projectState = projectState;
        _mediaAccessorRouter = mediaAccessorRouter;
        _fileDialogService = fileDialogService;
        _mediaOutputRegistry = mediaOutputRegistry;
        _encodeService = encodeService;
        _notificationService = notificationService;
        _renderSurfaceFactory = renderSurfaceFactory;
        _logger = logger ?? NullLogger<OutputViewModel>.Instance;
        _queueUpdatedHandler = (_, _) => QueueUpdated();

        CancelCommand = ReactiveCommand.Create(Cancel);
        SelectOutputPathCommand = ReactiveCommand.CreateFromTask(SelectOutputPathExecuteAsync);
        OutputCommand = ReactiveCommand.Create(OutputExecute);

        LoadEncoders();

        _projectState.ProjectLoaded += UIReflesh;
        _projectState.ProjectClosed += UIReflesh;
        _projectState.TimelineChanged += UIReflesh;

        _encodeService.QueueUpdated += _queueUpdatedHandler;

        UIReflesh();
        QueueUpdated();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposed = true;
            _projectState.ProjectLoaded -= UIReflesh;
            _projectState.ProjectClosed -= UIReflesh;
            _projectState.TimelineChanged -= UIReflesh;
            _encodeService.QueueUpdated -= _queueUpdatedHandler;
            DisposeSelectedSettings();
        }

        base.Dispose(disposing);
    }

    private void LoadEncoders()
    {
        DisposeSelectedSettings();
        _encoders.Clear();
        foreach (var plugin in _mediaOutputRegistry.GetRegisteredPlugins())
        {
            _encoders.Add(new OutputEncoderEntry(
                plugin.Name,
                plugin.Identity.Identifier,
                plugin.SupportedExtensions,
                plugin));
        }
        var sequentialImagesFactory = new SequentialImagesEncoderFactory();
        _encoders.Add(new OutputEncoderEntry(
            sequentialImagesFactory.Name,
            "標準",
            sequentialImagesFactory.SupportedExtensions,
            sequentialImagesFactory));

        OutputMethodList.Clear();
        foreach (var encoderInfo in _encoders)
        {
            OutputMethodList.Add(encoderInfo.DisplayName);
        }

        if (_encoders.Count == 0)
        {
            SelectedEncoderIndex = -1;
            return;
        }

        if (SelectedEncoderIndex < 0 || SelectedEncoderIndex >= _encoders.Count)
        {
            _selectedEncoderIndex = 0;
        }

        UpdateSelectedEncoderSettings();
    }

    private void UIReflesh()
    {
        TimelineList.Clear();
        if (_projectState.CurrentProject is null) return;

        foreach (var timeline in _projectState.CurrentProject.Timelines)
        {
            TimelineList.Add(timeline.Id);
        }
    }

    private async Task SelectOutputPathExecuteAsync()
    {
        if (SelectedEncoderIndex >= _encoders.Count) return;
        var allowExtensions = _encoders[SelectedEncoderIndex].SupportedExtensions;
        var result = await _fileDialogService.SaveFileDialogAsync("出力先を選択", allowExtensions);
        if (result is null) return;

        OutputPath = result.Path?.LocalPath ?? "";
    }

    private void QueueUpdated()
    {
        if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
        {
            RebuildQueue();
            return;
        }

        Dispatcher.UIThread.Post(RebuildQueue);
    }

    private void RebuildQueue()
    {
        if (_disposed)
        {
            return;
        }

        foreach (var item in OutputHistory)
        {
            item.Dispose();
        }

        OutputHistory.Clear();

        var snapshot = _encodeService.GetSnapshot();
        foreach (var item in snapshot.Encoders)
        {
            OutputHistory.Add(new EncoderQueueItemViewModel(item, _encodeService));
        }

        for (int i = snapshot.SessionLog.Count - 1; i >= 0; i--)
        {
            OutputHistory.Add(new EncoderQueueItemViewModel(snapshot.SessionLog[i]));
        }
    }

    private void OutputExecute()
    {
        if (_encoders is null || _encoders.Count == 0)
        {
            _logger.LogWarning("利用可能なエンコーダーがありません。");
            _notificationService.ShowError("出力失敗", "利用可能なエンコーダーがありません。");
            return;
        }

        if (SelectedEncoderIndex < 0 || SelectedEncoderIndex >= _encoders.Count)
        {
            _logger.LogWarning("出力方式の選択が範囲外です。 SelectedIndex={SelectedIndex}, EncoderCount={EncoderCount}", SelectedEncoderIndex, _encoders.Count);
            _notificationService.ShowError("出力失敗", "出力方式の選択が不正です。");
            return;
        }

        if (_projectState.CurrentProject is null)
        {
            _logger.LogWarning("出力するプロジェクトが開かれていません。");
            _notificationService.ShowError("出力失敗", "出力するプロジェクトが開かれていません。");
            return;
        }

        var encoderInfo = _encoders[SelectedEncoderIndex];
        var project = _projectState.CurrentProject.CreateMetasiaProject();

        if (project.Timelines is null || project.Timelines.Count == 0)
        {
            _logger.LogWarning("プロジェクトにタイムラインがありません。");
            _notificationService.ShowError("出力失敗", "出力可能なタイムラインがありません。");
            return;
        }

        if (SelectedTimelineIndex < 0 || SelectedTimelineIndex >= project.Timelines.Count)
        {
            _logger.LogWarning("タイムラインの選択が範囲外です。 SelectedIndex={SelectedIndex}, TimelineCount={TimelineCount}", SelectedTimelineIndex, project.Timelines.Count);
            _notificationService.ShowError("出力失敗", "タイムラインの選択が不正です。");
            return;
        }

        if (string.IsNullOrWhiteSpace(OutputPath))
        {
            _logger.LogWarning("出力先が指定されていません。");
            _notificationService.ShowError("出力失敗", "出力先を指定してください。");
            return;
        }

        if (encoderInfo.IsPlugin && _selectedSettings is null)
        {
            _logger.LogWarning("出力プラグインの設定が初期化されていません。");
            _notificationService.ShowError("出力失敗", "出力設定を初期化できませんでした。");
            return;
        }

        IEditorEncoder? encoder = null;
        try
        {
            encoder = encoderInfo.CreateEncoder(_selectedSettings);
            encoder.SurfaceFactory = _renderSurfaceFactory;
            var timeline = project.Timelines[SelectedTimelineIndex];
            var imageFileAccessor = _mediaAccessorRouter;
            var videoFileAccessor = _mediaAccessorRouter;
            var projectPath = GetProjectPath();
            encoder.Initialize(new EncodeRequest(
                project.Info,
                timeline,
                project.Timelines,
                imageFileAccessor,
                videoFileAccessor,
                (videoFileAccessor as IAudioFileAccessor)!,
                projectPath,
                OutputPath));
            _encodeService.QueueEncode(
                encoder,
                new EncodeJobMetadata(encoderInfo.Name, encoderInfo.OriginName, timeline.Id, DateTimeOffset.Now));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "エンコードを開始できませんでした。");
            DisposeEncoderQuietly(encoder);
            _notificationService.ShowError("出力失敗", $"出力処理を開始できませんでした。\n{ex.Message}");
        }
    }

    private static void DisposeEncoderQuietly(IEditorEncoder? encoder)
    {
        if (encoder is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (encoder is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    encoder.Dispose();
                }
            }
            catch
            {
            }
        });
    }

    private string GetProjectPath()
    {
        var project = _projectState.CurrentProject;
        if (project?.ProjectFilePath is not null)
        {
            return Path.GetDirectoryName(project.ProjectFilePath) ?? Directory.GetCurrentDirectory();
        }
        if (!string.IsNullOrEmpty(OutputPath))
        {
            return Path.GetDirectoryName(OutputPath) ?? Directory.GetCurrentDirectory();
        }
        return Directory.GetCurrentDirectory();
    }

    private void Cancel()
    {
        CancelAction?.Invoke();
    }

    private void UpdateSelectedEncoderSettings()
    {
        DisposeSelectedSettings();

        if (SelectedEncoderIndex < 0 || SelectedEncoderIndex >= _encoders.Count)
        {
            return;
        }

        var entry = _encoders[SelectedEncoderIndex];
        try
        {
            _selectedSettings = entry.CreateSettings();
            SelectedSettingsView = entry.CreateSettingsView(_selectedSettings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "出力設定を初期化できませんでした。");
            if (_selectedSettings is IDisposable disposableSettings)
            {
                disposableSettings.Dispose();
            }

            _selectedSettings = null;
            SelectedSettingsView = null;
            _notificationService.ShowError("出力設定エラー", $"出力設定を初期化できませんでした。\n{ex.Message}");
        }
    }

    private void DisposeSelectedSettings()
    {
        if (_selectedSettingsView is IDisposable disposableView)
        {
            disposableView.Dispose();
        }

        if (_selectedSettings is IDisposable disposableSettings)
        {
            disposableSettings.Dispose();
        }

        _selectedSettings = null;
        SelectedSettingsView = null;
    }
}

internal sealed class OutputEncoderEntry
{
    public string Name { get; }
    public string OriginName { get; }
    public string[] SupportedExtensions { get; }
    public bool IsPlugin => _plugin is not null;

    public OutputEncoderEntry(string name, string originName, string[] supportedExtensions, IMediaOutputPlugin plugin)
    {
        Name = name;
        OriginName = originName;
        SupportedExtensions = supportedExtensions;
        _plugin = plugin;
    }

    public OutputEncoderEntry(string name, string originName, string[] supportedExtensions, IEditorEncoderFactory factory)
    {
        Name = name;
        OriginName = originName;
        SupportedExtensions = supportedExtensions;
        _factory = factory;
    }

    public string DisplayName => $"{Name} ({OriginName})";

    private readonly IMediaOutputPlugin? _plugin;
    private readonly IEditorEncoderFactory? _factory;

    public IMediaOutputSettings? CreateSettings()
    {
        return _plugin?.CreateSettings();
    }

    public Control? CreateSettingsView(IMediaOutputSettings? settings)
    {
        if (_plugin is null || settings is null)
        {
            return null;
        }

        return _plugin.CreateSettingsView(settings);
    }

    public IEditorEncoder CreateEncoder(IMediaOutputSettings? settings)
    {
        if (_factory is not null)
        {
            return _factory.CreateEncoder();
        }

        if (_plugin is null)
        {
            throw new InvalidOperationException("出力プラグインが設定されていません。");
        }

        if (settings is null)
        {
            throw new InvalidOperationException("出力設定が初期化されていません。");
        }

        IMediaOutputSession? session = null;
        try
        {
            session = _plugin.CreateSession(settings);
            if (session is null)
            {
                throw new InvalidOperationException("出力セッションを生成できませんでした。");
            }

            var encoder = session.CreateEncoderInstance();
            if (encoder is null)
            {
                throw new InvalidOperationException("エンコーダーを生成できませんでした。");
            }

            return new SessionPluginEncoder(Name, SupportedExtensions, encoder, session);
        }
        catch
        {
            if (session is not null)
            {
                DisposeSessionQuietly(session);
            }

            throw;
        }
    }

    private static void DisposeSessionQuietly(IMediaOutputSession session)
    {
        try
        {
            session.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
        }
        catch
        {
        }
    }
}

internal sealed class SessionPluginEncoder : IEditorEncoder, IEncoderFailureInfo, IAsyncDisposable
{
    public string Name { get; private set; }
    public string[] SupportedExtensions { get; private set; }
    public double ProgressRate { get; private set; }
    public IEncoder.EncoderState Status { get; private set; }
    public string OutputPath { get; private set; } = string.Empty;

    public Exception? LastError => _encoder.LastError;

    public IRenderSurfaceFactory? SurfaceFactory
    {
        get => _encoder.SurfaceFactory;
        set => _encoder.SurfaceFactory = value;
    }

    public event EventHandler<EventArgs> StatusChanged = delegate { };
    public event EventHandler<EventArgs> EncodeStarted = delegate { };
    public event EventHandler<EventArgs> EncodeCompleted = delegate { };
    public event EventHandler<EventArgs> EncodeFailed = delegate { };

    private readonly EncoderBase _encoder;
    private readonly IMediaOutputSession _session;
    private readonly EventHandler<EventArgs> _onStatusChanged;
    private readonly EventHandler<EventArgs> _onEncodeStarted;
    private readonly EventHandler<EventArgs> _onEncodeCompleted;
    private readonly EventHandler<EventArgs> _onEncodeFailed;
    private bool _disposed;

    public SessionPluginEncoder(string name, string[] supportedExtensions, EncoderBase encoder, IMediaOutputSession session)
    {
        _encoder = encoder;
        _session = session;

        Name = name;
        SupportedExtensions = supportedExtensions;

        _onStatusChanged = (_, _) => OnStatusChanged();
        _onEncodeStarted = (_, e) => EncodeStarted.Invoke(this, e);
        _onEncodeCompleted = (_, e) => EncodeCompleted.Invoke(this, e);
        _onEncodeFailed = (_, e) => EncodeFailed.Invoke(this, e);

        _encoder.StatusChanged += _onStatusChanged;
        _encoder.EncodeStarted += _onEncodeStarted;
        _encoder.EncodeCompleted += _onEncodeCompleted;
        _encoder.EncodeFailed += _onEncodeFailed;
    }

    public void Initialize(EncodeRequest request)
    {
        OutputPath = request.OutputPath;
        _encoder.Initialize(request);
    }

    public void CancelRequest()
    {
        _encoder.CancelRequest();
    }

    public void Start()
    {
        _encoder.Start();
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _encoder.StatusChanged -= _onStatusChanged;
        _encoder.EncodeStarted -= _onEncodeStarted;
        _encoder.EncodeCompleted -= _onEncodeCompleted;
        _encoder.EncodeFailed -= _onEncodeFailed;

        try
        {
            await DisposeWithTimeoutAsync(
                () => Task.Run(() => _encoder.Dispose()),
                TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        finally
        {
            await DisposeWithTimeoutAsync(
                async () => await _session.DisposeAsync().ConfigureAwait(false),
                TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }

    private static async Task DisposeWithTimeoutAsync(Func<Task> dispose, TimeSpan timeout)
    {
        var task = dispose();
        var completed = await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false);
        if (completed == task)
        {
            await task.ConfigureAwait(false);
            return;
        }

        _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
    }

    private void OnStatusChanged()
    {
        ProgressRate = _encoder.ProgressRate;
        Status = _encoder.Status;
        StatusChanged.Invoke(this, EventArgs.Empty);
    }
}

public class EncoderQueueItemViewModel : ViewModelBase
{
    public string QueueText
    {
        get => _queueText;
        set => this.RaiseAndSetIfChanged(ref _queueText, value);
    }

    public double Progress
    {
        get => _progress;
        set => this.RaiseAndSetIfChanged(ref _progress, value);
    }

    public bool CanCancel
    {
        get => _canCancel;
        private set => this.RaiseAndSetIfChanged(ref _canCancel, value);
    }

    public ICommand CancelCommand { get; }

    private string _queueText = string.Empty;
    private double _progress = 0;
    private bool _canCancel = false;

    private readonly IEditorEncoder? _encoder;
    private readonly IEncodeService? _encodeService;
    private readonly EventHandler<EventArgs>? _onStatusChanged;

    public EncoderQueueItemViewModel(IEditorEncoder encoder, IEncodeService encodeService)
    {
        _encoder = encoder;
        _encodeService = encodeService;
        _onStatusChanged = (sender, e) => UpdateProgress();
        _encoder.StatusChanged += _onStatusChanged;
        CancelCommand = ReactiveCommand.Create(CancelEncode);
        UpdateProgress();
    }

    public EncoderQueueItemViewModel(EncodeSessionLogEntry entry)
    {
        Progress = entry.Result == IEncoder.EncoderState.Completed ? 1 : 0;
        CanCancel = false;
        QueueText = $"{entry.EncoderName} {entry.Result} {Path.GetFileName(entry.OutputPath)}";
        CancelCommand = ReactiveCommand.Create(() => { });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _encoder is not null && _onStatusChanged is not null)
        {
            _encoder.StatusChanged -= _onStatusChanged;
        }
        base.Dispose(disposing);
    }

    private void UpdateProgress()
    {
        if (_encoder is null)
        {
            return;
        }

        if (Application.Current is not null && !Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(UpdateProgress);
            return;
        }

        Progress = _encoder.ProgressRate;
        CanCancel = _encoder.Status is IEncoder.EncoderState.Waiting or IEncoder.EncoderState.Encoding;
        var outputFilename = Path.GetFileName(_encoder.OutputPath);
        QueueText = _encoder.Name + " " + _encoder.Status.ToString() + " " + outputFilename;
    }

    private void CancelEncode()
    {
        if (_encoder is null || _encodeService is null)
        {
            return;
        }

        _encodeService.Cancel(_encoder);
    }
}

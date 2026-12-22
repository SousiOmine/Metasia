using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Metasia.Core.Media;
using Metasia.Editor.Models.Media.StandardInput;
using Metasia.Editor.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;

namespace Metasia.Editor.Models.Media;

public class MediaAccessorRouter : IImageFileAccessor, IVideoFileAccessor, IAudioFileAccessor, IDisposable
{
    public const string StdInputAccessorId = "builtin.stdinput";
    public const string StdInputAccessorDisplayName = "Standard Input";

    private readonly object _accessorLock = new();
    private readonly List<RegisteredAccessor> _registeredAccessors = [];
    private volatile RegisteredAccessor[] _orderedAccessors = [];
    private readonly List<string> _lastPriorityOrder = [];
    private static readonly TimeSpan FailureLogInterval = TimeSpan.FromSeconds(30);
    private const int MaxFailureLogEntries = 1024;

    private readonly ISettingsService _settingsService;
    private readonly ILogger<MediaAccessorRouter> _logger;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastFailureLogTimes = new(StringComparer.Ordinal);
    private bool _disposed;

    public IReadOnlyList<IMediaAccessor> Accessors => _orderedAccessors.Select(x => x.Accessor).ToList();

    public MediaAccessorRouter(ISettingsService settingsService, ILogger<MediaAccessorRouter>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(settingsService);

        _settingsService = settingsService;
        _logger = logger ?? NullLogger<MediaAccessorRouter>.Instance;

        RegisterAccessor(StdInputAccessorId, StdInputAccessorDisplayName, new StdInput());
        ApplyPriorityOrder(settingsService.CurrentSettings.Editor.MediaAccessorPriorityOrder);
        settingsService.SettingsChanged += OnSettingsChanged;
    }

    private void OnSettingsChanged()
    {
        ApplyPriorityOrder(_settingsService.CurrentSettings.Editor.MediaAccessorPriorityOrder);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _settingsService.SettingsChanged -= OnSettingsChanged;
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    public async Task<ImageFileAccessorResult> GetImageAsync(string path)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is not IImageFileAccessor imageAccessor)
            {
                continue;
            }

            try
            {
                var result = await imageAccessor.GetImageAsync(path);
                if (result.IsSuccessful)
                {
                    ClearFailureLog("画像", path);
                    return result;
                }

                errors.Add(DescribeFailure(entry.DisplayName, result.ErrorMessage));
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.DisplayName}: {ex}");
            }
        }

        LogFailure("画像", path, errors);
        return new ImageFileAccessorResult { IsSuccessful = false, Image = null, ErrorMessage = BuildErrorMessage(errors) };
    }

    public async Task<VideoFileAccessorResult> GetImageAsync(string path, TimeSpan time)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is not IVideoFileAccessor videoAccessor)
            {
                continue;
            }

            try
            {
                var result = await videoAccessor.GetImageAsync(path, time);
                if (result.IsSuccessful)
                {
                    ClearFailureLog("動画", path);
                    return result;
                }

                errors.Add(DescribeFailure(entry.DisplayName, result.ErrorMessage));
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.DisplayName}: {ex}");
            }
        }

        LogFailure("動画", path, errors);
        return new VideoFileAccessorResult { IsSuccessful = false, Image = null, ErrorMessage = BuildErrorMessage(errors) };
    }

    public async Task<VideoFileAccessorResult> GetImageAsync(string path, int frame)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is not IVideoFileAccessor videoAccessor)
            {
                continue;
            }

            try
            {
                var result = await videoAccessor.GetImageAsync(path, frame);
                if (result.IsSuccessful)
                {
                    ClearFailureLog("動画", path);
                    return result;
                }

                errors.Add(DescribeFailure(entry.DisplayName, result.ErrorMessage));
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.DisplayName}: {ex}");
            }
        }

        LogFailure("動画", path, errors);
        return new VideoFileAccessorResult { IsSuccessful = false, Image = null, ErrorMessage = BuildErrorMessage(errors) };
    }

    public async Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is not IAudioFileAccessor audioAccessor)
            {
                continue;
            }

            try
            {
                var result = await audioAccessor.GetAudioAsync(path, startTime, duration);
                if (result.IsSuccessful)
                {
                    ClearFailureLog("音声", path);
                    return result;
                }

                errors.Add(DescribeFailure(entry.DisplayName, result.ErrorMessage));
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.DisplayName}: {ex}");
            }
        }

        LogFailure("音声", path, errors);
        return new AudioFileAccessorResult { IsSuccessful = false, Chunk = null, ErrorMessage = BuildErrorMessage(errors) };
    }

    public async Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is not IAudioFileAccessor audioAccessor)
            {
                continue;
            }

            try
            {
                var result = await audioAccessor.GetAudioBySampleAsync(path, startSample, sampleCount, sampleRate);
                if (result.IsSuccessful)
                {
                    ClearFailureLog("音声", path);
                    return result;
                }

                errors.Add(DescribeFailure(entry.DisplayName, result.ErrorMessage));
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.DisplayName}: {ex}");
            }
        }

        LogFailure("音声", path, errors);
        return new AudioSampleResult { IsSuccessful = false, Chunk = null, ErrorMessage = BuildErrorMessage(errors) };
    }

    public async Task<MediaInfoResult?> GetMediaInfoAsync(string path)
    {
        var errors = new List<string>();

        foreach (var entry in _orderedAccessors)
        {
            if (entry.Accessor is IVideoFileAccessor videoAccessor)
            {
                try
                {
                    var result = await videoAccessor.GetVideoMediaInfoAsync(path);
                    if (result?.IsSuccessful == true)
                    {
                        ClearFailureLog("メディア情報", path);
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"{entry.DisplayName}: {ex}");
                }
            }

            if (entry.Accessor is IAudioFileAccessor audioAccessor)
            {
                try
                {
                    var result = await audioAccessor.GetAudioMediaInfoAsync(path);
                    if (result?.IsSuccessful == true)
                    {
                        ClearFailureLog("メディア情報", path);
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"{entry.DisplayName}: {ex}");
                }
            }
        }

        LogFailure("メディア情報", path, errors);
        return null;
    }

    private void LogFailure(string kind, string path, IReadOnlyList<string> errors)
    {
        var key = $"{kind}|{path}";
        var now = DateTimeOffset.UtcNow;

        if (_lastFailureLogTimes.TryGetValue(key, out var last) && now - last < FailureLogInterval)
        {
            return;
        }

        if (_lastFailureLogTimes.Count >= MaxFailureLogEntries)
        {
            _lastFailureLogTimes.Clear();
        }

        _lastFailureLogTimes[key] = now;

        var detail = errors.Count == 0
            ? "利用可能なアクセサーがありません。"
            : string.Join(" / ", errors);

        _logger.LogWarning("{Kind}の読み込みに失敗しました。パス: {Path} 詳細: {Detail}", kind, path, detail);
    }

    private void ClearFailureLog(string kind, string path)
    {
        _lastFailureLogTimes.TryRemove($"{kind}|{path}", out _);
    }

    private static string DescribeFailure(string displayName, string? errorMessage)
    {
        return string.IsNullOrWhiteSpace(errorMessage)
            ? displayName
            : $"{displayName}: {errorMessage}";
    }

    private static string? BuildErrorMessage(IReadOnlyList<string> errors)
    {
        return errors.Count == 0 ? null : string.Join(" / ", errors);
    }

    Task<VideoMediaInfoResult?> IVideoFileAccessor.GetVideoMediaInfoAsync(string path) => Task.FromResult<VideoMediaInfoResult?>(null);

    Task<AudioMediaInfoResult?> IAudioFileAccessor.GetAudioMediaInfoAsync(string path) => Task.FromResult<AudioMediaInfoResult?>(null);

    public void RegisterAccessor(string id, string displayName, IMediaAccessor accessor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(accessor);

        lock (_accessorLock)
        {
            var existingIndex = _registeredAccessors.FindIndex(x => string.Equals(x.Id, id, StringComparison.Ordinal));
            if (existingIndex >= 0)
            {
                _registeredAccessors[existingIndex] = new RegisteredAccessor(id, displayName, accessor);
            }
            else
            {
                _registeredAccessors.Add(new RegisteredAccessor(id, displayName, accessor));
            }

            RebuildOrderedAccessors();
        }
    }

    public void UnregisterAccessor(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_accessorLock)
        {
            var removed = _registeredAccessors.RemoveAll(x => string.Equals(x.Id, id, StringComparison.Ordinal));
            if (removed > 0)
            {
                RebuildOrderedAccessors();
            }
        }
    }

    public void ApplyPriorityOrder(IReadOnlyList<string>? orderedIds)
    {
        lock (_accessorLock)
        {
            _lastPriorityOrder.Clear();
            if (orderedIds is not null)
            {
                _lastPriorityOrder.AddRange(orderedIds);
            }

            RebuildOrderedAccessors();
        }
    }

    public IReadOnlyList<MediaAccessorInfo> GetRegisteredAccessorInfos()
    {
        lock (_accessorLock)
        {
            return new ReadOnlyCollection<MediaAccessorInfo>(
                _registeredAccessors.Select(x => new MediaAccessorInfo(x.Id, x.DisplayName)).ToList());
        }
    }

    private void RebuildOrderedAccessors()
    {
        var ordered = new List<RegisteredAccessor>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var byId = _registeredAccessors.ToDictionary(x => x.Id, x => x, StringComparer.Ordinal);

        foreach (var id in _lastPriorityOrder)
        {
            if (!seen.Add(id))
            {
                continue;
            }

            if (byId.TryGetValue(id, out var accessor))
            {
                ordered.Add(accessor);
            }
        }

        foreach (var accessor in _registeredAccessors)
        {
            if (seen.Add(accessor.Id))
            {
                ordered.Add(accessor);
            }
        }

        _orderedAccessors = ordered.ToArray();
    }

    private sealed record RegisteredAccessor(string Id, string DisplayName, IMediaAccessor Accessor);
}

public sealed record MediaAccessorInfo(string Id, string DisplayName);

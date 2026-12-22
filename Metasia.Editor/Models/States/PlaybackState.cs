using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;
using System.Collections.Generic;
using Avalonia.Threading;
using Metasia.Core.Objects;
using Metasia.Core.Render.Cache;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Services.Audio;

namespace Metasia.Editor.Models.States;

public class PlaybackState : IPlaybackState
{
    public int CurrentFrame
    {
        get => _currentFrame;
        private set
        {
            if (_currentFrame != value)
            {
                _currentFrame = value;
                if (PlaybackFrameChanged is { } frameChanged)
                {
                    frameChanged(this, new PlaybackEventArgs(_currentFrame));
                }
            }
        }
    }

    public bool IsPlaying { get; private set; }

    /// <summary>
    /// プロジェクト情報が無い場合に使用する既定のサンプリングレート（Hz）
    /// </summary>
    public const int DefaultSamplingRate = 44100;

    /// <summary>
    /// プロジェクト情報が無い場合に使用する既定の音声チャンネル数
    /// </summary>
    public const int DefaultAudioChannels = 2;

    /// <summary>
    /// プレビュー再生時のサンプリングレート（Hz）。プロジェクトの設定に従う
    /// </summary>
    public int SamplingRate
    {
        get
        {
            var samplingRate = _projectState.CurrentProjectInfo?.AudioSamplingRate ?? 0;
            return samplingRate > 0 ? samplingRate : DefaultSamplingRate;
        }
    }

    /// <summary>
    /// プレビュー再生時の音声チャンネル数。プロジェクトの設定に従う
    /// </summary>
    public int AudioChannels
    {
        get
        {
            var audioChannels = _projectState.CurrentProjectInfo?.AudioChannels ?? 0;
            return audioChannels > 0 ? audioChannels : DefaultAudioChannels;
        }
    }

    public IRenderImageCache? ImageCache { get; private set; }

    public event EventHandler<PlaybackEventArgs>? PlaybackStarted;
    public event EventHandler<PlaybackEventArgs>? PlaybackPaused;
    public event EventHandler<PlaybackEventArgs>? PlaybackSeeked;

    public event EventHandler<PlaybackEventArgs>? PlaybackFrameChanged;
    public event EventHandler<PlaybackEventArgs>? ReRenderingRequested;
    private readonly IProjectState _projectState;
    private readonly IAudioPlaybackService _audioPlaybackService;
    private readonly MediaAccessorRouter _mediaAccessorRouter;
    private readonly ILogger<PlaybackState> _logger;

    private int _currentFrame;

    private DispatcherTimer? timer;
    private readonly Stopwatch _playbackStopwatch = new();
    private int _frameAtPlaybackStart;

    public PlaybackState(
        IProjectState projectState,
        IAudioPlaybackService audioPlaybackService,
        MediaAccessorRouter mediaAccessorRouter,
        ILogger<PlaybackState>? logger = null)
    {
        CurrentFrame = 0;
        IsPlaying = false;
        _projectState = projectState ?? throw new ArgumentNullException(nameof(projectState));
        _audioPlaybackService = audioPlaybackService ?? throw new ArgumentNullException(nameof(audioPlaybackService));
        _mediaAccessorRouter = mediaAccessorRouter ?? throw new ArgumentNullException(nameof(mediaAccessorRouter));
        _logger = logger ?? NullLogger<PlaybackState>.Instance;

        ImageCache = new LruImageCache(1000);
    }

    public void Pause()
    {
        StopPlaybackTimer();
        IsPlaying = false;
        _audioPlaybackService.Pause();
        _playbackStopwatch.Reset();
        if (PlaybackPaused is { } paused)
        {
            paused(this, new PlaybackEventArgs(CurrentFrame));
        }
    }

    public void Play()
    {
        if (_projectState.CurrentProjectInfo is null || _projectState.CurrentTimeline is null)
        {
            _logger.LogWarning("プロジェクトまたはタイムラインが未準備のため再生を開始できません。");
            return;
        }

        StopPlaybackTimer();

        try
        {
            _frameAtPlaybackStart = CurrentFrame;
            _playbackStopwatch.Restart();

            timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(5)
            };
            timer.Tick += Timer_Tick;
            timer.Start();

            IsPlaying = true;
            if (PlaybackStarted is { } started)
            {
                started(this, new PlaybackEventArgs(CurrentFrame));
            }

            int samplingRate = SamplingRate;
            int audioChannels = AudioChannels;
            long startSample = (long)(CurrentFrame / (double)_projectState.CurrentProjectInfo.Framerate * samplingRate);
            _audioPlaybackService.Play(_projectState.CurrentTimeline, _projectState.CurrentProjectInfo, startSample, 1.0, samplingRate, audioChannels, _mediaAccessorRouter, ResolveProjectPath(), CreateTimelineLookup());
        }
        catch (Exception ex)
        {
            StopPlaybackTimer();
            IsPlaying = false;
            _playbackStopwatch.Reset();
            _logger.LogError(ex, "再生を開始できませんでした。");
            throw;
        }
    }

    public void Seek(int frame)
    {
        if (_projectState.CurrentTimeline is not null)
        {
            frame = Math.Clamp(frame, 0, TimelineObject.MAX_LENGTH);
        }

        CurrentFrame = frame;
        _playbackStopwatch.Reset();
        _frameAtPlaybackStart = CurrentFrame;

        if (PlaybackSeeked is { } seeked)
        {
            seeked(this, new PlaybackEventArgs(CurrentFrame));
        }

        // シーク時は強制的に再生停止
        if (IsPlaying)
        {
            Pause();
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_projectState.CurrentProjectInfo is null || _projectState.CurrentTimeline is null)
        {
            return;
        }

        var elapsedSeconds = _playbackStopwatch.Elapsed.TotalSeconds;
        var elapsedFrames = (int)Math.Floor(elapsedSeconds * _projectState.CurrentProjectInfo.Framerate);
        var newFrame = _frameAtPlaybackStart + elapsedFrames;

        newFrame = Math.Clamp(newFrame, 0, TimelineObject.MAX_LENGTH);

        if (newFrame != CurrentFrame)
        {
            CurrentFrame = newFrame;
        }
    }

    public void RequestReRendering()
    {
        if (ReRenderingRequested is { } reRenderingRequested)
        {
            reRenderingRequested(this, new PlaybackEventArgs(CurrentFrame));
        }
    }

    public void Dispose()
    {
        StopPlaybackTimer();
    }

    private void StopPlaybackTimer()
    {
        if (timer is not null)
        {
            timer.Stop();
            timer.Tick -= Timer_Tick;
            timer = null;
        }
        _playbackStopwatch.Stop();
    }

    private string ResolveProjectPath()
    {
        var project = _projectState.CurrentProject;
        if (project?.ProjectFilePath is not null)
        {
            return Path.GetDirectoryName(project.ProjectFilePath) ?? Directory.GetCurrentDirectory();
        }

        return Directory.GetCurrentDirectory();
    }

    private IReadOnlyDictionary<string, TimelineObject> CreateTimelineLookup()
    {
        Dictionary<string, TimelineObject> result = new(StringComparer.OrdinalIgnoreCase);

        foreach (var timeline in _projectState.CurrentProject?.Timelines ?? [])
        {
            if (timeline is null || string.IsNullOrWhiteSpace(timeline.Id))
            {
                continue;
            }

            result[timeline.Id] = timeline;
        }

        if (_projectState.CurrentTimeline is not null && !string.IsNullOrWhiteSpace(_projectState.CurrentTimeline.Id))
        {
            result[_projectState.CurrentTimeline.Id] = _projectState.CurrentTimeline;
        }

        return result;
    }
}

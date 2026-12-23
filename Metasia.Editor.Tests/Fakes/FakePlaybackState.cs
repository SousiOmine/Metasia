using Metasia.Core.Render.Cache;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.Tests;

/// <summary>
/// テスト用の IPlaybackState。状態を保持し、操作に応じてイベントを発火する。
/// </summary>
public sealed class FakePlaybackState : IPlaybackState
{
    public int CurrentFrame { get; private set; }
    public bool IsPlaying { get; private set; }
    public int SamplingRate => 44100;
    public int AudioChannels => 2;
    public IRenderImageCache? ImageCache => null;
    public int PauseCallCount { get; private set; }

    public event EventHandler<PlaybackEventArgs>? PlaybackStarted;
    public event EventHandler<PlaybackEventArgs>? PlaybackPaused;
    public event EventHandler<PlaybackEventArgs>? PlaybackSeeked;
    public event EventHandler<PlaybackEventArgs>? PlaybackFrameChanged;
    public event EventHandler<PlaybackEventArgs>? ReRenderingRequested;

    public void Play()
    {
        IsPlaying = true;
        PlaybackStarted?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
    }

    public void Pause()
    {
        PauseCallCount++;
        IsPlaying = false;
        PlaybackPaused?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
    }

    public void Seek(int frame)
    {
        CurrentFrame = frame;
        PlaybackSeeked?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        PlaybackFrameChanged?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
    }

    public void RequestReRendering()
    {
        ReRenderingRequested?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
    }

    public void Dispose()
    {
    }
}

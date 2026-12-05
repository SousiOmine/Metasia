using System;
using Metasia.Core.Sounds;

namespace Metasia.Editor.Services;

/// <summary>
/// 出力デバイスを開けなかったときに使う音声出力。受け取った音声は再生せずに破棄する。
/// </summary>
public sealed class NullAudioService : IAudioService
{
    private readonly object _gate = new();
    private IAudioFormat _format = new AudioFormat(44100, 2);
    private long _queuedSamples;
    private bool _disposed;

    public IAudioFormat Format
    {
        get
        {
            lock (_gate)
            {
                return _format;
            }
        }
    }

    /// <summary>
    /// 出力先がないためフォーマットだけを記録し、変換せずに受け入れられる状態にする
    /// </summary>
    public bool EnsureFormat(int sampleRate, int channelCount)
    {
        if (sampleRate <= 0 || channelCount <= 0)
        {
            return false;
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            _format = new AudioFormat(sampleRate, channelCount);
            _queuedSamples = 0;
        }

        return true;
    }

    public void InsertQueue(IAudioChunk chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        lock (_gate)
        {
            ThrowIfDisposed();
            _queuedSamples += chunk.Length;
        }
    }

    public void ClearQueue()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            _queuedSamples = 0;
        }
    }

    public long GetQueuedSamplesCount()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            return _queuedSamples;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _queuedSamples = 0;
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(NullAudioService));
        }
    }
}

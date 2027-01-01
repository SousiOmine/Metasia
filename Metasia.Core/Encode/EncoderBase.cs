using System.Runtime.CompilerServices;
using Metasia.Core.Graphics;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using SkiaSharp;
using System.Collections.Generic;

namespace Metasia.Core.Encode;

/// <summary>
/// 動画エンコーダーの基底クラス 実装でタイムラインや選択範囲を気にしなくて済むようにする
/// </summary>
public abstract class EncoderBase : IEncoder, IEncoderFailureInfo, IDisposable
{
    public abstract double ProgressRate { get; protected set; }

    public virtual IEncoder.EncoderState Status { get; protected set; } = IEncoder.EncoderState.Waiting;

    public virtual event EventHandler<EventArgs> StatusChanged = delegate { };
    public virtual event EventHandler<EventArgs> EncodeStarted = delegate { };
    public virtual event EventHandler<EventArgs> EncodeCompleted = delegate { };
    public virtual event EventHandler<EventArgs> EncodeFailed = delegate { };

    /// <summary>
    /// 最後にエンコードが失敗したときの例外。成功または未実行のときはnull。
    /// </summary>
    public Exception? LastError { get; private set; }

    protected int FrameCount => new FrameRange(_startFrame, _endFrame).FrameCount;

    public IRenderSurfaceFactory? SurfaceFactory { get; set; }

    private EncodeRequest? _request;
    private bool _disposed;

    private int _startFrame;
    private int _endFrame;

    public virtual void Initialize(EncodeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        LastError = null;
        _request = request;

        var lastFrame = Math.Max(request.TargetTimeline.GetLastFrameOfClips(), 0);
        var selectionStart = Math.Max(request.TargetTimeline.SelectionStart, 0);
        var selectionEnd = request.TargetTimeline.SelectionEnd == TimelineObject.MAX_LENGTH
            ? lastFrame
            : Math.Max(request.TargetTimeline.SelectionEnd, 0);

        _startFrame = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, lastFrame);
        _endFrame = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, lastFrame);
    }

    public abstract void CancelRequest();

    public abstract void Start();

    /// <summary>
    /// エンコードの失敗理由を記録する。派生クラスのcatchから呼び出す。
    /// </summary>
    protected void ReportFailure(Exception exception)
    {
        LastError = exception ?? throw new ArgumentNullException(nameof(exception));
    }

    protected async IAsyncEnumerable<SKImage> GetFramesAsync(int firstFrameIndex, int lastFrameIndex, [EnumeratorCancellation] CancellationToken ct)
    {
        if (_request is null)
        {
            throw new InvalidOperationException("エンコーダーが初期化されていません。");
        }
        if (firstFrameIndex > lastFrameIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(firstFrameIndex), "最初のフレームインデックスは最後のフレームインデックスより小さい必要があります。");
        }
        if (firstFrameIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(firstFrameIndex), "フレームインデックスは0以上である必要があります。");
        }
        if (lastFrameIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lastFrameIndex), "フレームインデックスは0以上である必要があります。");
        }
        if (lastFrameIndex + _startFrame > _endFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(lastFrameIndex), "出力範囲外のフレームを要求することはできません。");
        }

        var compositor = new Compositor();
        var projectResolution = _request.ProjectInfo.Size;

        for (int frame = firstFrameIndex + _startFrame; frame <= lastFrameIndex + _startFrame; frame++)
        {
            ct.ThrowIfCancellationRequested();

            var skBitmap = await compositor.RenderFrameAsync(
                _request.TargetTimeline,
                frame,
                projectResolution,
                projectResolution,
                _request.ImageFileAccessor,
                _request.VideoFileAccessor,
                _request.ProjectInfo,
                _request.ProjectPath,
                surfaceFactory: SurfaceFactory,
                availableTimelines: CreateTimelineLookup(_request.Timelines),
                cancellationToken: ct);

            yield return skBitmap;
        }
    }

    /// <summary>
    /// プロジェクトの音声チャンネル数
    /// </summary>
    protected int ProjectAudioChannels => _request?.ProjectInfo.AudioChannels ?? 2;

    /// <summary>
    /// プロジェクトの音声チャンネルレイアウト。
    /// GetAudioChunkAsyncでチャンネル数6を指定した場合の並び順はこのレイアウトに従う
    /// </summary>
    protected AudioChannelLayout ProjectAudioChannelLayout => _request?.ProjectInfo.AudioChannelLayout ?? AudioChannelLayout.Stereo;

    /// <summary>
    /// 指定範囲の音声を取得する。channelCountが6のときの並び順はFL,FR,FC,LFE,BL,BR
    /// </summary>
    protected async Task<IAudioChunk> GetAudioChunkAsync(long startSample, long sampleCount, int sampleRate, int channelCount, CancellationToken ct)
    {
        if (_request is null)
        {
            throw new InvalidOperationException("エンコーダーが初期化されていません。");
        }

        long startPosition = (long)((double)sampleRate / _request.ProjectInfo.Framerate * _startFrame) + startSample;
        double lengthInSecond = new FrameRange(_startFrame, _endFrame).FrameCount / _request.ProjectInfo.Framerate;
        var chunk = await _request.TargetTimeline.GetAudioChunkAsync(new GetAudioContext(
            new AudioFormat(sampleRate, channelCount),
            startPosition,
            sampleCount,
            _request.ProjectInfo.Framerate,
            lengthInSecond,
            _request.AudioFileAccessor,
            _request.ProjectPath,
            CreateTimelineLookup(_request.Timelines),
            string.IsNullOrWhiteSpace(_request.TargetTimeline.Id) ? Array.Empty<string>() : [_request.TargetTimeline.Id]));
        // ミックスは線形のまま扱い、エンコードへ渡す直前にだけ [-1, 1] へ切り詰める
        return AudioChunkLimiter.Clip(chunk);
    }

    private static IReadOnlyDictionary<string, TimelineObject> CreateTimelineLookup(IEnumerable<TimelineObject> timelines)
    {
        Dictionary<string, TimelineObject> result = new(StringComparer.OrdinalIgnoreCase);

        foreach (var timeline in timelines)
        {
            if (timeline is null || string.IsNullOrWhiteSpace(timeline.Id))
            {
                continue;
            }

            result[timeline.Id] = timeline;
        }

        return result;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    ~EncoderBase()
    {
        Dispose(false);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            // EncodeRequest で受け取ったファイルアクセサーの所有権は呼び出し側にあり、
            // エンコーダーは所有権を持たないためここでは破棄しない。
            // MediaAccessorRouter のような共有アクセサーが渡される場合があり、
            // 破棄すると他の利用者に影響する。
            //
            // _request も null にしない。実行中の GetFramesAsync や GetAudioChunkAsync が
            // _request を参照し続けるため、null への代入は競合の原因となる。
        }

        _disposed = true;
    }
}

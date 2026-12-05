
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

    protected int FrameCount => _endFrame - _startFrame + 1;

    public IRenderSurfaceFactory? SurfaceFactory { get; set; }

    private MetasiaProject? _project;
    private TimelineObject? _targetTimeline;
    private IImageFileAccessor? _imageFileAccessor;
    private IVideoFileAccessor? _videoFileAccessor;
    private IAudioFileAccessor? _audioFileAccessor;
    private string? _projectPath;
    protected string? _outputPath;
    private bool _disposed;

    private int _startFrame;
    private int _endFrame;

    public virtual void Initialize(
        MetasiaProject project,
        TimelineObject targetTimeline,
        IImageFileAccessor imageFileAccessor,
        IVideoFileAccessor videoFileAccessor,
        IAudioFileAccessor audioFileAccessor,
        string projectPath,
        string outputPath)
    {
        LastError = null;

        _project = project;
        _targetTimeline = targetTimeline;
        _imageFileAccessor = imageFileAccessor;
        _videoFileAccessor = videoFileAccessor;
        _audioFileAccessor = audioFileAccessor;
        _projectPath = projectPath;
        _outputPath = outputPath;

        var lastFrame = Math.Max(_targetTimeline.GetLastFrameOfClips(), 0);
        var selectionStart = Math.Max(_targetTimeline.SelectionStart, 0);
        var selectionEnd = _targetTimeline.SelectionEnd == TimelineObject.MAX_LENGTH
            ? lastFrame
            : Math.Max(_targetTimeline.SelectionEnd, 0);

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
        if (_project is null || _targetTimeline is null || _imageFileAccessor is null || _videoFileAccessor is null || _projectPath is null)
        {
            throw new InvalidOperationException("プロジェクトまたはタイムラインが初期化されていません。");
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
        var projectResolution = _project.Info.Size;

        for (int frame = firstFrameIndex + _startFrame; frame <= lastFrameIndex + _startFrame; frame++)
        {
            ct.ThrowIfCancellationRequested();

            var skBitmap = await compositor.RenderFrameAsync(
                _targetTimeline,
                frame,
                projectResolution,
                projectResolution,
                _imageFileAccessor,
                _videoFileAccessor,
                _project.Info,
                _projectPath,
                surfaceFactory: SurfaceFactory,
                availableTimelines: CreateTimelineLookup(_project.Timelines),
                cancellationToken: ct);

            yield return skBitmap;
        }
    }

    /// <summary>
    /// プロジェクトの音声チャンネル数
    /// </summary>
    protected int ProjectAudioChannels => _project?.Info.AudioChannels ?? 2;

    /// <summary>
    /// プロジェクトの音声チャンネルレイアウト。
    /// GetAudioChunkAsyncでチャンネル数6を指定した場合の並び順はこのレイアウトに従う
    /// </summary>
    protected AudioChannelLayout ProjectAudioChannelLayout => _project?.Info.AudioChannelLayout ?? AudioChannelLayout.Stereo;

    /// <summary>
    /// 指定範囲の音声を取得する。channelCountが6のときの並び順はFL,FR,FC,LFE,BL,BR
    /// </summary>
    protected async Task<IAudioChunk> GetAudioChunkAsync(long startSample, long sampleCount, int sampleRate, int channelCount, CancellationToken ct)
    {
        if (_project is null || _targetTimeline is null || _audioFileAccessor is null || _projectPath is null)
        {
            throw new InvalidOperationException("プロジェクトまたはタイムラインが初期化されていません。");
        }
        long startPosition = (long)((double)sampleRate / _project.Info.Framerate * _startFrame) + startSample;
        double lengthInSecond = (_endFrame - _startFrame) / _project.Info.Framerate;
        var chunk = await _targetTimeline.GetAudioChunkAsync(new GetAudioContext(
            new AudioFormat(sampleRate, channelCount),
            startPosition,
            sampleCount,
            _project.Info.Framerate,
            lengthInSecond,
            _audioFileAccessor,
            _projectPath,
            CreateTimelineLookup(_project.Timelines),
            string.IsNullOrWhiteSpace(_targetTimeline.Id) ? Array.Empty<string>() : [_targetTimeline.Id]));
        return chunk;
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
            if (_imageFileAccessor is IDisposable disposableImageFileAccessor)
            {
                disposableImageFileAccessor.Dispose();
            }

            if (_videoFileAccessor is IDisposable disposableVideoFileAccessor)
            {
                disposableVideoFileAccessor.Dispose();
            }

            _project = null;
            _targetTimeline = null;
        }

        _disposed = true;
    }
}

using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;

namespace Metasia.Core.Encode;

/// <summary>
/// エンコーダーへ渡す入力。プロジェクト全体ではなく、出力に必要な範囲だけを持つ。
/// </summary>
public sealed record EncodeRequest(
    ProjectInfo ProjectInfo,
    TimelineObject TargetTimeline,
    IReadOnlyList<TimelineObject> Timelines,
    IImageFileAccessor ImageFileAccessor,
    IVideoFileAccessor VideoFileAccessor,
    IAudioFileAccessor AudioFileAccessor,
    string ProjectPath,
    string OutputPath);

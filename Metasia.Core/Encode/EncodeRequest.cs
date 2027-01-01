using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;

namespace Metasia.Core.Encode;

/// <summary>
/// エンコーダーへ渡す入力。プロジェクト全体ではなく、出力に必要な範囲だけを持つ。
/// </summary>
/// <param name="ProjectInfo">出力対象プロジェクトの情報。</param>
/// <param name="TargetTimeline">出力対象のタイムライン。</param>
/// <param name="Timelines">参照可能なタイムラインの一覧。</param>
/// <param name="ImageFileAccessor">画像ファイルアクセサー。所有権は呼び出し側にあり、エンコーダーは破棄しない。</param>
/// <param name="VideoFileAccessor">動画ファイルアクセサー。所有権は呼び出し側にあり、エンコーダーは破棄しない。</param>
/// <param name="AudioFileAccessor">音声ファイルアクセサー。所有権は呼び出し側にあり、エンコーダーは破棄しない。</param>
/// <param name="ProjectPath">プロジェクトファイルがあるディレクトリのパス。相対メディアパスの解決に使う。</param>
/// <param name="OutputPath">出力先のパス。</param>
public sealed record EncodeRequest(
    ProjectInfo ProjectInfo,
    TimelineObject TargetTimeline,
    IReadOnlyList<TimelineObject> Timelines,
    IImageFileAccessor ImageFileAccessor,
    IVideoFileAccessor VideoFileAccessor,
    IAudioFileAccessor AudioFileAccessor,
    string ProjectPath,
    string OutputPath);

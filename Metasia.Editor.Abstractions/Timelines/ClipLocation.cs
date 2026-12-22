using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Abstractions.Timelines;

/// <summary>
/// タイムライン上で見つかったクリップの場所。
/// <see cref="Timeline"/>、<see cref="Layer"/>、<see cref="Clip"/>はプロジェクト本体への参照。
/// <see cref="Clip"/>のStartFrameとEndFrameは、<see cref="Timeline"/>の先頭を0とする絶対フレーム。
/// </summary>
public sealed class ClipLocation
{
    public ClipLocation(TimelineObject timeline, LayerObject layer, ClipObject clip)
    {
        Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        Layer = layer ?? throw new ArgumentNullException(nameof(layer));
        Clip = clip ?? throw new ArgumentNullException(nameof(clip));
    }

    /// <summary>
    /// クリップが属するタイムライン
    /// </summary>
    public TimelineObject Timeline { get; }

    /// <summary>
    /// クリップが属するレイヤー
    /// </summary>
    public LayerObject Layer { get; }

    /// <summary>
    /// 見つかったクリップ
    /// </summary>
    public ClipObject Clip { get; }
}

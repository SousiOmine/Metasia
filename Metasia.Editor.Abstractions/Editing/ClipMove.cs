using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Abstractions.Editing;

/// <summary>
/// クリップをどのレイヤーのどのフレームへ移動するかを表す。
/// </summary>
public sealed class ClipMove
{
    public ClipMove(ClipObject clip, LayerObject targetLayer, int newStartFrame, int newEndFrame)
    {
        Clip = clip ?? throw new ArgumentNullException(nameof(clip));
        TargetLayer = targetLayer ?? throw new ArgumentNullException(nameof(targetLayer));
        NewStartFrame = newStartFrame;
        NewEndFrame = newEndFrame;
    }

    /// <summary>
    /// 移動するクリップ
    /// </summary>
    public ClipObject Clip { get; }

    /// <summary>
    /// 移動先のレイヤー
    /// </summary>
    public LayerObject TargetLayer { get; }

    /// <summary>
    /// 移動後の開始フレーム
    /// </summary>
    public int NewStartFrame { get; }

    /// <summary>
    /// 移動後の終了フレーム
    /// </summary>
    public int NewEndFrame { get; }
}

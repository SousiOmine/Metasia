using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 選択されているクリップが変更されたときに渡す情報。
/// </summary>
public sealed class SelectionChangedEventArgs : EventArgs
{
    /// <summary>
    /// 渡した一覧を複製して保持する。
    /// </summary>
    public SelectionChangedEventArgs(IReadOnlyList<ClipObject> selectedClips, ClipObject? currentSelectedClip)
    {
        ArgumentNullException.ThrowIfNull(selectedClips);
        // イベント発生時点の並びを保つため複製する
        SelectedClips = selectedClips.ToArray();
        CurrentSelectedClip = currentSelectedClip;
    }

    /// <summary>
    /// 選択されているクリップの一覧。イベント発生時点の並びの複製。
    /// </summary>
    public IReadOnlyList<ClipObject> SelectedClips { get; }

    /// <summary>
    /// 選択されているクリップのうち、最初に選択されたクリップ。選択されていない場合はnull。
    /// </summary>
    public ClipObject? CurrentSelectedClip { get; }
}

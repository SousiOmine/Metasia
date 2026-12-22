using Metasia.Core.Objects;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 選択されているレイヤーが変更されたときに渡す情報。
/// </summary>
public sealed class LayerSelectionChangedEventArgs : EventArgs
{
    public LayerSelectionChangedEventArgs(LayerObject? selectedLayer)
    {
        SelectedLayer = selectedLayer;
    }

    /// <summary>
    /// 選択されているレイヤー。選択されていない場合はnull。
    /// </summary>
    public LayerObject? SelectedLayer { get; }
}

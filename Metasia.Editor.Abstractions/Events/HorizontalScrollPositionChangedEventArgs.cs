namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// タイムラインの水平スクロール位置が変更されたときに渡す情報。
/// </summary>
public sealed class HorizontalScrollPositionChangedEventArgs : EventArgs
{
    public HorizontalScrollPositionChangedEventArgs(int horizontalScrollPosition)
    {
        HorizontalScrollPosition = horizontalScrollPosition;
    }

    /// <summary>
    /// 変更後の水平スクロール位置（フレーム単位）
    /// </summary>
    public int HorizontalScrollPosition { get; }
}

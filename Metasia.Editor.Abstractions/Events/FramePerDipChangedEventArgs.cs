namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// タイムライン描画の1フレームあたりの表示幅が変更されたときに渡す情報。
/// </summary>
public sealed class FramePerDipChangedEventArgs : EventArgs
{
    public FramePerDipChangedEventArgs(double framePerDip)
    {
        FramePerDip = framePerDip;
    }

    /// <summary>
    /// 変更後の1フレームあたりの表示幅
    /// </summary>
    public double FramePerDip { get; }
}

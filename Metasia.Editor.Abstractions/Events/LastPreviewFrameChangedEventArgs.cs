namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 最後にプレビューしたフレーム位置が変更されたときに渡す情報。
/// </summary>
public sealed class LastPreviewFrameChangedEventArgs : EventArgs
{
    public LastPreviewFrameChangedEventArgs(int lastPreviewFrame)
    {
        LastPreviewFrame = lastPreviewFrame;
    }

    /// <summary>
    /// 変更後の最後にプレビューしたフレーム位置
    /// </summary>
    public int LastPreviewFrame { get; }
}

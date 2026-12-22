namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 再生状態の変更時に渡す情報。
/// </summary>
public sealed class PlaybackEventArgs : EventArgs
{
    public PlaybackEventArgs(int currentFrame)
    {
        CurrentFrame = currentFrame;
    }

    /// <summary>
    /// イベント発生時点の現在のフレーム
    /// </summary>
    public int CurrentFrame { get; }
}

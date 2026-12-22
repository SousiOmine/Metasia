using Metasia.Core.Objects;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// タイムラインに変更が加えられたときに渡す情報。
/// </summary>
public sealed class TimelineChangedEventArgs : EventArgs
{
    public TimelineChangedEventArgs(TimelineObject? currentTimeline)
    {
        CurrentTimeline = currentTimeline;
    }

    /// <summary>
    /// 変更時点で表示しているタイムライン。タイムラインがない場合はnull。
    /// </summary>
    public TimelineObject? CurrentTimeline { get; }
}

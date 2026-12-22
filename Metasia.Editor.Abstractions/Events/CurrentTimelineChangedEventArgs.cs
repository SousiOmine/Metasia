using Metasia.Core.Objects;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 現在表示しているタイムラインが切り替わったときに渡す情報。
/// </summary>
public sealed class CurrentTimelineChangedEventArgs : EventArgs
{
    public CurrentTimelineChangedEventArgs(TimelineObject? currentTimeline)
    {
        CurrentTimeline = currentTimeline;
    }

    /// <summary>
    /// 切り替え後のタイムライン。タイムラインがない場合はnull。
    /// </summary>
    public TimelineObject? CurrentTimeline { get; }
}

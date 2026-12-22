using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services.Timelines;

/// <summary>
/// <see cref="ITimelineService"/>の実装。
/// 現在のプロジェクトに含まれるタイムラインからクリップを検索する。
/// </summary>
public sealed class TimelineService : ITimelineService
{
    private readonly IProjectState _projectState;
    private readonly Func<bool> _isOnUiThread;

    public TimelineService(IProjectState projectState, Func<bool>? isOnUiThread = null)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        _projectState = projectState;
        _isOnUiThread = isOnUiThread ?? DefaultIsOnUiThread;
    }

    public IReadOnlyList<ClipLocation> FindClips(TimelineObject timeline, int startFrame, int endFrame, Func<ClipObject, bool>? predicate = null)
    {
        EnsureOnUiThread();
        ArgumentNullException.ThrowIfNull(timeline);
        if (startFrame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startFrame), "開始フレームは0以上である必要があります。");
        }
        if (endFrame < startFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(endFrame), "終了フレームは開始フレーム以上である必要があります。");
        }

        var project = _projectState.CurrentProject
            ?? throw new InvalidOperationException("プロジェクトが開かれていません。");
        if (!project.Timelines.Contains(timeline))
        {
            throw new ArgumentException("指定したタイムラインは現在のプロジェクトに含まれていません。", nameof(timeline));
        }

        // predicate内の編集でコレクションが変わる可能性があるため、先にコピーしてから調べる
        var results = new List<ClipLocation>();
        foreach (LayerObject layer in timeline.Layers.ToArray())
        {
            foreach (ClipObject clip in layer.Objects.ToArray())
            {
                if (clip.EndFrame < startFrame || clip.StartFrame > endFrame)
                {
                    continue;
                }
                if (predicate is not null && !predicate(clip))
                {
                    continue;
                }
                results.Add(new ClipLocation(timeline, layer, clip));
            }
        }

        return results;
    }

    private void EnsureOnUiThread()
    {
        if (!_isOnUiThread())
        {
            throw new InvalidOperationException("タイムラインの検索APIはUIスレッドから呼び出してください。");
        }
    }

    private static bool DefaultIsOnUiThread()
    {
        // アプリ起動前やヘッドレスのテストではAvaloniaのApplicationが存在しないため、その場合は通す
        return Application.Current is null || Dispatcher.UIThread.CheckAccess();
    }
}

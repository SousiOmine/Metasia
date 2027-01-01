using System;
using System.Collections.Generic;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// クリップとタイムラインの編集を現在のモデルに対して検証する。履歴へ登録する前にEditSessionが呼び、コマンドの実行時とUndo・Redoでは呼ばない。
/// </summary>
internal static class EditValidator
{
    public static bool IsValidRange(int startFrame, int endFrame)
    {
        return startFrame >= 0 && endFrame >= startFrame;
    }

    public static bool Overlaps(int start1, int end1, int start2, int end2)
    {
        return start1 <= end2 && end1 >= start2;
    }

    private static bool IsExcluded(ClipObject candidate, ClipObject self, HashSet<ClipObject>? otherExcluded)
    {
        if (ReferenceEquals(candidate, self))
        {
            return true;
        }
        return otherExcluded is not null && otherExcluded.Contains(candidate);
    }

    public static bool CanPlace(ClipObject clip, IEnumerable<ClipObject>? existingClips, int startFrame, int endFrame)
    {
        return CanPlace(clip, existingClips, startFrame, endFrame, null);
    }

    public static bool CanPlace(ClipObject clip, IEnumerable<ClipObject>? existingClips, int startFrame, int endFrame, IReadOnlyCollection<ClipObject>? alsoExclude)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (!IsValidRange(startFrame, endFrame))
        {
            return false;
        }
        if (existingClips is null)
        {
            return true;
        }

        HashSet<ClipObject>? excluded = null;
        if (alsoExclude is not null)
        {
            excluded = new HashSet<ClipObject>(ReferenceEqualityComparer.Instance);
            foreach (ClipObject item in alsoExclude)
            {
                excluded.Add(item);
            }
        }

        foreach (ClipObject existing in existingClips)
        {
            if (IsExcluded(existing, clip, excluded))
            {
                continue;
            }
            if (existing.StartFrame > existing.EndFrame)
            {
                continue;
            }
            if (Overlaps(startFrame, endFrame, existing.StartFrame, existing.EndFrame))
            {
                return false;
            }
        }

        return true;
    }

    public static bool CanRollEdit(
        ClipObject clip, int newStart, int newEnd,
        ClipObject adjacentClip, int adjNewStart, int adjNewEnd,
        IEnumerable<ClipObject>? layerClips)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(adjacentClip);
        if (!IsValidRange(newStart, newEnd) || !IsValidRange(adjNewStart, adjNewEnd))
        {
            return false;
        }
        if (Overlaps(newStart, newEnd, adjNewStart, adjNewEnd))
        {
            return false;
        }
        if (layerClips is null)
        {
            return true;
        }

        ClipObject[] excluded = [adjacentClip];
        if (!CanPlace(clip, layerClips, newStart, newEnd, excluded))
        {
            return false;
        }
        return CanPlace(adjacentClip, layerClips, adjNewStart, adjNewEnd, [clip]);
    }

    public static bool CanSplit(ClipObject clip, int splitFrame)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return splitFrame > clip.StartFrame && splitFrame < clip.EndFrame;
    }

    public static bool CanMoveAll(IReadOnlyList<ClipMovePlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);

        for (int i = 0; i < plans.Count; i++)
        {
            ClipMovePlan plan = plans[i];
            if (!IsValidRange(plan.NewStartFrame, plan.NewEndFrame))
            {
                return false;
            }
        }

        List<ClipObject> movingClips = new(plans.Count);
        foreach (ClipMovePlan plan in plans)
        {
            movingClips.Add(plan.Clip);
        }

        foreach (ClipMovePlan plan in plans)
        {
            if (!CanPlace(plan.Clip, plan.TargetLayer.Objects, plan.NewStartFrame, plan.NewEndFrame, movingClips))
            {
                return false;
            }
        }

        for (int i = 0; i < plans.Count; i++)
        {
            for (int j = i + 1; j < plans.Count; j++)
            {
                ClipMovePlan a = plans[i];
                ClipMovePlan b = plans[j];
                if (!ReferenceEquals(a.TargetLayer, b.TargetLayer))
                {
                    continue;
                }
                if (Overlaps(a.NewStartFrame, a.NewEndFrame, b.NewStartFrame, b.NewEndFrame))
                {
                    return false;
                }
            }
        }

        return true;
    }
}

internal sealed record ClipMovePlan(ClipObject Clip, LayerObject TargetLayer, int NewStartFrame, int NewEndFrame);

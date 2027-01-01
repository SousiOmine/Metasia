using System;
using System.Collections.Generic;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// クリップとタイムラインの編集が現在のモデルに対して許可されるかを判定する。
/// 判定は履歴へ登録する前にEditSessionが呼び、コマンドの実行時とUndo・Redoの時には呼ばない。
/// </summary>
internal static class EditValidator
{
    /// <summary>
    /// 範囲が有効かどうか。開始フレームは0以上、終了フレームは開始フレーム以上である必要がある。1フレームの範囲を許す。
    /// </summary>
    public static bool IsValidRange(int startFrame, int endFrame)
    {
        return startFrame >= 0 && endFrame >= startFrame;
    }

    /// <summary>
    /// 2つの範囲が1フレームでも共有するかを判定する。両端のフレームを含む。
    /// </summary>
    public static bool Overlaps(int start1, int end1, int start2, int end2)
    {
        return start1 <= end2 && end1 >= start2;
    }

    /// <summary>
    /// 指定した範囲にあるクリップのうち、重なりを調べる対象から除外するものを判定する。
    /// 除外はインスタンス参照で行い、Idの一致では除外しない。
    /// </summary>
    private static bool IsExcluded(ClipObject candidate, ClipObject self, HashSet<ClipObject>? otherExcluded)
    {
        if (ReferenceEquals(candidate, self))
        {
            return true;
        }
        return otherExcluded is not null && otherExcluded.Contains(candidate);
    }

    /// <summary>
    /// 指定したクリップと同じレイヤーにある他のクリップと重ならないかを判定する。
    /// 開始フレームが終了フレームより大きい既存クリップは無効な区間として無視する。
    /// </summary>
    public static bool CanPlace(ClipObject clip, IEnumerable<ClipObject>? existingClips, int startFrame, int endFrame)
    {
        return CanPlace(clip, existingClips, startFrame, endFrame, null);
    }

    /// <summary>
    /// 指定したクリップと、同時に編集する別のクリップの両方を除外して重なりを判定する。
    /// </summary>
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

    /// <summary>
    /// 隣接する2つのクリップの境界を動かすロールエディットが可能かを判定する。
    /// 2つの新しい範囲が有効で互いに重ならず、同じレイヤーの他のクリップとも重ならないことを確認する。
    /// </summary>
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

    /// <summary>
    /// クリップを指定したフレームで分割できるかを判定する。開始フレームより後、終了フレームより前だけを許す。
    /// </summary>
    public static bool CanSplit(ClipObject clip, int splitFrame)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return splitFrame > clip.StartFrame && splitFrame < clip.EndFrame;
    }

    /// <summary>
    /// 複数のクリップを同時に移動した後、それぞれの移動先レイヤーで重なりが生じないかを判定する。
    /// 移動対象どうしの重なりも検査する。
    /// </summary>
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

/// <summary>
/// 移動の検証に使う、移動後の配置の情報。
/// </summary>
internal sealed record ClipMovePlan(ClipObject Clip, LayerObject TargetLayer, int NewStartFrame, int NewEndFrame);

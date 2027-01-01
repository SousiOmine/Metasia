using System;
using System.Collections.Generic;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// 複数のクリップを同時に移動する編集の整合を検証する。履歴へ登録する前にEditSessionが呼び、コマンドの実行時とUndo・Redoでは呼ばない。
/// 単一のクリップやレイヤーの判定は<see cref="TimelineValidator"/>を使う。
/// </summary>
internal static class EditValidator
{
    public static bool CanMoveAll(IReadOnlyList<ClipMovePlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);

        for (int i = 0; i < plans.Count; i++)
        {
            ClipMovePlan plan = plans[i];
            if (!TimelineValidator.IsValidRange(plan.NewStartFrame, plan.NewEndFrame))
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
            if (!TimelineValidator.CanPlace(plan.Clip, plan.TargetLayer.Objects, plan.NewStartFrame, plan.NewEndFrame, movingClips))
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
                if (TimelineValidator.Overlaps(a.NewStartFrame, a.NewEndFrame, b.NewStartFrame, b.NewEndFrame))
                {
                    return false;
                }
            }
        }

        return true;
    }
}

internal sealed record ClipMovePlan(ClipObject Clip, LayerObject TargetLayer, int NewStartFrame, int NewEndFrame);

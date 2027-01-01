using System;
using System.Collections.Generic;
using Metasia.Core.Objects.Clips;

namespace Metasia.Core.Objects;

/// <summary>
/// レイヤーとタイムラインの不変条件を検査する。
/// クリップの追加・移動・リサイズなどで重ならないかを判定し、読み込んだタイムラインの問題を一覧にする。
/// 重なりの禁止は同じレイヤー内のクリップ同士にだけ適用し、除外するクリップはIdではなくインスタンスで判定する。
/// </summary>
public static class TimelineValidator
{
    /// <summary>
    /// 開始フレームが0以上で、終了フレームが開始フレーム以上か。
    /// </summary>
    public static bool IsValidRange(int startFrame, int endFrame)
    {
        return startFrame >= 0 && endFrame >= startFrame;
    }

    /// <summary>
    /// 2つのフレーム区間が重なるか。両端のフレームを含む。
    /// </summary>
    public static bool Overlaps(int start1, int end1, int start2, int end2)
    {
        return start1 <= end2 && end1 >= start2;
    }

    /// <summary>
    /// 指定したクリップを、同じレイヤーの既存クリップと重ならない位置へ置けるか判定する。
    /// clipと同じインスタンスとalsoExcludeの要素は対象から除外する。
    /// </summary>
    public static bool CanPlace(ClipObject clip, IEnumerable<ClipObject>? existingClips, int startFrame, int endFrame)
    {
        return CanPlace(clip, existingClips, startFrame, endFrame, null);
    }

    /// <summary>
    /// 指定したクリップを、同じレイヤーの既存クリップと重ならない位置へ置けるか判定する。
    /// clipと同じインスタンスとalsoExcludeの要素は対象から除外する。
    /// 範囲が重なる場合のほか、別インスタンスでIdが重複する場合も置けないものとして扱う。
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
            if (ReferenceEquals(existing, clip))
            {
                continue;
            }
            if (!string.IsNullOrWhiteSpace(clip.Id) && string.Equals(existing.Id, clip.Id, StringComparison.Ordinal))
            {
                return false;
            }
            if (excluded is not null && excluded.Contains(existing))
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
    /// 隣り合う2つのクリップの境界を動かすロールエディットの変更後の範囲が、同じレイヤーの他のクリップと重ならないか判定する。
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

        if (!CanPlace(clip, layerClips, newStart, newEnd, [adjacentClip]))
        {
            return false;
        }
        return CanPlace(adjacentClip, layerClips, adjNewStart, adjNewEnd, [clip]);
    }

    /// <summary>
    /// 指定したフレームでクリップを分割できるか。分割フレームは開始フレームより大きく、終了フレームより小さい必要がある。
    /// </summary>
    public static bool CanSplit(ClipObject clip, int splitFrame)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return splitFrame > clip.StartFrame && splitFrame < clip.EndFrame;
    }

    /// <summary>
    /// タイムライン全体を検査し、不変条件に反する箇所を一覧にする。
    /// 各レイヤーで、フレーム範囲が重なるクリップとIdが重複するクリップを報告する。
    /// </summary>
    public static IReadOnlyList<TimelineValidationIssue> Validate(TimelineObject timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        List<TimelineValidationIssue> issues = new();
        ValidateDuplicateIds(timeline, issues);
        for (int layerIndex = 0; layerIndex < timeline.Layers.Count; layerIndex++)
        {
            LayerObject layer = timeline.Layers[layerIndex];
            ValidateLayer(timeline, layer, layerIndex, issues);
        }
        return issues;
    }

    private static void ValidateLayer(TimelineObject timeline, LayerObject layer, int layerIndex, List<TimelineValidationIssue> issues)
    {
        IReadOnlyList<ClipObject> clips = layer.Objects;

        for (int i = 0; i < clips.Count; i++)
        {
            ClipObject clip = clips[i];
            if (!IsValidRange(clip.StartFrame, clip.EndFrame))
            {
                issues.Add(new TimelineValidationIssue(
                    TimelineValidationIssueKind.InvalidRange,
                    timeline.Id,
                    layer.Id,
                    layerIndex,
                    clip.Id,
                    OtherClipId: null));
                continue;
            }

            for (int j = i + 1; j < clips.Count; j++)
            {
                ClipObject other = clips[j];
                if (!IsValidRange(other.StartFrame, other.EndFrame))
                {
                    continue;
                }
                if (Overlaps(clip.StartFrame, clip.EndFrame, other.StartFrame, other.EndFrame))
                {
                    issues.Add(new TimelineValidationIssue(
                        TimelineValidationIssueKind.Overlap,
                        timeline.Id,
                        layer.Id,
                        layerIndex,
                        clip.Id,
                        other.Id));
                }
            }
        }

    }

    private static bool ValidateDuplicateIds(TimelineObject timeline, List<TimelineValidationIssue> issues)
    {
        HashSet<string> seenIds = new(StringComparer.Ordinal);
        bool duplicateFound = false;
        for (int layerIndex = 0; layerIndex < timeline.Layers.Count; layerIndex++)
        {
            LayerObject layer = timeline.Layers[layerIndex];
            foreach (ClipObject clip in layer.Objects)
            {
                if (string.IsNullOrWhiteSpace(clip.Id))
                {
                    continue;
                }
                if (!seenIds.Add(clip.Id))
                {
                    duplicateFound = true;
                    issues.Add(new TimelineValidationIssue(
                        TimelineValidationIssueKind.DuplicateId,
                        timeline.Id,
                        layer.Id,
                        layerIndex,
                        clip.Id,
                        OtherClipId: null));
                }
            }
        }
        return duplicateFound;
    }
}

/// <summary>
/// タイムラインの検査で見つかった問題の種類。
/// </summary>
public enum TimelineValidationIssueKind
{
    /// <summary>同じレイヤーの別のクリップとフレーム範囲が重なっている。</summary>
    Overlap,
    /// <summary>同じレイヤーに同じIdのクリップが複数ある。</summary>
    DuplicateId,
    /// <summary>開始フレームより終了フレームが前、または開始フレームが負になっている。</summary>
    InvalidRange
}

/// <summary>
/// タイムラインの検査で見つかった問題1件分の情報。
/// </summary>
public sealed record TimelineValidationIssue(
    TimelineValidationIssueKind Kind,
    string TimelineId,
    string LayerId,
    int LayerIndex,
    string ClipId,
    string? OtherClipId);

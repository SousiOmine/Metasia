using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.Models.Interactor
{
    /// <summary>
    /// タイムラインのプロパティ変更に関するビジネスロジックを集約するInteractor
    /// </summary>
    public static class TimelineInteractor
    {
        public record EditableMetaNumberParamInfo(
            IMetasiaObject Owner,
            string PropertyIdentifier,
            MetaNumberParam<double> PropertyValue);

        /// <summary>
        /// 編集可能プロパティの所有者と現在値
        /// </summary>
        public record EditablePropertyTarget(IMetasiaObject Owner, object PropertyValue);

        private static IEnumerable<IMetasiaObject> EnumeratePropertyOwners(ClipObject clip)
        {
            yield return clip;

            if (clip is IAudible audible)
            {
                foreach (var audioEffect in audible.AudioEffects)
                {
                    yield return audioEffect;
                }
            }
            if (clip is IRenderable renderable)
            {
                foreach (var visualEffect in renderable.VisualEffects)
                {
                    yield return visualEffect;
                }
            }
        }

        /// <summary>
        /// 指定したオブジェクトが持つ編集可能プロパティから、識別子と型が一致するものを探して、所有者と現在値を返す。
        /// 一致するプロパティが見つからない場合はnull。
        /// </summary>
        public static EditablePropertyTarget? FindEditablePropertyTarget(IMetasiaObject owner, string propertyIdentifier, Type propertyType)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyIdentifier);
            ArgumentNullException.ThrowIfNull(propertyType);

            var property = ObjectPropertyFinder
                .FindEditableProperties(owner)
                .FirstOrDefault(x => x.Identifier == propertyIdentifier && x.Type == propertyType);

            return property?.PropertyValue is { } value
                ? new EditablePropertyTarget(owner, value)
                : null;
        }

        /// <summary>
        /// クリップ本体とそのエフェクトの中から、識別子と型が一致する編集可能プロパティを持つ所有者と現在値を返す。
        /// 見つからない場合はnull。
        /// </summary>
        public static EditablePropertyTarget? FindEditablePropertyTargetInClip(ClipObject clip, string propertyIdentifier, Type propertyType)
        {
            ArgumentNullException.ThrowIfNull(clip);

            foreach (var owner in EnumeratePropertyOwners(clip))
            {
                var target = FindEditablePropertyTarget(owner, propertyIdentifier, propertyType);
                if (target is not null)
                {
                    return target;
                }
            }

            return null;
        }

        /// <summary>
        /// 編集中のプロパティについて、変更を適用する対象の所有者と現在値を集める。
        /// allowMultiClipApplyがtrueなら選択中の各クリップから探し、falseなら指定の所有者か現在の選択から探す。
        /// </summary>
        public static List<EditablePropertyTarget> ResolveEditablePropertyTargets(
            ISelectionState selectionState,
            IMetasiaObject? owner,
            string propertyIdentifier,
            Type propertyType,
            bool allowMultiClipApply)
        {
            ArgumentNullException.ThrowIfNull(selectionState);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyIdentifier);
            ArgumentNullException.ThrowIfNull(propertyType);

            var targets = new List<EditablePropertyTarget>();
            if (allowMultiClipApply)
            {
                foreach (var clip in selectionState.SelectedClips)
                {
                    var target = FindEditablePropertyTargetInClip(clip, propertyIdentifier, propertyType);
                    if (target is not null)
                    {
                        targets.Add(target);
                    }
                }
                return targets;
            }

            var singleOwner = owner ?? selectionState.CurrentSelectedClip ?? selectionState.SelectedClips.FirstOrDefault();
            if (singleOwner is null)
            {
                return targets;
            }

            var single = FindEditablePropertyTarget(singleOwner, propertyIdentifier, propertyType);
            if (single is not null)
            {
                targets.Add(single);
            }
            return targets;
        }

        public static IEnumerable<EditableMetaNumberParamInfo> EnumerateEditableMetaNumberParams(ClipObject clip)
        {
            ArgumentNullException.ThrowIfNull(clip);

            foreach (var owner in EnumeratePropertyOwners(clip))
            {
                foreach (var property in ObjectPropertyFinder.FindEditableProperties(owner))
                {
                    if (property.PropertyValue is MetaNumberParam<double> metaNumberParam &&
                        metaNumberParam.IsMovable)
                    {
                        yield return new EditableMetaNumberParamInfo(owner, property.Identifier, metaNumberParam);
                    }
                }
            }
        }
    }
}

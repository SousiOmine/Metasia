using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using EditablePropertyInfo = Metasia.Editor.Models.ObjectPropertyFinder.EditablePropertyInfo;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// <see cref="IEditingService.Edit"/>のコールバック中に操作を受け付けるセッション。
/// 受け付けた操作はその場で実行し、EditCommandとして記録する。
/// 実行に失敗した場合は、呼び出し元のEditingServiceが記録済みの操作を巻き戻す。
/// </summary>
internal sealed class EditSession : IEditSession
{
    private readonly IProjectState _projectState;
    private readonly TypeRegistry _typeRegistry;
    private readonly List<IEditCommand> _commands = new();
    private bool _isClosed;

    public EditSession(IProjectState projectState, TypeRegistry typeRegistry)
    {
        _projectState = projectState;
        _typeRegistry = typeRegistry;
    }

    public IReadOnlyList<IEditCommand> Commands => _commands;

    public int CommandCount => _commands.Count;

    public void RollbackTo(int count)
    {
        for (int i = _commands.Count - 1; i >= count; i--)
        {
            _commands[i].Undo();
        }
        _commands.RemoveRange(count, _commands.Count - count);
    }

    public void Close()
    {
        _isClosed = true;
    }

    public ClipObject AddClip(LayerObject layer, ClipObject clip)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(layer);
        ArgumentNullException.ThrowIfNull(clip);

        TimelineObject timeline = GetCurrentTimeline();
        if (!timeline.Layers.Contains(layer))
        {
            throw new ArgumentException("指定したレイヤーは現在のタイムラインに含まれていません。", nameof(layer));
        }
        if (layer.Objects.Contains(clip))
        {
            throw new ArgumentException("指定したクリップはすでにレイヤーに含まれています。", nameof(clip));
        }
        foreach (LayerObject otherLayer in timeline.Layers)
        {
            if (otherLayer.Objects.Contains(clip))
            {
                throw new ArgumentException("指定したクリップは現在のタイムラインの別のレイヤーに含まれています。", nameof(clip));
            }
        }
        if (!string.IsNullOrWhiteSpace(clip.Id))
        {
            foreach (LayerObject otherLayer in timeline.Layers)
            {
                if (otherLayer.Objects.Any(existing => ReferenceEquals(existing, clip) == false && string.Equals(existing.Id, clip.Id, StringComparison.Ordinal)))
                {
                    throw new ArgumentException($"同じID '{clip.Id}' のクリップが現在のタイムラインにすでにあります。", nameof(clip));
                }
            }
        }
        if (!TimelineValidator.IsValidRange(clip.StartFrame, clip.EndFrame))
        {
            throw new ArgumentOutOfRangeException(nameof(clip), "開始フレームは0以上、終了フレームは開始フレーム以上である必要があります。");
        }
        if (!TimelineValidator.CanPlace(clip, layer.Objects, clip.StartFrame, clip.EndFrame))
        {
            throw new ArgumentException($"クリップ '{clip.Id}' はレイヤー '{layer.Id}' のフレーム {clip.StartFrame} から {clip.EndFrame} にある別のクリップと重なります。", nameof(clip));
        }

        if (string.IsNullOrWhiteSpace(clip.Id))
        {
            clip.Id = Guid.NewGuid().ToString();
        }

        ExecuteCommand(new AddClipCommand(layer, clip));
        return clip;
    }

    public ClipObject AddClip(LayerObject layer, string typeId, int startFrame, int endFrame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(layer);
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);

        TimelineObject timeline = GetCurrentTimeline();
        if (!timeline.Layers.Contains(layer))
        {
            throw new ArgumentException("指定したレイヤーは現在のタイムラインに含まれていません。", nameof(layer));
        }
        if (startFrame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startFrame), "開始フレームは0以上である必要があります。");
        }
        if (endFrame < startFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(endFrame), "終了フレームは開始フレーム以上である必要があります。");
        }
        ClipObject clip = CreateClip(typeId);
        if (!TimelineValidator.CanPlace(clip, layer.Objects, startFrame, endFrame))
        {
            throw new ArgumentException($"フレーム {startFrame} から {endFrame} は、レイヤー '{layer.Id}' にある別のクリップと重なります。", nameof(endFrame));
        }
        clip.StartFrame = startFrame;
        clip.EndFrame = endFrame;
        ExecuteCommand(new AddClipCommand(layer, clip));
        return clip;
    }

    public void RemoveClips(IEnumerable<ClipObject> clips)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(clips);

        List<ClipObject> targets = DeduplicateClips(clips, nameof(clips));
        List<LayerObject> ownerLayers = FindOwnerLayers(targets, nameof(clips));
        for (int i = 0; i < targets.Count; i++)
        {
            ExecuteCommand(new ClipRemoveCommand(targets[i], ownerLayers[i]));
        }
    }

    public void MoveClips(IEnumerable<ClipMove> moves)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(moves);

        List<ClipMoveInfo> moveInfos = new();
        HashSet<ClipObject> seenClips = new(ReferenceEqualityComparer.Instance);
        foreach (ClipMove move in moves)
        {
            ArgumentNullException.ThrowIfNull(move, nameof(moves));
            if (!seenClips.Add(move.Clip))
            {
                throw new ArgumentException("同じクリップが複数回指定されています。", nameof(moves));
            }
            if (move.NewStartFrame < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(moves), "開始フレームは0以上である必要があります。");
            }
            if (move.NewEndFrame < move.NewStartFrame)
            {
                throw new ArgumentOutOfRangeException(nameof(moves), "終了フレームは開始フレーム以上である必要があります。");
            }
            LayerObject sourceLayer = FindOwnerLayer(move.Clip, nameof(moves));
            if (!GetCurrentTimeline().Layers.Contains(move.TargetLayer))
            {
                throw new ArgumentException("指定した移動先レイヤーは現在のタイムラインに含まれていません。", nameof(moves));
            }

            moveInfos.Add(new ClipMoveInfo(
                move.Clip,
                sourceLayer,
                move.TargetLayer,
                move.Clip.StartFrame,
                move.Clip.EndFrame,
                move.NewStartFrame,
                move.NewEndFrame));
        }

        List<ClipMovePlan> plans = new(moveInfos.Count);
        foreach (ClipMoveInfo info in moveInfos)
        {
            plans.Add(new ClipMovePlan(info.TargetObject, info.TargetLayer, info.NewStartFrame, info.NewEndFrame));
        }
        if (!EditValidator.CanMoveAll(plans))
        {
            throw new ArgumentException("移動後のクリップが移動先のレイヤーにある別のクリップ、または移動する別のクリップと重なります。", nameof(moves));
        }

        if (moveInfos.Count > 0)
        {
            ExecuteCommand(new MoveClipsCommand(moveInfos));
        }
    }

    public void ResizeClip(ClipObject clip, int newStartFrame, int newEndFrame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(clip);

        LayerObject ownerLayer = FindOwnerLayer(clip, nameof(clip));
        if (newStartFrame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newStartFrame), "開始フレームは0以上である必要があります。");
        }
        if (newEndFrame < newStartFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(newEndFrame), "終了フレームは開始フレーム以上である必要があります。");
        }
        if (!TimelineValidator.CanPlace(clip, ownerLayer.Objects, newStartFrame, newEndFrame))
        {
            throw new ArgumentException($"クリップ '{clip.Id}' の新しい範囲 {newStartFrame} から {newEndFrame} は、レイヤー '{ownerLayer.Id}' にある別のクリップと重なります。", nameof(clip));
        }

        ExecuteCommand(new ClipResizeCommand(clip, clip.StartFrame, newStartFrame, clip.EndFrame, newEndFrame));
    }

    public void RollEditClips(ClipObject clip, int newStartFrame, int newEndFrame, ClipObject adjacentClip, int adjacentNewStartFrame, int adjacentNewEndFrame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(adjacentClip);
        if (ReferenceEquals(clip, adjacentClip))
        {
            throw new ArgumentException("同じクリップを2回指定することはできません。", nameof(adjacentClip));
        }
        if (newStartFrame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newStartFrame), "開始フレームは0以上である必要があります。");
        }
        if (newEndFrame < newStartFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(newEndFrame), "終了フレームは開始フレーム以上である必要があります。");
        }
        if (adjacentNewStartFrame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(adjacentNewStartFrame), "開始フレームは0以上である必要があります。");
        }
        if (adjacentNewEndFrame < adjacentNewStartFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(adjacentNewEndFrame), "終了フレームは開始フレーム以上である必要があります。");
        }

        LayerObject ownerLayer = FindOwnerLayer(clip, nameof(clip));
        LayerObject adjacentOwnerLayer = FindOwnerLayer(adjacentClip, nameof(adjacentClip));
        if (!ReferenceEquals(ownerLayer, adjacentOwnerLayer))
        {
            throw new ArgumentException("ロールエディットする2つのクリップは同じレイヤーに属している必要があります。", nameof(adjacentClip));
        }
        if (!TimelineValidator.CanRollEdit(clip, newStartFrame, newEndFrame, adjacentClip, adjacentNewStartFrame, adjacentNewEndFrame, ownerLayer.Objects))
        {
            throw new ArgumentException("ロールエディット後のクリップが別のクリップと重なります、または範囲が無効です。", nameof(clip));
        }

        ExecuteCommand(new ClipResizeCommand(clip, clip.StartFrame, newStartFrame, clip.EndFrame, newEndFrame));
        ExecuteCommand(new ClipResizeCommand(adjacentClip, adjacentClip.StartFrame, adjacentNewStartFrame, adjacentClip.EndFrame, adjacentNewEndFrame));
    }

    public void SplitClips(IEnumerable<ClipObject> clips, int splitFrame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(clips);

        List<ClipObject> targets = DeduplicateClips(clips, nameof(clips));
        List<LayerObject> ownerLayers = FindOwnerLayers(targets, nameof(clips));
        foreach (ClipObject clip in targets)
        {
            if (!TimelineValidator.CanSplit(clip, splitFrame))
            {
                throw new ArgumentOutOfRangeException(nameof(splitFrame), $"クリップ '{clip.Id}' はフレーム {splitFrame} で分割できません。");
            }
        }

        SplitContext? splitContext = null;
        if (_projectState.CurrentProjectInfo is { } projectInfo)
        {
            splitContext = new SplitContext { FrameRate = projectInfo.Framerate };
        }

        for (int i = 0; i < targets.Count; i++)
        {
            ExecuteCommand(new ClipsSplitCommand([targets[i]], [ownerLayers[i]], splitFrame, splitContext));
        }
    }

    public void SetClipsActive(IEnumerable<ClipObject> clips, bool isActive)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(clips);

        List<ClipObject> targets = DeduplicateClips(clips, nameof(clips));
        FindOwnerLayers(targets, nameof(clips));
        if (targets.Count > 0)
        {
            ExecuteCommand(new ClipsIsActiveChangeCommand(targets, isActive));
        }
    }

    public void AddTimeline(TimelineObject timeline)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(timeline);

        MetasiaEditorProject project = GetCurrentProject();
        if (project.Timelines.Contains(timeline))
        {
            throw new ArgumentException("指定したタイムラインはすでにプロジェクトに含まれています。", nameof(timeline));
        }

        ExecuteCommand(new TimelineAddCommand(project, timeline));
    }

    public void RemoveTimeline(TimelineObject timeline)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(timeline);

        MetasiaEditorProject project = GetCurrentProject();
        if (!project.Timelines.Contains(timeline))
        {
            throw new ArgumentException("指定したタイムラインはプロジェクトに含まれていません。", nameof(timeline));
        }
        if (timeline.Id == project.ProjectFile.RootTimelineId)
        {
            throw new InvalidOperationException("ルートタイムラインは削除できません。");
        }

        ExecuteCommand(new TimelineRemoveCommand(project, timeline));
    }

    public void SetString(IMetasiaObject owner, string propertyIdentifier, string value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(value);
        EditablePropertyInfo info = ResolveProperty(owner, propertyIdentifier, typeof(string));
        string? before = info.PropertyValue as string;
        ExecuteCommand(new StringValueChangeCommand(
            [new StringValueChangeCommand.StringValueChangeInfo(owner, propertyIdentifier, before, value)]));
    }

    public void SetBool(IMetasiaObject owner, string propertyIdentifier, bool value)
    {
        EnsureActive();
        EditablePropertyInfo info = ResolveProperty(owner, propertyIdentifier, typeof(bool));
        bool before = info.PropertyValue is bool current && current;
        ExecuteCommand(new BoolValueChangeCommand(
            [new BoolValueChangeCommand.BoolValueChangeInfo(owner, propertyIdentifier, before, value)]));
    }

    public void SetColor(IMetasiaObject owner, string propertyIdentifier, ColorRgb8 value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(value);
        EditablePropertyInfo info = ResolveProperty(owner, propertyIdentifier, typeof(ColorRgb8));
        ColorRgb8 before = (ColorRgb8?)info.PropertyValue
            ?? throw new InvalidOperationException($"プロパティ '{propertyIdentifier}' の現在値が取得できません。");
        ExecuteCommand(new ColorValueChangeCommand(
            [new ColorValueChangeCommand.ColorValueChangeInfo(owner, propertyIdentifier, before.Clone(), value.Clone())]));
    }

    public void SetFont(IMetasiaObject owner, string propertyIdentifier, MetaFontParam value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(value);
        EditablePropertyInfo info = ResolveProperty(owner, propertyIdentifier, typeof(MetaFontParam));
        MetaFontParam before = (MetaFontParam?)info.PropertyValue
            ?? throw new InvalidOperationException($"プロパティ '{propertyIdentifier}' の現在値が取得できません。");
        ExecuteCommand(new FontParamValueChangeCommand(
            [new FontParamValueChangeCommand.FontParamValueChangeInfo(owner, propertyIdentifier, before.Clone(), value.Clone())]));
    }

    public void SetLayerTarget(IMetasiaObject owner, string propertyIdentifier, LayerTarget value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(value);
        EditablePropertyInfo info = ResolveProperty(owner, propertyIdentifier, typeof(LayerTarget));
        LayerTarget before = (LayerTarget?)info.PropertyValue
            ?? throw new InvalidOperationException($"プロパティ '{propertyIdentifier}' の現在値が取得できません。");
        ExecuteCommand(new LayerTargetValueChangeCommand(
            [new LayerTargetValueChangeCommand.LayerTargetValueChangeInfo(owner, propertyIdentifier, before.Clone(), value.Clone())]));
    }

    public void SetDoubleParamValue(MetaDoubleParam param, double value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ExecuteCommand(new DoubleParamValueChangeCommand(param, value));
    }

    public void SetIntParamValue(MetaIntParam param, int value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ExecuteCommand(new IntParamValueChangeCommand(param, value));
    }

    public void SetEnumParamIndex(MetaEnumParam param, int selectedIndex)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ExecuteCommand(new EnumValueChangeCommand(string.Empty, param, param.SelectedIndex, selectedIndex));
    }

    public void SetBlendMode(BlendModeParam param, BlendModeKind value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ExecuteCommand(new BlendModeParamValueChangeCommand(param, value));
    }

    public void SetMediaPath(MediaPath target, MediaPath newPath)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(newPath);
        ExecuteCommand(new MediaPathChangeCommand(target, newPath));
    }

    public void SetNumberPointValue(MetaNumberParam<double> param, CoordPoint point, double value)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ArgumentNullException.ThrowIfNull(point);
        CoordPoint targetPoint = ResolveNumberPoint(param, point);
        double difference = value - targetPoint.Value;
        ExecuteCommand(new CoordPointsValueChangeCommand(
            [new CoordPointsValueChangeCommand.CoordPointValueChangeInfo(param, targetPoint, difference)]));
    }

    public void MoveNumberPoint(MetaNumberParam<double> param, CoordPoint point, int frame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ArgumentNullException.ThrowIfNull(point);
        CoordPoint targetPoint = ResolveNumberPoint(param, point);
        ExecuteCommand(new CoordPointFrameChangeCommand(param, targetPoint, targetPoint.Frame, frame));
    }

    public void AddNumberPoint(MetaNumberParam<double> param, CoordPoint point)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ArgumentNullException.ThrowIfNull(point);
        if (FindNumberPoint(param, point.Id) is not null)
        {
            throw new ArgumentException($"点 '{point.Id}' はすでにパラメータに含まれています。", nameof(point));
        }
        ExecuteCommand(new AddCoordPointCommand(param, point));
    }

    public void RemoveNumberPoint(MetaNumberParam<double> param, CoordPoint point)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ArgumentNullException.ThrowIfNull(point);
        CoordPoint targetPoint = ResolveNumberPoint(param, point);
        if (!param.Params.Contains(targetPoint))
        {
            throw new ArgumentException("始点と終点は削除できません。中間点を指定してください。", nameof(point));
        }
        ExecuteCommand(new RemoveCoordPointCommand(param, targetPoint));
    }

    public void SetNumberPointInterpolation(MetaNumberParam<double> param, CoordPoint point, InterpolationLogicBase interpolationLogic)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(interpolationLogic);
        CoordPoint targetPoint = ResolveNumberPoint(param, point);
        ExecuteCommand(new InterpolationLogicChangeCommand(interpolationLogic, targetPoint));
    }

    public void SetNumberParamMovable(MetaNumberParam<double> param, bool isMovable)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(param);
        ExecuteCommand(new MetaNumberParamIsMovableChangeCommand<double>(param, isMovable));
    }

    public void AddVisualEffect(IRenderable target, VisualEffectBase effect)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (target.VisualEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトはすでに追加されています。", nameof(effect));
        }
        ExecuteCommand(new VisualEffectAddCommand(target, effect));
    }

    public VisualEffectBase AddVisualEffect(IRenderable target, string typeId)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);

        VisualEffectBase effect = TypeCatalogSupport.Create<VisualEffectBase>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.VisualEffect),
            typeId);
        ExecuteCommand(new VisualEffectAddCommand(target, effect));
        return effect;
    }

    public void RemoveVisualEffect(IRenderable target, VisualEffectBase effect)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.VisualEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        ExecuteCommand(new VisualEffectRemoveCommand(target, effect));
    }

    public void MoveVisualEffect(IRenderable target, VisualEffectBase effect, int newIndex)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.VisualEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        if (newIndex < 0 || newIndex >= target.VisualEffects.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(newIndex), "移動先のインデックスが範囲外です。");
        }
        ExecuteCommand(new VisualEffectMoveCommand(target, effect, newIndex));
    }

    public void SetVisualEffectActive(IRenderable target, VisualEffectBase effect, bool isActive)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.VisualEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        ExecuteCommand(new VisualEffectIsActiveChangeCommand(target, effect, isActive));
    }

    public void AddAudioEffect(IAudible target, AudioEffectBase effect)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (target.AudioEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトはすでに追加されています。", nameof(effect));
        }
        ExecuteCommand(new AudioEffectAddCommand(target, effect));
    }

    public AudioEffectBase AddAudioEffect(IAudible target, string typeId)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);

        AudioEffectBase effect = TypeCatalogSupport.Create<AudioEffectBase>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.AudioEffect),
            typeId);
        ExecuteCommand(new AudioEffectAddCommand(target, effect));
        return effect;
    }

    public void RemoveAudioEffect(IAudible target, AudioEffectBase effect)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.AudioEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        ExecuteCommand(new AudioEffectRemoveCommand(target, effect));
    }

    public void MoveAudioEffect(IAudible target, AudioEffectBase effect, int newIndex)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.AudioEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        if (newIndex < 0 || newIndex >= target.AudioEffects.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(newIndex), "移動先のインデックスが範囲外です。");
        }
        ExecuteCommand(new AudioEffectMoveCommand(target, effect, newIndex));
    }

    public void SetAudioEffectActive(IAudible target, AudioEffectBase effect, bool isActive)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effect);
        if (!target.AudioEffects.Contains(effect))
        {
            throw new ArgumentException("指定したエフェクトは対象に含まれていません。", nameof(effect));
        }
        ExecuteCommand(new AudioEffectIsActiveChangeCommand(target, effect, isActive));
    }

    public void AddLayer(TimelineObject timeline, LayerObject layer)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(layer);

        MetasiaEditorProject project = GetCurrentProject();
        if (!project.Timelines.Contains(timeline))
        {
            throw new ArgumentException("指定したタイムラインはプロジェクトに含まれていません。", nameof(timeline));
        }
        if (timeline.Layers.Contains(layer))
        {
            throw new ArgumentException("指定したレイヤーはすでにタイムラインに含まれています。", nameof(layer));
        }
        ExecuteCommand(new LayerAddCommand(timeline, layer));
    }

    public void SetLayerActive(LayerObject layer, bool isActive)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(layer);
        if (!GetCurrentTimeline().Layers.Contains(layer))
        {
            throw new ArgumentException("指定したレイヤーは現在のタイムラインに含まれていません。", nameof(layer));
        }
        ExecuteCommand(new LayerIsActiveChangeCommand(layer, isActive));
    }

    public void SetTimelineSelectionRange(TimelineObject timeline, int startFrame, int endFrame)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(timeline);
        ExecuteCommand(new TimelineSelectionRangeChangeCommand(timeline, startFrame, endFrame));
    }

    private ClipObject CreateClip(string typeId)
    {
        return TypeCatalogSupport.Create<ClipObject>(
            TypeCatalogSupport.ResolveType(_typeRegistry, typeId, TypeKind.Clip),
            typeId);
    }

    private static EditablePropertyInfo ResolveProperty(IMetasiaObject owner, string propertyIdentifier, Type expectedType)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyIdentifier);

        EditablePropertyInfo? info = ObjectPropertyFinder.FindEditableProperties(owner)
            .FirstOrDefault(x => x.Identifier == propertyIdentifier);
        if (info is null)
        {
            throw new ArgumentException($"オブジェクト '{owner.Id}' にプロパティ '{propertyIdentifier}' はありません。", nameof(propertyIdentifier));
        }
        if (info.Type != expectedType)
        {
            throw new ArgumentException($"プロパティ '{propertyIdentifier}' の型は {info.Type.Name} で、{expectedType.Name} ではありません。", nameof(propertyIdentifier));
        }
        return info;
    }

    private static CoordPoint ResolveNumberPoint(MetaNumberParam<double> param, CoordPoint point)
    {
        return FindNumberPoint(param, point.Id)
            ?? throw new ArgumentException($"点 '{point.Id}' は指定したMetaNumberParamに含まれていません。", nameof(point));
    }

    private static CoordPoint? FindNumberPoint(MetaNumberParam<double> param, string pointId)
    {
        if (param.StartPoint.Id == pointId)
        {
            return param.StartPoint;
        }
        if (param.EndPoint.Id == pointId)
        {
            return param.EndPoint;
        }
        return param.Params.FirstOrDefault(p => p.Id == pointId);
    }

    private void ExecuteCommand(IEditCommand command)
    {
        _commands.Add(command);
        try
        {
            command.Execute();
        }
        catch
        {
            _commands.RemoveAt(_commands.Count - 1);
            try
            {
                command.Undo();
            }
            catch
            {
            }
            throw;
        }
    }

    private void EnsureActive()
    {
        if (_isClosed)
        {
            throw new InvalidOperationException("EditSessionはEditのコールバックの外では使用できません。");
        }
    }

    private TimelineObject GetCurrentTimeline()
    {
        return _projectState.CurrentTimeline
            ?? throw new InvalidOperationException("タイムラインが開かれていません。");
    }

    private MetasiaEditorProject GetCurrentProject()
    {
        return _projectState.CurrentProject
            ?? throw new InvalidOperationException("プロジェクトが開かれていません。");
    }

    private LayerObject FindOwnerLayer(ClipObject clip, string paramName)
    {
        TimelineObject timeline = GetCurrentTimeline();
        foreach (LayerObject layer in timeline.Layers)
        {
            if (layer.Objects.Contains(clip))
            {
                return layer;
            }
        }

        throw new ArgumentException($"クリップ '{clip.Id}' は現在のタイムラインに含まれていません。", paramName);
    }

    private List<LayerObject> FindOwnerLayers(List<ClipObject> clips, string paramName)
    {
        List<LayerObject> ownerLayers = new(clips.Count);
        foreach (ClipObject clip in clips)
        {
            ownerLayers.Add(FindOwnerLayer(clip, paramName));
        }
        return ownerLayers;
    }

    private static List<ClipObject> DeduplicateClips(IEnumerable<ClipObject> clips, string paramName)
    {
        List<ClipObject> result = new();
        HashSet<ClipObject> seen = new(ReferenceEqualityComparer.Instance);
        foreach (ClipObject clip in clips)
        {
            ArgumentNullException.ThrowIfNull(clip, paramName);
            if (seen.Add(clip))
            {
                result.Add(clip);
            }
        }
        return result;
    }
}

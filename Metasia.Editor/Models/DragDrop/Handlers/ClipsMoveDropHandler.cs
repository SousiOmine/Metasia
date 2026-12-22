using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Metasia.Editor.Models.DragDropData;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.ViewModels.Timeline;

namespace Metasia.Editor.Models.DragDrop.Handlers;

/// <summary>
/// タイムライン内のクリップ移動を処理するハンドラ
/// </summary>
public class ClipsMoveDropHandler : IDropHandler
{
    private readonly ISelectionState _selectionState;
    private readonly ITimelineViewStateStore _timelineViewStateStore;

    public int Priority => 10;

    public ClipsMoveDropHandler(
        ISelectionState selectionState,
        ITimelineViewStateStore timelineViewStateStore)
    {
        _selectionState = selectionState;
        _timelineViewStateStore = timelineViewStateStore;
    }

    public bool CanHandle(IDataTransfer data, DropTargetContext context)
    {
        var id = data.TryGetValue(DragDropFormats.ClipsMove);
        return id != null && DragDropFormats.PeekData<ClipsMoveDragData>(id) != null;
    }

    public DropPreviewResult HandleDragOver(IDataTransfer data, DropTargetContext context)
    {
        var id = data.TryGetValue(DragDropFormats.ClipsMove);
        var dragData = DragDropFormats.PeekData<ClipsMoveDragData>(id);
        if (dragData is null || _selectionState.SelectedClips.Count() == 0)
        {
            return DropPreviewResult.None;
        }

        var dropInfo = CreateDropTargetContext(dragData, context);
        if (!dropInfo.CanDrop)
        {
            return DropPreviewResult.None;
        }

        var viewState = _timelineViewStateStore.GetViewState(context.Timeline.Id);

        ClipInteractor.ApplyMoveSnapping(
            dropInfo,
            _selectionState.SelectedClips,
            context.Timeline,
            viewState.Frame_Per_DIP);

        var moves = ClipInteractor.CreateMoveClips(
            dropInfo,
            context.Timeline,
            context.TargetLayer,
            _selectionState.SelectedClips);

        if (moves is null)
        {
            return DropPreviewResult.None;
        }

        var operation = new DropOperation("クリップの移動", session => session.MoveClips(moves));
        return DropPreviewResult.Move(operation);
    }

    public Task<DropOperation?> HandleDropAsync(IDataTransfer data, DropTargetContext context)
    {
        var id = data.TryGetValue(DragDropFormats.ClipsMove);
        var dragData = DragDropFormats.RetrieveData<ClipsMoveDragData>(id);
        if (dragData is null || _selectionState.SelectedClips.Count() == 0)
        {
            return Task.FromResult<DropOperation?>(null);
        }

        var dropInfo = CreateDropTargetContext(dragData, context);
        if (!dropInfo.CanDrop)
        {
            return Task.FromResult<DropOperation?>(null);
        }

        var viewState = _timelineViewStateStore.GetViewState(context.Timeline.Id);

        ClipInteractor.ApplyMoveSnapping(
            dropInfo,
            _selectionState.SelectedClips,
            context.Timeline,
            viewState.Frame_Per_DIP);

        var moves = ClipInteractor.CreateMoveClips(
            dropInfo,
            context.Timeline,
            context.TargetLayer,
            _selectionState.SelectedClips);

        if (moves is null)
        {
            return Task.FromResult<DropOperation?>(null);
        }

        return Task.FromResult<DropOperation?>(new DropOperation("クリップの移動", session => session.MoveClips(moves)));
    }

    private ClipsDropTargetContext CreateDropTargetContext(ClipsMoveDragData dragData, DropTargetContext context)
    {
        return new ClipsDropTargetContext(
            dragData.ReferencedClipVM,
            dragData.DraggingFrameOffsetX,
            context.TargetFrame,
            canDrop: true);
    }
}

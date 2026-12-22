using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Editor.Models.DragDrop;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels.Timeline;

public class LayerCanvasViewModelFactory : ILayerCanvasViewModelFactory
{
    private readonly IClipViewModelFactory _clipViewModelFactory;
    private readonly ISelectionState selectionState;
    private readonly IEditCommandManager editCommandManager;
    private readonly IEditingService editingService;
    private readonly IProjectState projectState;
    private readonly ITimelineViewStateStore timelineViewStateStore;
    private readonly IDropHandlerRegistry dropHandlerRegistry;
    private readonly INewObjectSelectViewModelFactory _newObjectSelectViewModelFactory;

    public LayerCanvasViewModelFactory(
        IClipViewModelFactory clipViewModelFactory,
        ISelectionState selectionState,
        IEditCommandManager editCommandManager,
        IEditingService editingService,
        IProjectState projectState,
        ITimelineViewStateStore timelineViewStateStore,
        IDropHandlerRegistry dropHandlerRegistry,
        INewObjectSelectViewModelFactory newObjectSelectViewModelFactory)
    {
        ArgumentNullException.ThrowIfNull(clipViewModelFactory);
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(timelineViewStateStore);
        ArgumentNullException.ThrowIfNull(dropHandlerRegistry);
        ArgumentNullException.ThrowIfNull(newObjectSelectViewModelFactory);
        _clipViewModelFactory = clipViewModelFactory;
        this.selectionState = selectionState;
        this.editCommandManager = editCommandManager;
        this.editingService = editingService;
        this.projectState = projectState;
        this.timelineViewStateStore = timelineViewStateStore;
        this.dropHandlerRegistry = dropHandlerRegistry;
        _newObjectSelectViewModelFactory = newObjectSelectViewModelFactory;
    }

    public LayerCanvasViewModel Create(TimelineViewModel parentTimelineViewModel, LayerObject targetLayerObject)
    {
        ArgumentNullException.ThrowIfNull(parentTimelineViewModel);
        ArgumentNullException.ThrowIfNull(targetLayerObject);
        var viewState = timelineViewStateStore.GetViewState(parentTimelineViewModel.Timeline.Id);
        return new LayerCanvasViewModel(
            parentTimelineViewModel,
            targetLayerObject,
            _clipViewModelFactory,
            projectState,
            selectionState,
            editCommandManager,
            editingService,
            viewState,
            dropHandlerRegistry,
            _newObjectSelectViewModelFactory);
    }

}

using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.ViewModels.Timeline;

public class ClipViewModelFactory : IClipViewModelFactory
{
    private readonly IEditCommandManager editCommandManager;
    private readonly IEditingService editingService;
    private readonly ITimelineViewStateStore timelineViewStateStore;
    private readonly IClipColorProvider clipColorProvider;
    private readonly ISelectionState selectionState;
    private readonly IProjectState projectState;
    private readonly IFileDialogService fileDialogService;
    private readonly ILogger<ClipViewModel> _logger;

    public ClipViewModelFactory(
        IEditCommandManager editCommandManager,
        IEditingService editingService,
        ITimelineViewStateStore timelineViewStateStore,
        IClipColorProvider clipColorProvider,
        ISelectionState selectionState,
        IProjectState projectState,
        IFileDialogService fileDialogService,
        ILogger<ClipViewModel>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(timelineViewStateStore);
        ArgumentNullException.ThrowIfNull(clipColorProvider);
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(fileDialogService);
        this.editCommandManager = editCommandManager;
        this.editingService = editingService;
        this.timelineViewStateStore = timelineViewStateStore;
        this.clipColorProvider = clipColorProvider;
        this.selectionState = selectionState;
        this.projectState = projectState;
        this.fileDialogService = fileDialogService;
        _logger = logger ?? NullLogger<ClipViewModel>.Instance;
    }

    public ClipViewModel Create(ClipObject targetObject, TimelineViewModel parentTimeline)
    {
        ArgumentNullException.ThrowIfNull(targetObject);
        ArgumentNullException.ThrowIfNull(parentTimeline);
        var viewState = timelineViewStateStore.GetViewState(parentTimeline.Timeline.Id);
        return new ClipViewModel(targetObject, parentTimeline, editCommandManager, editingService, viewState, clipColorProvider, selectionState, projectState, fileDialogService, _logger);
    }
}

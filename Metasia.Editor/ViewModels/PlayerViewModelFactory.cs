using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.ViewModels;

public class PlayerViewModelFactory : IPlayerViewModelFactory
{
    private readonly ISelectionState selectionState;
    private readonly IPlaybackState playbackState;
    private readonly IEditCommandManager editCommandManager;
    private readonly IEditingService editingService;
    private readonly IProjectState projectState;
    public PlayerViewModelFactory(ISelectionState selectionState, IPlaybackState playbackState, IEditCommandManager editCommandManager, IEditingService editingService, IProjectState projectState)
    {
        ArgumentNullException.ThrowIfNull(selectionState);
        ArgumentNullException.ThrowIfNull(playbackState);
        ArgumentNullException.ThrowIfNull(editCommandManager);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(projectState);
        this.selectionState = selectionState;
        this.playbackState = playbackState;
        this.editCommandManager = editCommandManager;
        this.editingService = editingService;
        this.projectState = projectState;
    }
    public PlayerViewModel Create(TimelineObject timeline, ProjectInfo projectInfo)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(projectInfo);
        return new PlayerViewModel(timeline, projectInfo, selectionState, playbackState, projectState, editCommandManager, editingService);
    }
}

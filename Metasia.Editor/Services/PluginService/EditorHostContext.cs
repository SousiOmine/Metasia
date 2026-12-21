using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Abstractions.Logging;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;

namespace Metasia.Editor.Services.PluginService;

internal sealed class EditorHostContext : IEditorHostContext
{
    public EditorHostContext(
        IEditCommandManager editCommandManager,
        ISelectionState selectionState,
        ITimelineViewStateStore timelineViewStateStore,
        IPlaybackState playbackState,
        INotificationService notificationService,
        IPluginLogger logger,
        IProjectService projectService)
    {
        EditCommandManager = editCommandManager;
        SelectionState = selectionState;
        TimelineViewStateStore = timelineViewStateStore;
        PlaybackState = playbackState;
        NotificationService = notificationService;
        Logger = logger;
        ProjectService = projectService;
    }

    public IEditCommandManager EditCommandManager { get; }

    public ISelectionState SelectionState { get; }

    public ITimelineViewStateStore TimelineViewStateStore { get; }

    public IPlaybackState PlaybackState { get; }

    public INotificationService NotificationService { get; }

    public IPluginLogger Logger { get; }

    public IProjectService ProjectService { get; }
}

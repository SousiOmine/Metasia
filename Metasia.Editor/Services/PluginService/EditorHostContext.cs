using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Abstractions.Logging;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Abstractions.Types;

namespace Metasia.Editor.Services.PluginService;

internal sealed class EditorHostContext : IEditorHostContext
{
    public EditorHostContext(
        ISelectionState selectionState,
        ITimelineViewStateStore timelineViewStateStore,
        IPlaybackState playbackState,
        INotificationService notificationService,
        IPluginLogger logger,
        IProjectService projectService,
        IProjectLifecycleService projectLifecycleService,
        IEditingService editingService,
        ITimelineService timelineService,
        IPropertyService propertyService,
        ITypeCatalog typeCatalog,
        IRenderService renderService,
        string pluginDataDirectory)
    {
        SelectionState = selectionState;
        TimelineViewStateStore = timelineViewStateStore;
        PlaybackState = playbackState;
        NotificationService = notificationService;
        Logger = logger;
        ProjectService = projectService;
        ProjectLifecycleService = projectLifecycleService;
        EditingService = editingService;
        TimelineService = timelineService;
        PropertyService = propertyService;
        TypeCatalog = typeCatalog;
        RenderService = renderService;
        PluginDataDirectory = pluginDataDirectory;
    }

    public ISelectionState SelectionState { get; }

    public ITimelineViewStateStore TimelineViewStateStore { get; }

    public IPlaybackState PlaybackState { get; }

    public INotificationService NotificationService { get; }

    public IPluginLogger Logger { get; }

    public IProjectService ProjectService { get; }

    public IProjectLifecycleService ProjectLifecycleService { get; }

    public IEditingService EditingService { get; }

    public ITimelineService TimelineService { get; }

    public IPropertyService PropertyService { get; }

    public ITypeCatalog TypeCatalog { get; }

    public IRenderService RenderService { get; }

    public string PluginDataDirectory { get; }
}

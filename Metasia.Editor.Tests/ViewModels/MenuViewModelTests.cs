using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Core.Render.Cache;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Models.ProjectGenerate;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.ViewModels;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.ViewModels.Notifications;
using Metasia.Editor.ViewModels.Timeline;
using ReactiveUI;
using System.Reactive;
using SkiaSharp;
using System.IO;
using Avalonia.Platform.Storage;
using Moq;
using Metasia.Editor.Models;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;

namespace Metasia.Editor.Tests.ViewModels;

[TestFixture]
public class MenuViewModelTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "metasia-menu-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, true);
        }
    }

    [Test]
    public async Task OpenNotifications_InvokesNotificationInteraction()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        using var viewModel = CreateViewModel(notificationService, notificationCenter);
        var invoked = false;

        viewModel.OpenNotificationsInteraction.RegisterHandler(interaction =>
        {
            invoked = true;
            Assert.That(interaction.Input, Is.SameAs(notificationCenter));
            interaction.SetOutput(Unit.Default);
        });

        viewModel.OpenNotifications.Execute(null);
        await Task.Delay(50);

        Assert.That(invoked, Is.True);
    }

    [Test]
    public async Task OpenProjectSettings_IsDisabledWhileNoProjectIsOpen()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState);

        Assert.That(viewModel.CanOpenProjectSettings, Is.False);
        Assert.That(viewModel.OpenProjectSettings.CanExecute(null), Is.False);

        var project = ProjectGenerator.CreateInMemoryProject(
            new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));
        await projectState.LoadProjectAsync(project);

        Assert.That(viewModel.CanOpenProjectSettings, Is.True);
        Assert.That(viewModel.OpenProjectSettings.CanExecute(null), Is.True);

        projectState.CloseProject();

        Assert.That(viewModel.CanOpenProjectSettings, Is.False);
        Assert.That(viewModel.OpenProjectSettings.CanExecute(null), Is.False);
    }

    [Test]
    public async Task CreateNewProject_WhenInteractionFails_ShowsErrorNotification()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        using var viewModel = CreateViewModel(notificationService, notificationCenter);

        viewModel.NewProjectInteraction.RegisterHandler(_ => throw new InvalidOperationException("boom"));

        viewModel.CreateNewProject.Execute(null);
        await Task.Delay(50);

        Assert.That(notificationService.Notifications, Has.Count.EqualTo(1));
        Assert.That(notificationService.Notifications[0].Title, Is.EqualTo("新規プロジェクト作成失敗"));
    }

    [Test]
    public async Task CreateNewProject_UsesSelectedSettingsThroughLifecycleService()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState);
        viewModel.NewProjectInteraction.RegisterHandler(interaction =>
        {
            interaction.SetOutput((true, new ProjectInfo(24, new SKSize(640, 360), 48000, 2), (MetasiaProject?)null));
        });

        viewModel.CreateNewProject.Execute(null);

        await WaitUntilAsync(() => projectState.CurrentProject is not null);
        Assert.That(projectState.CurrentProjectInfo!.Framerate, Is.EqualTo(24));
        Assert.That(projectState.CurrentProjectInfo.Size.Width, Is.EqualTo(640));
        Assert.That(projectState.CurrentProjectInfo.Size.Height, Is.EqualTo(360));
        Assert.That(projectState.CurrentProjectInfo.AudioSamplingRate, Is.EqualTo(48000));
        Assert.That(projectState.CurrentProjectInfo.AudioChannelLayout, Is.EqualTo(Metasia.Core.Sounds.AudioChannelLayout.Stereo));
        Assert.That(projectState.CurrentProject!.ProjectFilePath, Is.Null);
    }

    [Test]
    public async Task CreateNewProject_WhenDirtyAndUserCancels_DoesNotOpenNewProjectDialog()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        MetasiaEditorProject original = CreateProject("Original");
        await projectState.LoadProjectAsync(original);
        projectState.IsDirty = true;
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState);
        bool dialogShown = false;
        viewModel.NewProjectInteraction.RegisterHandler(interaction =>
        {
            dialogShown = true;
            interaction.SetOutput((false, new ProjectInfo(30, new SKSize(640, 360), 44100, 2), (MetasiaProject?)null));
        });
        int confirmCount = 0;
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
        {
            confirmCount++;
            interaction.SetOutput(ConfirmDialogResult.Cancel);
        });

        viewModel.CreateNewProject.Execute(null);

        await WaitUntilAsync(() => confirmCount == 1);
        await Task.Delay(50);
        Assert.That(dialogShown, Is.False);
        Assert.That(projectState.CurrentProject, Is.SameAs(original));
        Assert.That(projectState.IsDirty, Is.True);
    }

    [Test]
    public async Task CreateNewProject_WhenDirtyAndUserDiscards_CreatesNewProject()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        await projectState.LoadProjectAsync(CreateProject("Original"));
        projectState.IsDirty = true;
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState);
        viewModel.NewProjectInteraction.RegisterHandler(interaction =>
            interaction.SetOutput((true, new ProjectInfo(30, new SKSize(640, 360), 44100, 2), (MetasiaProject?)null)));
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
            interaction.SetOutput(ConfirmDialogResult.Secondary));

        viewModel.CreateNewProject.Execute(null);

        await WaitUntilAsync(() => projectState.CurrentProject is not null && projectState.CurrentProjectInfo!.Size.Width == 640);
        Assert.That(projectState.IsDirty, Is.False);
        Assert.That(notificationService.Notifications, Is.Empty);
    }

    [Test]
    public async Task LoadEditingProject_WhenDirtyAndUserCancels_KeepsCurrentProject()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        MetasiaEditorProject original = CreateProject("Original");
        await projectState.LoadProjectAsync(original);
        projectState.IsDirty = true;
        string openedPath = SaveProjectToFile("open-cancel.mtpj", "Opened");
        var fileDialogService = new FakeFileDialogService { OpenFilePath = openedPath };
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState, fileDialogService);
        int confirmCount = 0;
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
        {
            confirmCount++;
            interaction.SetOutput(ConfirmDialogResult.Cancel);
        });

        viewModel.LoadEditingProject.Execute(null);

        await WaitUntilAsync(() => confirmCount == 1);
        await Task.Delay(50);
        Assert.That(projectState.CurrentProject, Is.SameAs(original));
        Assert.That(projectState.IsDirty, Is.True);
        Assert.That(notificationService.Notifications, Is.Empty);
    }

    [Test]
    public async Task LoadEditingProject_WhenDirtyAndUserDiscards_OpensSelectedProject()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        MetasiaEditorProject original = CreateProject("Original");
        await projectState.LoadProjectAsync(original);
        projectState.IsDirty = true;
        string openedPath = SaveProjectToFile("open-discard.mtpj", "Opened");
        var fileDialogService = new FakeFileDialogService { OpenFilePath = openedPath };
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState, fileDialogService);
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
            interaction.SetOutput(ConfirmDialogResult.Secondary));

        viewModel.LoadEditingProject.Execute(null);

        await WaitUntilAsync(() => projectState.CurrentTimeline?.Id == "Opened");
        Assert.That(projectState.CurrentProject!.ProjectFilePath, Is.EqualTo(Path.GetFullPath(openedPath)));
        Assert.That(projectState.IsDirty, Is.False);
    }

    [Test]
    public async Task LoadEditingProject_WhenDirtyAndUserSaves_SavesBeforeOpening()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        string originalPath = SaveProjectToFile("save-then-open.mtpj", "Original");
        MetasiaEditorProject original = ProjectSaveLoadManager.Load(originalPath);
        original.ProjectFilePath = Path.GetFullPath(originalPath);
        await projectState.LoadProjectAsync(original);
        original.Timelines[0].Layers.Add(new LayerObject("BeforeOpen", "Before Open"));
        projectState.IsDirty = true;
        string openedPath = SaveProjectToFile("save-then-open-target.mtpj", "Opened");
        var fileDialogService = new FakeFileDialogService { OpenFilePath = openedPath };
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState, fileDialogService);
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
            interaction.SetOutput(ConfirmDialogResult.Primary));

        viewModel.LoadEditingProject.Execute(null);

        await WaitUntilAsync(() => projectState.CurrentTimeline?.Id == "Opened");
        Assert.That(ProjectSaveLoadManager.Load(originalPath).Timelines[0].Layers.Any(layer => layer.Id == "BeforeOpen"), Is.True);
    }

    [Test]
    public async Task LoadEditingProject_WithAutoSaveData_RestoresAutoSaveData()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        string filePath = SaveProjectToFile("open-recovery.mtpj", "Original");
        string autoSavePath = filePath + ".autosave";
        MetasiaEditorProject recovered = CreateProject("Original");
        recovered.Timelines[0].Layers.Add(new LayerObject("Recovered", "Recovered"));
        ProjectSaveLoadManager.Save(recovered, autoSavePath);
        var fileDialogService = new FakeFileDialogService { OpenFilePath = filePath };
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState, fileDialogService);
        viewModel.ConfirmInteraction.RegisterHandler(interaction =>
            interaction.SetOutput(ConfirmDialogResult.Primary));

        viewModel.LoadEditingProject.Execute(null);

        await WaitUntilAsync(() => projectState.CurrentProject is not null && projectState.IsDirty);
        Assert.That(projectState.CurrentProject!.ProjectFilePath, Is.EqualTo(Path.GetFullPath(filePath)));
        Assert.That(projectState.CurrentTimeline!.Layers.Any(layer => layer.Id == "Recovered"), Is.True);
    }

    [Test]
    public async Task SaveEditingProject_WithPath_SavesCurrentProject()
    {
        var notificationService = new FakeNotificationService();
        using var notificationCenter = new NotificationCenterViewModel(notificationService);
        var projectState = new ProjectState();
        string filePath = SaveProjectToFile("save-with-path.mtpj", "Original");
        MetasiaEditorProject project = ProjectSaveLoadManager.Load(filePath);
        project.ProjectFilePath = Path.GetFullPath(filePath);
        await projectState.LoadProjectAsync(project);
        project.Timelines[0].Layers.Add(new LayerObject("SavedLayer", "Saved Layer"));
        projectState.IsDirty = true;
        using var viewModel = CreateViewModel(notificationService, notificationCenter, projectState);

        viewModel.SaveEditingProject.Execute(null);

        await WaitUntilAsync(() => !projectState.IsDirty);
        Assert.That(ProjectSaveLoadManager.Load(filePath).Timelines[0].Layers.Any(layer => layer.Id == "SavedLayer"), Is.True);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("条件が時間内に満たされませんでした。");
            }
            await Task.Delay(10);
        }
    }

    private static MetasiaEditorProject CreateProject(string rootTimelineId)
    {
        var timeline = new TimelineObject(rootTimelineId);
        var layer = new LayerObject("Layer1", "Layer 1");
        layer.Objects.Add(new ClipObject("Clip1") { StartFrame = 0, EndFrame = 30 });
        timeline.Layers.Add(layer);
        var project = new MetasiaEditorProject(
            new DirectoryEntity(Path.GetTempPath()),
            new MetasiaProjectFile
            {
                RootTimelineId = rootTimelineId,
                Framerate = 30,
                Resolution = new VideoResolution { Width = 640, Height = 360 },
                AudioSamplingRate = 44100,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
        project.Timelines.Add(timeline);
        return project;
    }

    private string SaveProjectToFile(string fileName, string rootTimelineId)
    {
        string path = Path.Combine(_tempDirectory, fileName);
        ProjectSaveLoadManager.Save(CreateProject(rootTimelineId), path);
        return path;
    }

    private static MenuViewModel CreateViewModel(
        FakeNotificationService notificationService,
        NotificationCenterViewModel notificationCenterViewModel,
        ProjectState? projectState = null,
        FakeFileDialogService? fileDialogService = null)
    {
        projectState ??= new ProjectState();
        var selectionState = new SelectionState();
        var playbackState = new FakePlaybackState();
        var editCommandManager = new EditCommandManager(projectState);
        var editingService = new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry());
        var lifecycleService = new ProjectLifecycleService(projectState, editingService, playbackState, selectionState);
        fileDialogService ??= new FakeFileDialogService();
        var projectUiWorkflow = new ProjectUiWorkflow(lifecycleService, lifecycleService, fileDialogService);

        // プレイヤーとタイムラインはプロジェクト読み込み時にViewModelを生成するため、
        // メニューの状態確認テストでは別のProjectStateを使い、ダミーfactoryの例外を避ける。
        var childProjectState = new ProjectState();
        var playerParentViewModel = new PlayerParentViewModel(
            new FakeKeyBindingService(),
            new DummyPlayerViewModelFactory(),
            childProjectState,
            new FakePlaybackState(),
            new TimelineViewStateStore(),
            new EditingService(editCommandManager, childProjectState, new Metasia.Core.Xml.TypeRegistry()),
            selectionState);

        var timelineParentViewModel = new TimelineParentViewModel(new DummyTimelineViewModelFactory(), childProjectState);

        return new MenuViewModel(
            playerParentViewModel,
            timelineParentViewModel,
            new FakeKeyBindingService(),
            fileDialogService,
            playbackState,
            projectState,
            editingService,
            new FakeNewProjectViewModelFactory(),
            new DummyOutputViewModelFactory(),
            new DummyProjectSettingsViewModelFactory(),
            new FakePluginService(),
            notificationService,
            notificationCenterViewModel,
            lifecycleService,
            projectUiWorkflow);
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<NotificationItem> Notifications { get; } = [];
        IReadOnlyList<NotificationItem> INotificationService.Notifications => Notifications;

        public event EventHandler<NotificationItem>? NewNotification;
        public event EventHandler<NotificationItem>? NotificationRemoved;

        public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, Action? onClick = null)
        {
            var item = new NotificationItem(title, message, severity, onClick);
            Notifications.Add(item);
            NewNotification?.Invoke(this, item);
        }

        public void ShowInfo(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Info, onClick);
        public void ShowSuccess(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Success, onClick);
        public void ShowWarning(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Warning, onClick);
        public void ShowError(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Error, onClick);

        public void Remove(NotificationItem notification)
        {
            if (Notifications.Remove(notification))
            {
                NotificationRemoved?.Invoke(this, notification);
            }
        }

        public void Clear()
        {
            foreach (var item in Notifications.ToArray())
            {
                NotificationRemoved?.Invoke(this, item);
            }

            Notifications.Clear();
        }
    }

    private sealed class FakePluginService : IPluginService
    {
        private readonly List<IEditorPlugin> _editorPlugins = [];
        public IReadOnlyList<IEditorPlugin> EditorPlugins => _editorPlugins;
        public List<IMediaInputPlugin> MediaInputPlugins { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginClipTypes => [];
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes => [];
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes => [];
        public IReadOnlyList<PluginIdentity> DetectedPlugins => [];

        public Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync() => Task.FromResult<IEnumerable<IEditorPlugin>>(_editorPlugins);
        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels() => [];
        public IEnumerable<IPluginSettingsProvider> GetSettingsProviders() => [];

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeNewProjectViewModelFactory : INewProjectViewModelFactory
    {
        public NewProjectViewModel Create()
        {
            return new NewProjectViewModel();
        }
    }

    private sealed class DummyOutputViewModelFactory : IOutputViewModelFactory
    {
        public OutputViewModel Create()
        {
            throw new NotSupportedException();
        }
    }

    private sealed class DummyProjectSettingsViewModelFactory : IProjectSettingsViewModelFactory
    {
        public ProjectSettingsViewModel Create()
        {
            throw new NotSupportedException();
        }
    }

    private sealed class DummyPlayerViewModelFactory : IPlayerViewModelFactory
    {
        public PlayerViewModel Create(TimelineObject timeline, ProjectInfo projectInfo)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class DummyTimelineViewModelFactory : ITimelineViewModelFactory
    {
        public TimelineViewModel Create(TimelineObject timeline)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenFilePath { get; set; }
        public string? SaveFilePath { get; set; }

        public Task<IStorageFile?> OpenFileDialogAsync() => Task.FromResult<IStorageFile?>(null);

        public Task<IStorageFile?> OpenFileDialogAsync(string title, string[] patterns)
            => Task.FromResult(CreateStorageFile(OpenFilePath));

        public Task<IStorageFile?> SaveFileDialogAsync(string title, string[] extensions, string defaultExtension = "")
            => Task.FromResult(CreateStorageFile(SaveFilePath));

        public Task<IStorageFolder?> OpenFolderDialogAsync() => Task.FromResult<IStorageFolder?>(null);

        private static IStorageFile? CreateStorageFile(string? path)
        {
            if (path is null)
            {
                return null;
            }

            var file = new Mock<IStorageFile>();
            file.SetupGet(f => f.Path).Returns(new Uri(Path.GetFullPath(path)));
            return file.Object;
        }
    }

    private sealed class FakeKeyBindingService : IKeyBindingService
    {
        public void ApplyKeyBindings(Window target)
        {
        }

        public void RegisterCommand(string commandId, ICommand command)
        {
        }

        public bool UnregisterCommand(string commandId)
        {
            return true;
        }

        public void ClearCommands()
        {
        }

        public void RefreshKeyBindings()
        {
        }

        public KeyModifiers? GetModifierForAction(string actionId)
        {
            return null;
        }

        public bool IsModifierKeyPressed(KeyModifiers modifier, KeyModifiers currentModifiers)
        {
            return false;
        }

        public void SaveKeyBindings()
        {
        }
    }

    private sealed class FakePlaybackState : IPlaybackState
    {
        public int CurrentFrame => 0;
        public bool IsPlaying => false;
        public int SamplingRate => 44100;
        public int AudioChannels => 2;
        public IRenderImageCache? ImageCache => null;

        public event EventHandler<PlaybackEventArgs>? PlaybackStarted;
        public event EventHandler<PlaybackEventArgs>? PlaybackPaused;
        public event EventHandler<PlaybackEventArgs>? PlaybackSeeked;
        public event EventHandler<PlaybackEventArgs>? PlaybackFrameChanged;
        public event EventHandler<PlaybackEventArgs>? ReRenderingRequested;

        public void Play()
        {
        }

        public void Pause()
        {
        }

        public void Seek(int frame)
        {
        }

        public void RequestReRendering()
        {
        }

        public void Dispose()
        {
        }
    }
}

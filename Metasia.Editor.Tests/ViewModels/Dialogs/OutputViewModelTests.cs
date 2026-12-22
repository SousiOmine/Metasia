using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Metasia.Core.Encode;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Render;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.ViewModels.Dialogs;

namespace Metasia.Editor.Tests.ViewModels.Dialogs;

[TestFixture]
public class OutputViewModelTests
{
    [Test]
    public void Constructor_CreatesPluginSettingsView()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        using var viewModel = CreateViewModel(plugin);

        Assert.That(viewModel.OutputMethodList, Has.Count.EqualTo(2));
        Assert.That(plugin.SettingsCreateCount, Is.EqualTo(1));
        Assert.That(plugin.LastSettings, Is.Not.Null);
        Assert.That(viewModel.SelectedSettingsView, Is.Not.Null);
        Assert.That(viewModel.HasSelectedPluginSettings, Is.True);
        Assert.That(plugin.SessionCreateCount, Is.EqualTo(0));
    }

    [Test]
    public void ChangingEncoder_DisposesPreviousSettings()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        using var viewModel = CreateViewModel(plugin);

        var firstSettings = plugin.LastSettings;
        viewModel.SelectedEncoderIndex = 1;

        Assert.That(firstSettings, Is.Not.Null);
        Assert.That(firstSettings!.IsDisposed, Is.True);
        Assert.That(viewModel.SelectedSettingsView, Is.Null);
        Assert.That(viewModel.HasSelectedPluginSettings, Is.False);
    }

    [Test]
    public void Dispose_DisposesActiveSettings()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        var viewModel = CreateViewModel(plugin);
        var settings = plugin.LastSettings;

        viewModel.Dispose();

        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!.IsDisposed, Is.True);
    }

    [Test]
    public void OutputExecute_CreatesSessionAndQueuesEncoder()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        var encodeService = new FakeEncodeService();
        var projectState = new FakeProjectState(CreateProject(new TimelineObject("RootTimeline")));
        using var viewModel = CreateViewModel(plugin, projectState, encodeService: encodeService);
        viewModel.OutputPath = Path.Combine(Path.GetTempPath(), "output.mp4");

        viewModel.OutputCommand.Execute(null);

        Assert.That(plugin.SessionCreateCount, Is.EqualTo(1));
        Assert.That(plugin.LastSessionSettings, Is.SameAs(plugin.LastSettings));
        Assert.That(encodeService.QueuedEncoders, Has.Count.EqualTo(1));

        foreach (var encoder in encodeService.QueuedEncoders)
        {
            encoder.Dispose();
        }
    }

    [Test]
    public void OutputExecute_SessionCreationFailure_ShowsErrorNotification()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder")
        {
            ThrowOnCreateSession = true
        };
        var encodeService = new FakeEncodeService();
        var notificationService = new FakeNotificationService();
        var projectState = new FakeProjectState(CreateProject(new TimelineObject("RootTimeline")));
        using var viewModel = CreateViewModel(plugin, projectState, notificationService, encodeService);
        viewModel.OutputPath = Path.Combine(Path.GetTempPath(), "output.mp4");

        viewModel.OutputCommand.Execute(null);

        Assert.That(encodeService.QueuedEncoders, Is.Empty);
        Assert.That(notificationService.Notifications, Has.Count.EqualTo(1));
        Assert.That(notificationService.Notifications[0].Title, Is.EqualTo("出力失敗"));
        Assert.That(notificationService.Notifications[0].Message, Does.Contain("出力処理を開始できませんでした"));
    }

    [Test]
    public async Task OutputExecute_CompletedJob_DisposesSession()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        var notificationService = new FakeNotificationService();
        var encodeService = new EncodeService(notificationService);
        var projectState = new FakeProjectState(CreateProject(new TimelineObject("RootTimeline")));
        using var viewModel = CreateViewModel(plugin, projectState, notificationService, encodeService);
        viewModel.OutputPath = Path.Combine(Path.GetTempPath(), "output.mp4");

        viewModel.OutputCommand.Execute(null);

        Assert.That(encodeService.Encoders, Has.Count.EqualTo(1));
        var session = plugin.LastSession;
        Assert.That(session, Is.Not.Null);

        session!.LastEncoder!.Complete();

        await WaitUntilAsync(() => session.IsDisposed);

        Assert.That(session.IsDisposed, Is.True);
        Assert.That(encodeService.Encoders, Is.Empty);
        Assert.That(encodeService.SessionLog, Has.Count.EqualTo(1));
        Assert.That(encodeService.SessionLog[0].Result, Is.EqualTo(IEncoder.EncoderState.Completed));
    }

    [Test]
    public void OutputExecute_WithoutProject_ShowsErrorNotification()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        var notificationService = new FakeNotificationService();
        using var viewModel = CreateViewModel(plugin, notificationService: notificationService);

        viewModel.OutputCommand.Execute(null);

        Assert.That(notificationService.Notifications, Has.Count.EqualTo(1));
        Assert.That(notificationService.Notifications[0].Title, Is.EqualTo("出力失敗"));
        Assert.That(notificationService.Notifications[0].Message, Does.Contain("プロジェクト"));
    }

    [Test]
    public void OutputExecute_WithoutOutputPath_ShowsErrorNotification()
    {
        var plugin = new FakeMediaOutputPlugin("Plugin Encoder");
        var notificationService = new FakeNotificationService();
        var projectState = new FakeProjectState(CreateProject(new TimelineObject("RootTimeline")));
        using var viewModel = CreateViewModel(plugin, projectState, notificationService);

        viewModel.OutputCommand.Execute(null);

        Assert.That(notificationService.Notifications, Has.Count.EqualTo(1));
        Assert.That(notificationService.Notifications[0].Title, Is.EqualTo("出力失敗"));
        Assert.That(notificationService.Notifications[0].Message, Does.Contain("出力先"));
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMilliseconds = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    private static OutputViewModel CreateViewModel(
        FakeMediaOutputPlugin plugin,
        FakeProjectState? projectState = null,
        FakeNotificationService? notificationService = null,
        IEncodeService? encodeService = null)
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var pluginService = new FakePluginService(plugin);
        projectState ??= new FakeProjectState();
        notificationService ??= new FakeNotificationService();
        encodeService ??= new FakeEncodeService();
        return new OutputViewModel(
            projectState,
            router,
            new FakeFileDialogService(),
            pluginService,
            encodeService,
            notificationService,
            new NullRenderSurfaceFactory());
    }

    private static MetasiaEditorProject CreateProject(params TimelineObject[] timelines)
    {
        var project = new MetasiaEditorProject(
            new DirectoryEntity(Path.GetTempPath()),
            new MetasiaProjectFile
            {
                Framerate = 60,
                Resolution = new VideoResolution { Width = 1920, Height = 1080 }
            });

        foreach (var timeline in timelines)
        {
            project.Timelines.Add(timeline);
        }

        return project;
    }

    private sealed class FakePluginService : IPluginService
    {
        public List<IEditorPlugin> EditorPlugins { get; } = [];
        public List<IMediaInputPlugin> MediaInputPlugins { get; } = [];
        public List<IMediaOutputPlugin> MediaOutputPlugins { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginClipTypes { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes { get; } = [];
        public IReadOnlyList<PluginIdentity> DetectedPlugins { get; } = [];

        public FakePluginService(IMediaOutputPlugin plugin)
        {
            EditorPlugins.Add(plugin);
            MediaOutputPlugins.Add(plugin);
        }

        public Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            return Task.FromResult<IEnumerable<IEditorPlugin>>(EditorPlugins);
        }

        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels()
        {
            return [];
        }

        public IEnumerable<IPluginSettingsProvider> GetSettingsProviders()
        {
            foreach (var plugin in EditorPlugins)
            {
                if (plugin is IPluginSettingsProvider settingsProvider)
                {
                    yield return settingsProvider;
                }
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeMediaOutputPlugin : IMediaOutputPlugin
    {
        public PluginIdentity Identity { get; }
        public string Name => Identity.Name;
        public string[] SupportedExtensions { get; } = ["*.mp4"];
        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments { get; } =
        [
            IEditorPlugin.SupportEnvironment.Windows_x64
        ];

        public int SettingsCreateCount { get; private set; }
        public FakeMediaOutputSettings? LastSettings { get; private set; }
        public int SessionCreateCount { get; private set; }
        public IMediaOutputSettings? LastSessionSettings { get; private set; }
        public FakeMediaOutputSession? LastSession { get; private set; }
        public bool ThrowOnCreateSession { get; set; }

        public FakeMediaOutputPlugin(string name)
        {
            Identity = new PluginIdentity("test.output.plugin", name, "1.0.0");
        }

        public IMediaOutputSettings CreateSettings()
        {
            SettingsCreateCount++;
            LastSettings = new FakeMediaOutputSettings();
            return LastSettings;
        }

        public Control? CreateSettingsView(IMediaOutputSettings settings)
        {
            return new TextBlock { Text = "settings" };
        }

        public IMediaOutputSession CreateSession(IMediaOutputSettings settings)
        {
            SessionCreateCount++;
            LastSessionSettings = settings;

            if (ThrowOnCreateSession)
            {
                throw new InvalidOperationException("セッションを生成できません。");
            }

            LastSession = new FakeMediaOutputSession();
            return LastSession;
        }

        public ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeMediaOutputSettings : IMediaOutputSettings, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    private sealed class FakeMediaOutputSession : IMediaOutputSession
    {
        public bool IsDisposed { get; private set; }
        public FakeEncoder? LastEncoder { get; private set; }

        public EncoderBase CreateEncoderInstance()
        {
            LastEncoder = new FakeEncoder();
            return LastEncoder;
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeEncoder : EncoderBase
    {
        public override double ProgressRate { get; protected set; }
        public override event EventHandler<EventArgs> StatusChanged = delegate { };
        public override event EventHandler<EventArgs> EncodeStarted = delegate { };
        public override event EventHandler<EventArgs> EncodeCompleted = delegate { };
        public override event EventHandler<EventArgs> EncodeFailed = delegate { };

        public override void Start()
        {
            Status = IEncoder.EncoderState.Encoding;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        public override void CancelRequest()
        {
            Status = IEncoder.EncoderState.Canceled;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Complete()
        {
            Status = IEncoder.EncoderState.Completed;
            StatusChanged?.Invoke(this, EventArgs.Empty);
            EncodeCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeEncodeService : IEncodeService
    {
        public List<IEditorEncoder> QueuedEncoders { get; } = [];
        public List<EncodeJobMetadata> QueuedMetadata { get; } = [];
        public IReadOnlyList<IEditorEncoder> Encoders => QueuedEncoders;
        public IReadOnlyList<EncodeSessionLogEntry> SessionLog { get; } = [];
        public int ConcurrentEncodeCount => 2;
        public event EventHandler<EventArgs> QueueUpdated = delegate { };

        public EncodeQueueSnapshot GetSnapshot()
        {
            return new EncodeQueueSnapshot(QueuedEncoders.ToArray(), SessionLog.ToArray());
        }

        public void QueueEncode(IEditorEncoder encoder, EncodeJobMetadata? metadata = null)
        {
            QueuedEncoders.Add(encoder);
            if (metadata is not null)
            {
                QueuedMetadata.Add(metadata);
            }
        }

        public void Cancel(IEditorEncoder encoder)
        {
        }

        public void Delete(IEditorEncoder encoder)
        {
        }

        public void ClearQueue()
        {
        }
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public Task<IStorageFile?> OpenFileDialogAsync() => Task.FromResult<IStorageFile?>(null);
        public Task<IStorageFile?> OpenFileDialogAsync(string title, string[] patterns) => Task.FromResult<IStorageFile?>(null);
        public Task<IStorageFile?> SaveFileDialogAsync(string title, string[] extensions, string defaultExtension = "") => Task.FromResult<IStorageFile?>(null);
        public Task<IStorageFolder?> OpenFolderDialogAsync() => Task.FromResult<IStorageFolder?>(null);
    }

    private sealed class FakeProjectState : IProjectState
    {
        public MetasiaEditorProject? CurrentProject { get; private set; }
        public ProjectInfo? CurrentProjectInfo => null;
        public TimelineObject? CurrentTimeline { get; private set; }
        public bool IsDirty { get; set; }
        public long ChangeVersion => 0;

        public FakeProjectState(MetasiaEditorProject? currentProject = null)
        {
            CurrentProject = currentProject;
            CurrentTimeline = currentProject?.Timelines.FirstOrDefault();
        }

        public event Action? ProjectLoaded;
        public event Action? ProjectSettingsChanged;
        public event Action? ProjectClosed;
        public event Action? TimelineChanged;
        public event Action? CurrentTimelineChanged;
        public event Action? IsDirtyChanged;

        public Task LoadProjectAsync(MetasiaEditorProject project)
        {
            CurrentProject = project;
            CurrentTimeline = project.Timelines.FirstOrDefault();
            ProjectLoaded?.Invoke();
            return Task.CompletedTask;
        }
        public void CloseProject()
        {
        }

        public void SetCurrentTimeline(TimelineObject timeline)
        {
            CurrentTimelineChanged?.Invoke();
        }

        public void NotifyTimelineChanged()
        {
        }

        public void MarkProjectSaved()
        {
            IsDirty = false;
        }

        public void ApplyProjectSettings(ProjectSettings settings)
        {
            ProjectSettingsChanged?.Invoke();
        }

        public void Dispose()
        {
        }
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

        public void ShowInfo(string title, string message, Action? onClick = null)
        {
            Show(title, message, NotificationSeverity.Info, onClick);
        }

        public void ShowSuccess(string title, string message, Action? onClick = null)
        {
            Show(title, message, NotificationSeverity.Success, onClick);
        }

        public void ShowWarning(string title, string message, Action? onClick = null)
        {
            Show(title, message, NotificationSeverity.Warning, onClick);
        }

        public void ShowError(string title, string message, Action? onClick = null)
        {
            Show(title, message, NotificationSeverity.Error, onClick);
        }

        public void Remove(NotificationItem notification)
        {
            if (Notifications.Remove(notification))
            {
                NotificationRemoved?.Invoke(this, notification);
            }
        }

        public void Clear()
        {
            foreach (var notification in Notifications.ToArray())
            {
                NotificationRemoved?.Invoke(this, notification);
            }

            Notifications.Clear();
        }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public EditorSettings CurrentSettings { get; private set; } = new();
        public event Action? SettingsChanged;

        public Task LoadAsync() => Task.CompletedTask;
        public Task SaveAsync() => Task.CompletedTask;

        public void UpdateSettings(EditorSettings settings)
        {
            CurrentSettings = settings;
            SettingsChanged?.Invoke();
        }

        public Task UpdateSettingsAsync(EditorSettings settings)
        {
            UpdateSettings(settings);
            return Task.CompletedTask;
        }

        public void UpdateSettingsSilent(EditorSettings settings)
        {
            CurrentSettings = settings;
        }

        public void NotifySettingsChanged()
        {
            SettingsChanged?.Invoke();
        }
    }
}

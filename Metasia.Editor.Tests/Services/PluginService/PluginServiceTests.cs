using System.Reflection;
using Avalonia.Controls;
using Metasia.Core.Attributes;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Render.Cache;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Models.States;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Properties;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.Services.Rendering;
using Metasia.Editor.Services.Timelines;
using EditorPluginService = Metasia.Editor.Services.PluginService.PluginService;

namespace Metasia.Editor.Tests.Services.PluginService;

[TestFixture]
public class PluginServiceTests
{
    [Test]
    public async Task LoadPluginsAsync_RegistersMediaOutputPluginAndUnregistersOnDispose()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var outputRegistry = new MediaOutputRegistry();
        var plugin = new FakeMediaOutputPlugin("plugin.output", "Output Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            outputRegistry: outputRegistry);

        await service.LoadPluginsAsync();

        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { plugin }));

        await service.DisposeAsync();

        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.Empty);
    }

    [Test]
    public async Task LoadPluginsAsync_Reload_ReplacesMediaOutputRegistryEntries()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var outputRegistry = new MediaOutputRegistry();
        var first = new FakeMediaOutputPlugin("plugin.first", "First");
        var second = new FakeMediaOutputPlugin("plugin.second", "Second");
        var loadCount = 0;
        var service = CreateService(
            router,
            new TypeRegistry(),
            () =>
            {
                loadCount++;
                IEditorPlugin[] plugins = loadCount == 1 ? [first] : [second];
                return Task.FromResult<IEnumerable<IEditorPlugin>>(plugins);
            },
            outputRegistry: outputRegistry);

        await service.LoadPluginsAsync();
        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { first }));

        await service.LoadPluginsAsync();
        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { second }));
    }

    [Test]
    public async Task LoadPluginsAsync_FailedMediaOutputPlugin_IsNotRegistered()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var outputRegistry = new MediaOutputRegistry();
        var failing = new ThrowingInitMediaOutputPlugin("plugin.failing", "Failing Plugin");
        var good = new FakeMediaOutputPlugin("plugin.good", "Good Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>(new IEditorPlugin[] { failing, good }),
            outputRegistry: outputRegistry);

        await service.LoadPluginsAsync();

        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { good }));
    }

    [Test]
    public async Task DisposeAsync_WhenMediaOutputPluginDisposeThrows_UnregistersPlugin()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var outputRegistry = new MediaOutputRegistry();
        var plugin = new ThrowingDisposeMediaOutputPlugin("plugin.throwing", "Throwing Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            outputRegistry: outputRegistry);
        await service.LoadPluginsAsync();
        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { plugin }));

        await service.DisposeAsync();

        Assert.That(outputRegistry.GetRegisteredPlugins(), Is.Empty);
    }

    [Test]
    public void RegisterMediaInputPlugins_DoesNotDuplicateStdInput()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        service.MediaInputPlugins.Add(new FakeMediaInputPlugin("plugin.a", "Plugin A"));

        InvokePrivateRegisterMediaInputPlugins(service);

        var infos = router.GetRegisteredAccessorInfos();
        Assert.That(infos.Count(x => x.Id == MediaAccessorRouter.StdInputAccessorId), Is.EqualTo(1));
        Assert.That(infos.Count(x => x.Id == "plugin.a"), Is.EqualTo(1));
    }

    [Test]
    public void GetToolPanels_IgnoresPluginsWithoutToolPanelProvider()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        AddEditorPlugin(service, new FakeEditorPlugin("plugin.a", "Plugin A"));

        var panels = service.GetToolPanels().ToList();

        Assert.That(panels, Is.Empty);
    }

    [Test]
    public void GetToolPanels_ReturnsNormalizedIdsInPluginOrder()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        AddEditorPlugin(service, new FakeToolPanelPlugin("plugin.a", "Plugin A", "alpha", "beta"));
        AddEditorPlugin(service, new FakeToolPanelPlugin("plugin.b", "Plugin B", "main"));

        var panels = service.GetToolPanels().ToList();

        Assert.That(panels.Select(x => x.Id), Is.EqualTo(new[]
        {
            "plugin.a:alpha",
            "plugin.a:beta",
            "plugin.b:main"
        }));
    }

    [Test]
    public void GetToolPanels_IgnoresExceptionsThrownDuringLazyEnumeration()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        AddEditorPlugin(service, new ThrowingToolPanelPlugin("plugin.a", "Plugin A"));
        AddEditorPlugin(service, new FakeToolPanelPlugin("plugin.b", "Plugin B", "main"));

        var panels = service.GetToolPanels().ToList();

        Assert.That(panels.Select(x => x.Id), Is.EqualTo(new[]
        {
            "plugin.a:first",
            "plugin.b:main"
        }));
    }

    [Test]
    public void RegisterPluginTypes_AllowsClipTypesWithSameClassNameInDifferentNamespace()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var registry = new TypeRegistry();
        registry.Register("metasia/core", nameof(Metasia.Core.Objects.Clips.Text), typeof(Metasia.Core.Objects.Clips.Text));
        var service = CreateService(router, registry);

        AddEditorPlugin(service, new ConflictingClipPlugin());

        InvokePrivateRegisterPluginTypes(service);

        Assert.That(service.PluginClipTypes, Has.Count.EqualTo(1));
        Assert.That(service.PluginClipTypes[0].TypeId, Is.EqualTo("plugin.conflict:PluginText"));
        Assert.That(registry.GetTypeId(typeof(Metasia.Core.Objects.Clips.Text)), Is.EqualTo("metasia/core:Text"));
        Assert.That(registry.GetTypeId(typeof(Text)), Is.EqualTo("plugin.conflict:PluginText"));
        Assert.That(registry.GetTypeIdByFullName(typeof(Metasia.Core.Objects.Clips.Text).FullName!), Is.EqualTo("metasia/core:Text"));
        Assert.That(registry.GetXmlTypeName(typeof(Metasia.Core.Objects.Clips.Text)), Is.EqualTo("Text"));
        Assert.That(registry.GetXmlTypeName(typeof(Text)), Is.Not.EqualTo("Text"));
    }

    [Test]
    public void RegisterPluginTypes_SkipsClipTypeAlreadyRegistered()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var registry = new TypeRegistry();
        registry.Register("plugin.conflict", "PluginText", typeof(Text));
        var service = CreateService(router, registry);

        AddEditorPlugin(service, new ConflictingClipPlugin());

        InvokePrivateRegisterPluginTypes(service);

        Assert.That(service.PluginClipTypes, Is.Empty);
    }

    [Test]
    public void RegisterPluginTypes_AllowsSameClassNameAcrossPlugins()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var registry = new TypeRegistry();
        var service = CreateService(router, registry);

        AddEditorPlugin(service, new ConflictingClipPlugin());
        AddEditorPlugin(service, new SecondConflictingClipPlugin());

        InvokePrivateRegisterPluginTypes(service);

        Assert.That(service.PluginClipTypes, Has.Count.EqualTo(2));
        Assert.That(registry.GetTypeId(typeof(Text)), Is.EqualTo("plugin.conflict:PluginText"));
        Assert.That(registry.GetTypeId(typeof(Other.Text)), Is.EqualTo("plugin.second-conflict:PluginText"));
    }

    [Test]
    public void RegisterPluginTypes_SkipsClipTypesWithoutPublicParameterlessConstructor()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        AddEditorPlugin(service, new NoDefaultConstructorClipPlugin());

        InvokePrivateRegisterPluginTypes(service);

        Assert.That(service.PluginClipTypes, Is.Empty);
    }

    [Test]
    public void RegisterPluginTypes_SkipsClipTypesWithInvalidIdentifier()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        AddEditorPlugin(service, new InvalidIdentifierClipPlugin());

        InvokePrivateRegisterPluginTypes(service);

        Assert.That(service.PluginClipTypes, Is.Empty);
    }

    [Test]
    public async Task LoadPluginsAsync_SkipsDuplicatePluginIdentifier()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var first = new FakeEditorPlugin("plugin.same", "First");
        var second = new FakeEditorPlugin("plugin.same", "Second");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([first, second]));

        await service.LoadPluginsAsync();

        Assert.That(service.EditorPlugins, Has.Count.EqualTo(1));
        Assert.That(service.EditorPlugins[0], Is.SameAs(first));
        Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("重複"));
    }

    [Test]
    public async Task LoadPluginsAsync_ReloadsWithoutDuplicateTypeRegistrations()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new ConflictingClipPlugin();
        var registry = new TypeRegistry();
        var service = CreateService(
            router,
            registry,
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();
        Assert.That(service.PluginClipTypes, Has.Count.EqualTo(1));
        Assert.That(service.PluginClipTypes[0].TypeId, Is.EqualTo("plugin.conflict:PluginText"));
        Assert.That(registry.GetTypeId(typeof(Text)), Is.EqualTo("plugin.conflict:PluginText"));
        Assert.That(registry.GetType("plugin.conflict:PluginText"), Is.Not.Null);

        await service.DisposeAsync();
        Assert.That(registry.GetType("plugin.conflict:PluginText"), Is.Null);
    }

    [Test]
    public async Task LoadPluginsAsync_PassesHostContextToPluginInitialize()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new CapturingEditorPlugin("plugin.a", "Plugin A");
        var service = CreateService(router, new TypeRegistry(), () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();

        Assert.That(plugin.HostContext, Is.Not.Null);
        Assert.That(plugin.HostContext.SelectionState, Is.Not.Null);
        Assert.That(plugin.HostContext.TimelineViewStateStore, Is.Not.Null);
        Assert.That(plugin.HostContext.PlaybackState, Is.Not.Null);
        Assert.That(plugin.HostContext.NotificationService, Is.Not.Null);
        Assert.That(plugin.HostContext.Logger, Is.Not.Null);
        Assert.That(plugin.HostContext.ProjectService, Is.Not.Null);
        Assert.That(plugin.HostContext.ProjectLifecycleService, Is.Not.Null);
        Assert.That(plugin.HostContext.EditingService, Is.Not.Null);
        Assert.That(plugin.HostContext.TimelineService, Is.Not.Null);
        Assert.That(plugin.HostContext.PropertyService, Is.Not.Null);

        Assert.That(plugin.HostContext.EditingService.CanUndo, Is.False);
        Assert.That(plugin.HostContext.TypeCatalog, Is.Not.Null);
        Assert.That(plugin.HostContext.RenderService, Is.Not.Null);
        Assert.That(plugin.HostContext.PluginDataDirectory, Is.Not.Empty);
    }

    [Test]
    public async Task LoadPluginsAsync_PassesPluginDataDirectoryResolvedForPluginIdentifier()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new CapturingEditorPlugin("plugin.path", "Path Plugin");
        string? requestedIdentifier = null;
        var expectedPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "metasia-plugin-data-tests", "resolved", "plugin.path"));
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            pluginDataDirectoryResolver: identifier =>
            {
                requestedIdentifier = identifier;
                return expectedPath;
            });

        await service.LoadPluginsAsync();

        Assert.That(requestedIdentifier, Is.EqualTo("plugin.path"));
        Assert.That(plugin.HostContext, Is.Not.Null);
        Assert.That(plugin.HostContext!.PluginDataDirectory, Is.EqualTo(expectedPath));
    }

    [Test]
    public async Task LoadPluginsAsync_WhenPluginDataDirectoryIsEmpty_SkipsPlugin()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.empty-path", "Empty Path Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            pluginDataDirectoryResolver: _ => "  ");

        await service.LoadPluginsAsync();

        Assert.That(plugin.IsInitialized, Is.False);
        Assert.That(service.EditorPlugins, Is.Empty);
        Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("データディレクトリ"));
    }

    [Test]
    public async Task LoadPluginsAsync_WhenPluginDataDirectoryCannotBePrepared_SkipsPlugin()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.broken-path", "Broken Path Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            pluginDataDirectoryResolver: _ => throw new InvalidOperationException("path failure"));

        await service.LoadPluginsAsync();

        Assert.That(plugin.IsInitialized, Is.False);
        Assert.That(plugin.IsDisposed, Is.True);
        Assert.That(service.EditorPlugins, Is.Empty);
        Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("データディレクトリ"));
    }

    [Test]
    public async Task LoadPluginsAsync_PassesProjectServiceThatReadsProjectState()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new CapturingEditorPlugin("plugin.a", "Plugin A");
        var projectState = new ProjectState();
        var project = new MetasiaEditorProject(
            new DirectoryEntity(Path.GetTempPath()),
            new MetasiaProjectFile());
        var timeline = new TimelineObject("Main");
        project.Timelines.Add(timeline);
        await projectState.LoadProjectAsync(project);
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            projectState: projectState);

        await service.LoadPluginsAsync();

        Assert.That(plugin.HostContext, Is.Not.Null);
        Assert.That(plugin.HostContext!.ProjectService.CurrentTimeline, Is.SameAs(timeline));
        Assert.That(plugin.HostContext.ProjectService.Timelines, Is.EqualTo(new[] { timeline }));
        Assert.That(plugin.HostContext.ProjectService.ProjectInfo, Is.Not.Null);
    }

    [Test]
    public async Task DisposeAsync_DisposesLoadedPluginsAndClearsLists()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.a", "Plugin A");
        var service = CreateService(router, new TypeRegistry(), () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();
        await service.DisposeAsync();

        Assert.That(plugin.IsDisposed, Is.True);
        Assert.That(service.EditorPlugins, Is.Empty);
        Assert.That(service.DetectedPlugins, Is.Empty);
    }

    [Test]
    public async Task LoadPluginsAsync_TimesOutSlowPlugin()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var slowPlugin = new SlowInitializePlugin("plugin.slow", "Slow Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([slowPlugin]),
            TimeSpan.FromMilliseconds(50));

        await service.LoadPluginsAsync();
        slowPlugin.Cancel();

        Assert.That(service.EditorPlugins, Is.Empty);
        Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("タイムアウト"));
    }

    [Test]
    public async Task LoadPluginsAsync_ContinuesWhenPluginInitializeThrows()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var badPlugin = new ThrowingInitializePlugin("plugin.bad", "Bad Plugin");
        var goodPlugin = new CapturingEditorPlugin("plugin.good", "Good Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([badPlugin, goodPlugin]));

        await service.LoadPluginsAsync();

        Assert.That(goodPlugin.HostContext, Is.Not.Null);
        Assert.That(service.PluginLoadErrors, Has.Count.EqualTo(1));
        Assert.That(service.PluginLoadErrors[0].Source, Is.EqualTo("plugin.bad"));
    }

    private static EditorPluginService CreateService(
        MediaAccessorRouter router,
        TypeRegistry registry,
        Func<Task<IEnumerable<IEditorPlugin>>>? pluginLoader = null,
        TimeSpan? pluginInitializationTimeout = null,
        IProjectState? projectState = null,
        ISettingsService? settingsService = null,
        Action<IEditorPlugin>? pluginUnloader = null,
        MediaOutputRegistry? outputRegistry = null,
        Func<string, string>? pluginDataDirectoryResolver = null)
    {
        projectState ??= new ProjectState();
        var editCommandManager = new EditCommandManager(projectState);
        var selectionState = new SelectionState();
        var playbackState = new FakePlaybackState();
        var editingService = new EditingService(editCommandManager, projectState, registry);
        return new EditorPluginService(
            router,
            outputRegistry ?? new MediaOutputRegistry(),
            registry,
            selectionState,
            new TimelineViewStateStore(),
            playbackState,
            new ProjectService(projectState),
            new ProjectLifecycleService(projectState, editingService, playbackState, selectionState),
            editingService,
            new TimelineService(projectState),
            new PropertyService(),
            new TypeCatalogService(registry),
            new NotificationService(),
            new RenderService(
                projectState,
                router,
                router,
                new Metasia.Core.Render.NullRenderSurfaceFactory()),
            pluginLoader,
            pluginInitializationTimeout: pluginInitializationTimeout,
            settingsService: settingsService,
            pluginUnloader: pluginUnloader,
            pluginDataDirectoryResolver: pluginDataDirectoryResolver
                ?? (identifier => Path.Combine(Path.GetTempPath(), "metasia-plugin-data-tests", identifier)));
    }

    private static void AddEditorPlugin(EditorPluginService service, IEditorPlugin plugin)
    {
        var field = typeof(EditorPluginService).GetField("_editorPlugins", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.That(field, Is.Not.Null);
        ((List<IEditorPlugin>)field!.GetValue(service)!).Add(plugin);
    }

    private static void InvokePrivateRegisterMediaInputPlugins(EditorPluginService service)
    {
        var method = typeof(EditorPluginService).GetMethod("RegisterMediaInputPlugins", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.That(method, Is.Not.Null);
        method!.Invoke(service, null);
    }

    private static void InvokePrivateRegisterPluginTypes(EditorPluginService service)
    {
        var method = typeof(EditorPluginService).GetMethod("RegisterPluginTypes", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.That(method, Is.Not.Null);
        method!.Invoke(service, null);
    }

    private sealed class FakeSettingsService : Metasia.Editor.Services.ISettingsService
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

    private class FakeEditorPlugin : IEditorPlugin
    {
        public PluginIdentity Identity { get; }

        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments { get; } =
        [
            IEditorPlugin.SupportEnvironment.Windows_x64
        ];

        public FakeEditorPlugin(string id, string name)
        {
            Identity = new PluginIdentity(id, name, "1.0.0");
        }

        public bool IsDisposed { get; protected set; }

        public bool IsInitialized { get; private set; }

        public bool? InitializeIsThreadPoolThread { get; private set; }

        public virtual ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            IsInitialized = true;
            InitializeIsThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread;
            return ValueTask.CompletedTask;
        }

        public virtual ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class SynchronizationContextCapturingPlugin : FakeEditorPlugin
    {
        public SynchronizationContextCapturingPlugin(string id, string name)
            : base(id, name)
        {
        }

        public SynchronizationContext? InitializeSynchronizationContext { get; private set; }
        public bool Initialized { get; private set; }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            InitializeSynchronizationContext = SynchronizationContext.Current;
            Initialized = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class SynchronouslyBlockingPlugin : FakeEditorPlugin
    {
        private readonly ManualResetEventSlim _release = new(false);
        private readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public SynchronouslyBlockingPlugin(string id, string name)
            : base(id, name)
        {
        }

        public Task Disposed => _disposed.Task;

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            // キャンセルトークンを観測せず、同期的にブロックし続けるプラグイン
            _release.Wait();
            return ValueTask.CompletedTask;
        }

        public void Release()
        {
            _release.Set();
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            _disposed.TrySetResult();
        }
    }

    private sealed class PumpSynchronizationContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            _queue.Add((d, state));
        }

        public void PumpUntil(Func<bool> condition, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (!condition())
            {
                var remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    throw new TimeoutException("同期コンテキストにポストされた処理が実行されませんでした。");
                }

                if (_queue.TryTake(out var item, remaining))
                {
                    item.Callback(item.State);
                }
            }
        }
    }

    private sealed class SlowInitializePlugin : FakeEditorPlugin
    {
        private readonly TaskCompletionSource _completion = new();

        public SlowInitializePlugin(string id, string name)
            : base(id, name)
        {
        }

        public void Cancel()
        {
            _completion.TrySetCanceled();
        }

        public override async ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            await _completion.Task;
        }
    }

    private sealed class ThrowingInitializePlugin : FakeEditorPlugin
    {
        public ThrowingInitializePlugin(string id, string name)
            : base(id, name)
        {
        }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("plugin initialization failed");
        }
    }

    [Test]
    public async Task LoadPluginsAsync_RegistersPluginTypesBeforeInitializeAsync()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new CatalogCapturingPlugin();
        var service = CreateService(router, new TypeRegistry(), () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();

        Assert.That(plugin.SeenTypeIds, Does.Contain("plugin.catalog:CatalogClip"));
        Assert.That(plugin.FoundOwnType, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_SkipsDisabledPlugin()
    {
        var settingsService = new FakeSettingsService();
        var settings = new EditorSettings();
        settings.Plugins.DisabledPlugins.Add("plugin.disabled");
        settingsService.UpdateSettingsSilent(settings);
        var router = new MediaAccessorRouter(settingsService);
        var registry = new TypeRegistry();
        var disabledPlugin = new DisabledPlugin();
        var enabledPlugin = new FakeEditorPlugin("plugin.enabled", "Enabled Plugin");
        var service = CreateService(
            router,
            registry,
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([disabledPlugin, enabledPlugin]),
            settingsService: settingsService);

        await service.LoadPluginsAsync();

        Assert.That(disabledPlugin.IsInitialized, Is.False);
        Assert.That(disabledPlugin.IsDisposed, Is.True);
        Assert.That(enabledPlugin.IsInitialized, Is.True);
        Assert.That(service.EditorPlugins, Is.EqualTo(new IEditorPlugin[] { enabledPlugin }));
        Assert.That(service.DetectedPlugins.Select(x => x.Identifier), Is.EqualTo(new[] { "plugin.disabled", "plugin.enabled" }));
        Assert.That(registry.GetType("plugin.disabled:DisabledClip"), Is.Null);
        Assert.That(service.PluginClipTypes, Is.Empty);
    }

    [Test]
    public async Task LoadPluginsAsync_DisabledDuplicateIdentifier_IsNotReportedAsError()
    {
        var settingsService = new FakeSettingsService();
        var settings = new EditorSettings();
        settings.Plugins.DisabledPlugins.Add("plugin.same");
        settingsService.UpdateSettingsSilent(settings);
        var router = new MediaAccessorRouter(settingsService);
        var first = new FakeEditorPlugin("plugin.same", "First");
        var second = new FakeEditorPlugin("plugin.same", "Second");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([first, second]),
            settingsService: settingsService);

        await service.LoadPluginsAsync();

        Assert.That(service.EditorPlugins, Is.Empty);
        Assert.That(service.PluginLoadErrors, Is.Empty);
        Assert.That(service.DetectedPlugins, Has.Count.EqualTo(1));
        Assert.That(first.IsDisposed, Is.True);
        Assert.That(second.IsDisposed, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_WhenPluginSettingsAreNull_LoadsPlugins()
    {
        var settingsService = new FakeSettingsService();
        var settings = new EditorSettings();
        settings.Plugins = null!;
        settingsService.UpdateSettingsSilent(settings);
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.a", "Plugin A");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            settingsService: settingsService);

        await service.LoadPluginsAsync();

        Assert.That(service.EditorPlugins, Is.EqualTo(new IEditorPlugin[] { plugin }));
        Assert.That(plugin.IsInitialized, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_RunsInitializeOffCallerSynchronizationContext()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new SynchronizationContextCapturingPlugin("plugin.a", "Plugin A");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));
        var previousContext = SynchronizationContext.Current;
        var callerContext = new SynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(callerContext);
        try
        {
            await service.LoadPluginsAsync().ConfigureAwait(false);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        Assert.That(plugin.InitializeSynchronizationContext, Is.Null);
        Assert.That(plugin.Initialized, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_RunsInitializeOnDedicatedThread()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.a", "Plugin A");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();

        Assert.That(plugin.IsInitialized, Is.True);
        Assert.That(plugin.InitializeIsThreadPoolThread, Is.False);
    }

    [Test]
    public async Task LoadPluginsAsync_TimesOutSynchronouslyBlockingPluginWithoutBlockingCaller()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new SynchronouslyBlockingPlugin("plugin.blocking", "Blocking Plugin");
        var unloaded = new List<IEditorPlugin>();
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            TimeSpan.FromMilliseconds(50),
            pluginUnloader: unloaded.Add);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            await service.LoadPluginsAsync().WaitAsync(TimeSpan.FromSeconds(5));
            stopwatch.Stop();

            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)));
            Assert.That(service.EditorPlugins, Is.Empty);
            Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("タイムアウト"));
            // 初期化が返らなくても、読み込みコンテキストの解放は待たずに開始する
            Assert.That(unloaded, Is.EqualTo(new IEditorPlugin[] { plugin }));
            Assert.That(plugin.IsDisposed, Is.False);
        }
        finally
        {
            plugin.Release();
        }

        await plugin.Disposed.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(plugin.IsDisposed, Is.True);
        Assert.That(unloaded, Is.EqualTo(new IEditorPlugin[] { plugin }));
    }

    [Test]
    public async Task LoadPluginsAsync_AfterTimeout_ContinuesOtherPluginsAndDispose()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var blockingPlugin = new SynchronouslyBlockingPlugin("plugin.blocking", "Blocking Plugin");
        var goodPlugin = new FakeEditorPlugin("plugin.good", "Good Plugin");
        var unloaded = new List<IEditorPlugin>();
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([blockingPlugin, goodPlugin]),
            TimeSpan.FromMilliseconds(50),
            pluginUnloader: unloaded.Add);

        try
        {
            await service.LoadPluginsAsync().WaitAsync(TimeSpan.FromSeconds(5));

            Assert.That(service.EditorPlugins, Is.EqualTo(new IEditorPlugin[] { goodPlugin }));
            Assert.That(goodPlugin.IsInitialized, Is.True);
            Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("タイムアウト"));
            Assert.That(unloaded, Is.EqualTo(new IEditorPlugin[] { blockingPlugin }));
            Assert.That(blockingPlugin.IsDisposed, Is.False);

            await service.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

            Assert.That(service.EditorPlugins, Is.Empty);
            Assert.That(goodPlugin.IsDisposed, Is.True);
            Assert.That(blockingPlugin.IsDisposed, Is.False);
        }
        finally
        {
            blockingPlugin.Release();
        }

        await blockingPlugin.Disposed.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(blockingPlugin.IsDisposed, Is.True);
        Assert.That(unloaded.Count(x => ReferenceEquals(x, blockingPlugin)), Is.EqualTo(1));
    }

    [Test]
    public async Task LoadPluginsAsync_ReloadsWhileTimedOutPluginIsStillBlocked()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var blockingPlugin = new SynchronouslyBlockingPlugin("plugin.blocking", "Blocking Plugin");
        var goodPlugin = new FakeEditorPlugin("plugin.good", "Good Plugin");
        var loadCount = 0;
        var unloaded = new List<IEditorPlugin>();
        var service = CreateService(
            router,
            new TypeRegistry(),
            () =>
            {
                loadCount++;
                return Task.FromResult<IEnumerable<IEditorPlugin>>(
                    loadCount == 1 ? [blockingPlugin] : [goodPlugin]);
            },
            TimeSpan.FromMilliseconds(50),
            pluginUnloader: unloaded.Add);

        try
        {
            await service.LoadPluginsAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(service.EditorPlugins, Is.Empty);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            await service.LoadPluginsAsync().WaitAsync(TimeSpan.FromSeconds(5));
            stopwatch.Stop();

            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)));
            Assert.That(service.EditorPlugins, Is.EqualTo(new IEditorPlugin[] { goodPlugin }));
            Assert.That(goodPlugin.IsInitialized, Is.True);
            Assert.That(service.PluginLoadErrors, Is.Empty);
            Assert.That(blockingPlugin.IsDisposed, Is.False);
        }
        finally
        {
            blockingPlugin.Release();
        }

        await blockingPlugin.Disposed.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(service.EditorPlugins, Is.EqualTo(new IEditorPlugin[] { goodPlugin }));
        Assert.That(goodPlugin.IsDisposed, Is.False);
        Assert.That(unloaded, Is.EqualTo(new IEditorPlugin[] { blockingPlugin }));

        await service.DisposeAsync();
        Assert.That(goodPlugin.IsDisposed, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_TimeoutKeepsCallerSynchronizationContextResponsive()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new SynchronouslyBlockingPlugin("plugin.blocking", "Blocking Plugin");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            TimeSpan.FromMilliseconds(500),
            pluginUnloader: _ => { });
        var synchronizationContext = new PumpSynchronizationContext();
        var previousContext = SynchronizationContext.Current;

        try
        {
            SynchronizationContext.SetSynchronizationContext(synchronizationContext);
            var loadTask = service.LoadPluginsAsync();
            var postedCallbackRan = false;
            synchronizationContext.Post(_ => postedCallbackRan = true, null);
            synchronizationContext.PumpUntil(() => loadTask.IsCompleted, TimeSpan.FromSeconds(5));
            await loadTask;

            // 呼び出し元のコンテキストへポストした処理が、タイムアウト完了を待たずに実行される
            Assert.That(postedCallbackRan, Is.True);
            Assert.That(service.EditorPlugins, Is.Empty);
            Assert.That(service.PluginLoadErrors, Has.Some.Message.Contains("タイムアウト"));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            plugin.Release();
        }

        await plugin.Disposed.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Test]
    public async Task DisposeAsync_InvokesPluginUnloadCallback()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.a", "Plugin A");
        var unloaded = new List<IEditorPlugin>();
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            pluginUnloader: unloaded.Add);

        await service.LoadPluginsAsync();
        await service.DisposeAsync();

        Assert.That(unloaded, Is.EqualTo(new IEditorPlugin[] { plugin }));
    }

    [Test]
    public async Task DisposeAsync_CanBeCalledTwice_AndRejectsLaterLoads()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var service = CreateService(router, new TypeRegistry());

        await service.DisposeAsync();
        await service.DisposeAsync();

        var threwObjectDisposed = false;
        try
        {
            await service.LoadPluginsAsync();
        }
        catch (ObjectDisposedException)
        {
            threwObjectDisposed = true;
        }

        Assert.That(threwObjectDisposed, Is.True);
    }

    [Test]
    public async Task LoadPluginsAsync_EnablesPluginThatIsNotInDisabledList()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var plugin = new FakeEditorPlugin("plugin.a", "Plugin A");
        var service = CreateService(
            router,
            new TypeRegistry(),
            () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]),
            settingsService: settingsService);

        await service.LoadPluginsAsync();

        Assert.That(service.EditorPlugins, Has.Count.EqualTo(1));
        Assert.That(plugin.IsInitialized, Is.True);
        Assert.That(service.DetectedPlugins, Has.Count.EqualTo(1));
    }

    private sealed class DisabledPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public DisabledPlugin()
            : base("plugin.disabled", "Disabled Plugin")
        {
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(DisabledClip);
        }
    }

    [ClipTypeIdentifier("DisabledClip")]
    private sealed class DisabledClip : ClipObject
    {
        public DisabledClip()
        {
        }
    }

    [Test]
    public async Task LoadPluginsAsync_WhenInitializeFails_UnregistersPluginTypes()
    {
        var settingsService = new FakeSettingsService();
        var router = new MediaAccessorRouter(settingsService);
        var registry = new TypeRegistry();
        var plugin = new ThrowingTypePlugin();
        var service = CreateService(router, registry, () => Task.FromResult<IEnumerable<IEditorPlugin>>([plugin]));

        await service.LoadPluginsAsync();

        Assert.That(registry.GetType("plugin.failing-type:FailClip"), Is.Null);
        Assert.That(service.PluginClipTypes, Is.Empty);
    }

    private sealed class CatalogCapturingPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public CatalogCapturingPlugin()
            : base("plugin.catalog", "Catalog Plugin")
        {
        }

        public List<string>? SeenTypeIds { get; private set; }
        public bool FoundOwnType { get; private set; }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            SeenTypeIds = hostContext.TypeCatalog.GetTypes().Select(x => x.TypeId).ToList();
            FoundOwnType = hostContext.TypeCatalog.Find("plugin.catalog:CatalogClip") is not null;
            return ValueTask.CompletedTask;
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(CatalogClip);
        }
    }

    [ClipTypeIdentifier("CatalogClip")]
    private sealed class CatalogClip : ClipObject
    {
        public CatalogClip()
        {
        }
    }

    private sealed class ThrowingTypePlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public ThrowingTypePlugin()
            : base("plugin.failing-type", "Failing Type Plugin")
        {
        }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("initialization failed");
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(FailClip);
        }
    }

    [ClipTypeIdentifier("FailClip")]
    private sealed class FailClip : ClipObject
    {
        public FailClip()
        {
        }
    }

    private sealed class CapturingEditorPlugin : FakeEditorPlugin
    {
        public CapturingEditorPlugin(string id, string name)
            : base(id, name)
        {
        }

        public IEditorHostContext? HostContext { get; private set; }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            HostContext = hostContext;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeToolPanelPlugin : FakeEditorPlugin, IToolPanelProvider
    {
        private readonly string[] _panelIds;

        public FakeToolPanelPlugin(string id, string name, params string[] panelIds)
            : base(id, name)
        {
            _panelIds = panelIds;
        }

        public IEnumerable<ToolPanelDefinition> GetToolPanels()
        {
            foreach (var panelId in _panelIds)
            {
                yield return new ToolPanelDefinition(panelId, panelId, static () => new TextBlock());
            }
        }
    }

    private sealed class ThrowingToolPanelPlugin : FakeEditorPlugin, IToolPanelProvider
    {
        public ThrowingToolPanelPlugin(string id, string name)
            : base(id, name)
        {
        }

        public IEnumerable<ToolPanelDefinition> GetToolPanels()
        {
            yield return new ToolPanelDefinition("first", "First", static () => new TextBlock());

            throw new InvalidOperationException("boom");
        }
    }

    private class FakeMediaOutputPlugin : FakeEditorPlugin, IMediaOutputPlugin
    {
        public FakeMediaOutputPlugin(string id, string name)
            : base(id, name)
        {
        }

        public string Name => Identity.Name;

        public string[] SupportedExtensions => ["*.mp4"];

        public IMediaOutputSettings CreateSettings()
        {
            return new FakeMediaOutputSettings();
        }

        public Control? CreateSettingsView(IMediaOutputSettings settings)
        {
            return null;
        }

        public IMediaOutputSession CreateSession(IMediaOutputSettings settings)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class FakeMediaOutputSettings : IMediaOutputSettings
    {
    }

    private sealed class ThrowingInitMediaOutputPlugin : FakeMediaOutputPlugin
    {
        public ThrowingInitMediaOutputPlugin(string id, string name)
            : base(id, name)
        {
        }

        public override ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("initialization failed");
        }
    }

    private sealed class ThrowingDisposeMediaOutputPlugin : FakeMediaOutputPlugin
    {
        public ThrowingDisposeMediaOutputPlugin(string id, string name)
            : base(id, name)
        {
        }

        public override ValueTask DisposeAsync()
        {
            throw new InvalidOperationException("dispose failed");
        }
    }

    private sealed class FakeMediaInputPlugin : IMediaInputPlugin
    {
        public PluginIdentity Identity { get; }

        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments { get; } =
        [
            IEditorPlugin.SupportEnvironment.Windows_x64
        ];

        public int ImageCallCount { get; private set; }

        public FakeMediaInputPlugin(string id, string name)
        {
            Identity = new PluginIdentity(id, name, "1.0.0");
        }

        public ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }

        public Task<ImageFileAccessorResult> GetImageAsync(string path)
        {
            ImageCallCount++;
            return Task.FromResult(new ImageFileAccessorResult { IsSuccessful = true });
        }

        public Task<VideoFileAccessorResult> GetImageAsync(string path, TimeSpan time)
        {
            return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = true });
        }

        public Task<VideoFileAccessorResult> GetImageAsync(string path, int frame)
        {
            return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = true });
        }

        public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
        {
            return Task.FromResult(new AudioFileAccessorResult { IsSuccessful = false, Chunk = null });
        }

        public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
        {
            return Task.FromResult(new AudioSampleResult { IsSuccessful = false, Chunk = null });
        }

        public Task<VideoMediaInfoResult?> GetVideoMediaInfoAsync(string path)
        {
            return Task.FromResult<VideoMediaInfoResult?>(null);
        }

        public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path)
        {
            return Task.FromResult<AudioMediaInfoResult?>(null);
        }
    }

    private sealed class InvalidIdentifierClipPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public InvalidIdentifierClipPlugin()
            : base("plugin.invalid", "Invalid Plugin")
        {
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(InvalidIdentifierClip);
        }
    }

    [ClipTypeIdentifier("bad:name")]
    private sealed class InvalidIdentifierClip : ClipObject
    {
        public InvalidIdentifierClip()
            : base("invalid-identifier")
        {
        }
    }

    private sealed class ConflictingClipPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public ConflictingClipPlugin()
            : base("plugin.conflict", "Conflict Plugin")
        {
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(Text);
        }
    }

    private sealed class NoDefaultConstructorClipPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public NoDefaultConstructorClipPlugin()
            : base("plugin.no-default", "No Default Plugin")
        {
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(ClipWithoutPublicParameterlessConstructor);
        }
    }

    [ClipTypeIdentifier("PluginText")]
    private sealed class Text : ClipObject
    {
        public Text()
        {
        }

        public Text(string id)
            : base(id)
        {
        }
    }

    private static class Other
    {
        [ClipTypeIdentifier("PluginText")]
        public sealed class Text : ClipObject
        {
        }
    }

    private sealed class SecondConflictingClipPlugin : FakeEditorPlugin, IClipTypeProvider
    {
        public SecondConflictingClipPlugin()
            : base("plugin.second-conflict", "Second Conflict Plugin")
        {
        }

        public IEnumerable<Type> GetClipTypes()
        {
            yield return typeof(Other.Text);
        }
    }

    [ClipTypeIdentifier("Ctorless")]
    private sealed class ClipWithoutPublicParameterlessConstructor : ClipObject
    {
        public ClipWithoutPublicParameterlessConstructor(string id)
            : base(id)
        {
        }
    }

}

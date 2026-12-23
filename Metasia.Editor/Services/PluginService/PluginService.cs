using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Avalonia.Controls;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.Models;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Services.PluginService
{
    public class PluginService : IPluginService
    {
        private readonly List<IEditorPlugin> _editorPlugins = [];

        public IReadOnlyList<IEditorPlugin> EditorPlugins => _editorPlugins.AsReadOnly();

        public List<IMediaInputPlugin> MediaInputPlugins { get; private set; } = [];

        private readonly List<IMediaOutputPlugin> _mediaOutputPlugins = [];

        public IReadOnlyList<PluginTypeInfo> PluginClipTypes => _pluginClipTypes;
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes => _pluginVisualEffectTypes;
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes => _pluginAudioEffectTypes;

        public IReadOnlyList<PluginIdentity> DetectedPlugins => _detectedPlugins;

        private readonly List<PluginTypeInfo> _pluginClipTypes = [];
        private readonly List<PluginTypeInfo> _pluginVisualEffectTypes = [];
        private readonly List<PluginTypeInfo> _pluginAudioEffectTypes = [];
        private readonly List<PluginIdentity> _detectedPlugins = [];

        private readonly MediaAccessorRouter _mediaAccessorRouter;
        private readonly MediaOutputRegistry _mediaOutputRegistry;
        private readonly TypeRegistry _typeRegistry;
        private readonly INotificationService _notificationService;
        private readonly Func<Task<IEnumerable<IEditorPlugin>>> _pluginLoader;
        private readonly Action<IEditorPlugin> _pluginUnloader;
        private readonly ILogger<PluginService> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private readonly ISelectionState _selectionState;
        private readonly ITimelineViewStateStore _timelineViewStateStore;
        private readonly IPlaybackState _playbackState;
        private readonly IProjectService _projectService;
        private readonly IProjectLifecycleService _projectLifecycleService;
        private readonly IEditingService _editingService;
        private readonly ITimelineService _timelineService;
        private readonly IPropertyService _propertyService;
        private readonly ITypeCatalog _typeCatalog;
        private readonly IRenderService _renderService;
        private readonly ISettingsService? _settingsService;
        private readonly Func<string, string> _pluginDataDirectoryResolver;
        private readonly List<PluginLoadError> _pluginLoadErrors = [];
        private readonly TimeSpan _pluginInitializationTimeout;
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
        private readonly object _lifecycleStateLock = new();
        private Task? _disposeTask;
        private int _activeLifecycleOperations;
        private bool _disposeStarted;
        private bool _lifecycleGateDisposed;
        private bool _disposed;

        /// <summary>
        /// 直近のプラグイン読み込みで発生した問題。
        /// </summary>
        public IReadOnlyList<PluginLoadError> PluginLoadErrors => _pluginLoadErrors;

        public PluginService(
            MediaAccessorRouter mediaAccessorRouter,
            MediaOutputRegistry mediaOutputRegistry,
            TypeRegistry typeRegistry,
            ISelectionState selectionState,
            ITimelineViewStateStore timelineViewStateStore,
            IPlaybackState playbackState,
            IProjectService projectService,
            IProjectLifecycleService projectLifecycleService,
            IEditingService editingService,
            ITimelineService timelineService,
            IPropertyService propertyService,
            ITypeCatalog typeCatalog,
            INotificationService notificationService,
            IRenderService renderService,
            Func<Task<IEnumerable<IEditorPlugin>>>? pluginLoader = null,
            ILogger<PluginService>? logger = null,
            ILoggerFactory? loggerFactory = null,
            TimeSpan? pluginInitializationTimeout = null,
            ISettingsService? settingsService = null,
            Action<IEditorPlugin>? pluginUnloader = null,
            Func<string, string>? pluginDataDirectoryResolver = null)
        {
            _mediaAccessorRouter = mediaAccessorRouter;
            _mediaOutputRegistry = mediaOutputRegistry;
            _typeRegistry = typeRegistry;
            _notificationService = notificationService;
            _logger = logger ?? NullLogger<PluginService>.Instance;
            _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
            _selectionState = selectionState;
            _timelineViewStateStore = timelineViewStateStore;
            _playbackState = playbackState;
            _projectService = projectService;
            _projectLifecycleService = projectLifecycleService;
            _editingService = editingService;
            _timelineService = timelineService;
            _propertyService = propertyService;
            _typeCatalog = typeCatalog;
            _renderService = renderService;
            _settingsService = settingsService;
            _pluginInitializationTimeout = pluginInitializationTimeout ?? TimeSpan.FromSeconds(30);
            _pluginLoader = pluginLoader ?? (() => PluginLoader.LoadEditorPluginsAsync(error => _pluginLoadErrors.Add(error)));
            _pluginUnloader = pluginUnloader ?? PluginLoader.UnloadPlugin;
            _pluginDataDirectoryResolver = pluginDataDirectoryResolver ?? MetasiaPaths.EnsurePluginDataDirectory;
        }

        public async Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            if (!TryBeginLifecycleOperation())
            {
                throw new ObjectDisposedException(nameof(PluginService));
            }

            try
            {
                await _lifecycleGate.WaitAsync().ConfigureAwait(true);
                try
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);

                    _logger.LogInformation("プラグインの読み込みを開始します。");
                    _pluginLoadErrors.Clear();
                    await UnloadPluginsAsync().ConfigureAwait(true);

                    try
                    {
                        var loadedPlugins = (await _pluginLoader().ConfigureAwait(true)).ToList();
                        _editorPlugins.Clear();
                        _editorPlugins.AddRange(loadedPlugins);
                    }
                    catch (Exception ex)
                    {
                        _pluginLoadErrors.Add(new PluginLoadError("loader", "プラグイン一覧を取得できませんでした。", ex));
                        _logger.LogError(ex, "プラグイン一覧を取得できませんでした。");
                    }

                    await InitializePluginsAsync().ConfigureAwait(true);

                    try
                    {
                        RegisterMediaInputPlugins();
                    }
                    catch (Exception ex)
                    {
                        _pluginLoadErrors.Add(new PluginLoadError("registration", "メディア入力プラグインの登録処理に失敗しました。", ex));
                        _logger.LogError(ex, "メディア入力プラグインの登録処理に失敗しました。");
                    }

                    try
                    {
                        RegisterMediaOutputPlugins();
                    }
                    catch (Exception ex)
                    {
                        _pluginLoadErrors.Add(new PluginLoadError("registration", "メディア出力プラグインの登録処理に失敗しました。", ex));
                        _logger.LogError(ex, "メディア出力プラグインの登録処理に失敗しました。");
                    }

                    _logger.LogInformation("{PluginCount} 個のプラグインを読み込み、{ErrorCount} 件の問題を検出しました。", _editorPlugins.Count, _pluginLoadErrors.Count);

                    if (_pluginLoadErrors.Count > 0)
                    {
                        _notificationService.ShowWarning(
                            "プラグイン読み込み警告",
                            $"{_pluginLoadErrors.Count} 件のプラグインの問題を検出しました。詳細はログを確認してください。");
                    }

                    return _editorPlugins.ToArray();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
            }
            finally
            {
                EndLifecycleOperation();
            }
        }

        private async Task InitializePluginsAsync()
        {
            var validPlugins = new List<(IEditorPlugin Plugin, PluginIdentity Identity)>();
            var rejectedPlugins = new List<IEditorPlugin>();
            var seenIdentifiers = new HashSet<string>(StringComparer.Ordinal);
            _detectedPlugins.Clear();
            var disabledPlugins = new HashSet<string>(
                _settingsService?.CurrentSettings.Plugins?.DisabledPlugins ?? [],
                StringComparer.Ordinal);

            foreach (var plugin in _editorPlugins)
            {
                PluginIdentity? identity = null;
                try
                {
                    identity = plugin.Identity;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "プラグインのIdentityを取得できませんでした: {PluginType}", plugin.GetType().FullName);
                    _pluginLoadErrors.Add(new PluginLoadError(plugin.GetType().FullName ?? "unknown", "プラグインのIdentityを取得できませんでした。", ex));
                    rejectedPlugins.Add(plugin);
                    continue;
                }

                if (identity is null)
                {
                    _logger.LogError("プラグインのIdentityがnullです: {PluginType}", plugin.GetType().FullName);
                    _pluginLoadErrors.Add(new PluginLoadError(plugin.GetType().FullName ?? "unknown", "プラグインのIdentityがnullです。", null));
                    rejectedPlugins.Add(plugin);
                    continue;
                }

                if (!seenIdentifiers.Add(identity.Identifier))
                {
                    if (disabledPlugins.Contains(identity.Identifier))
                    {
                        rejectedPlugins.Add(plugin);
                        continue;
                    }

                    _logger.LogError("プラグイン識別子が重複しています: {PluginIdentifier}", identity.Identifier);
                    _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, "プラグイン識別子が重複しています。", null));
                    rejectedPlugins.Add(plugin);
                    continue;
                }

                validPlugins.Add((plugin, identity));
            }

            foreach (var rejectedPlugin in rejectedPlugins)
            {
                _editorPlugins.Remove(rejectedPlugin);
                await SafeDisposePluginAsync(rejectedPlugin).ConfigureAwait(true);
                UnloadPluginContext(rejectedPlugin);
            }

            var enabledPlugins = new List<(IEditorPlugin Plugin, PluginIdentity Identity)>();
            foreach (var entry in validPlugins)
            {
                _detectedPlugins.Add(entry.Identity);
                if (disabledPlugins.Contains(entry.Identity.Identifier))
                {
                    _logger.LogInformation("無効に設定されているためプラグインを読み込みません: {PluginIdentifier}", entry.Identity.Identifier);
                    _editorPlugins.Remove(entry.Plugin);
                    await SafeDisposePluginAsync(entry.Plugin).ConfigureAwait(true);
                    UnloadPluginContext(entry.Plugin);
                    continue;
                }

                enabledPlugins.Add(entry);
            }

            // プラグインがInitializeAsync中に型カタログを参照できるよう、初期化より前に型を登録する
            try
            {
                RegisterPluginTypes();
            }
            catch (Exception ex)
            {
                _pluginLoadErrors.Add(new PluginLoadError("registration", "プラグインの型登録に失敗しました。", ex));
                _logger.LogError(ex, "プラグインの型登録に失敗しました。");
            }

            var failedPlugins = new List<(IEditorPlugin Plugin, PluginIdentity Identity)>();
            var timedOutPlugins = new List<(IEditorPlugin Plugin, PluginIdentity Identity, Task InitializationTask, CancellationTokenSource InitializationCts)>();
            foreach (var (plugin, identity) in enabledPlugins)
            {
                string pluginDataDirectory;
                try
                {
                    pluginDataDirectory = _pluginDataDirectoryResolver(identity.Identifier);
                    if (string.IsNullOrWhiteSpace(pluginDataDirectory))
                    {
                        throw new InvalidOperationException("プラグインデータディレクトリのパスが空です。");
                    }

                    pluginDataDirectory = Path.GetFullPath(pluginDataDirectory);
                }
                catch (Exception ex)
                {
                    RecordPluginError(identity, "プラグインデータディレクトリを準備できませんでした。", ex);
                    failedPlugins.Add((plugin, identity));
                    continue;
                }

                var initializationCts = new CancellationTokenSource();
                Task? initializationTask = null;
                var keepCtsForCleanup = false;
                try
                {
                    var pluginLogger = _loggerFactory.CreateLogger($"Metasia.Plugin.{identity.Identifier}");
                    var hostContext = new EditorHostContext(
                        _selectionState,
                        _timelineViewStateStore,
                        _playbackState,
                        _notificationService,
                        new PluginLoggerAdapter(pluginLogger),
                        _projectService,
                        _projectLifecycleService,
                        _editingService,
                        _timelineService,
                        _propertyService,
                        _typeCatalog,
                        _renderService,
                        pluginDataDirectory);

                    // 初期化はUIスレッドから切り離し、同期的にブロックするプラグインでもタイムアウトできるようにする
                    // 専用スレッドで動かし、初期化が返らないプラグインがスレッドプールを占有し続けないようにする
                    initializationTask = Task.Factory.StartNew(
                        () => plugin.InitializeAsync(hostContext, initializationCts.Token).AsTask(),
                        CancellationToken.None,
                        TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach,
                        TaskScheduler.Default).Unwrap();
                    await initializationTask.WaitAsync(_pluginInitializationTimeout).ConfigureAwait(true);

                    if (plugin is IMediaInputPlugin mediaInputPlugin)
                    {
                        MediaInputPlugins.Add(mediaInputPlugin);
                    }
                    if (plugin is IMediaOutputPlugin mediaOutputPlugin)
                    {
                        _mediaOutputPlugins.Add(mediaOutputPlugin);
                    }

                    _logger.LogInformation("プラグインを初期化しました: {PluginName} {PluginVersion} {PluginIdentifier}", identity.Name, identity.Version, identity.Identifier);
                }
                catch (TimeoutException)
                {
                    _logger.LogError("プラグインの初期化がタイムアウトしました。プラグイン: {PluginIdentifier}", identity.Identifier);
                    _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, "プラグインの初期化がタイムアウトしました。", null));
                    keepCtsForCleanup = true;
                    timedOutPlugins.Add((plugin, identity, initializationTask!, initializationCts));
                }
                catch (OperationCanceledException)
                {
                    _logger.LogError("プラグインの初期化がキャンセルされました。プラグイン: {PluginIdentifier}", identity.Identifier);
                    _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, "プラグインの初期化がキャンセルされました。", null));
                    failedPlugins.Add((plugin, identity));
                }
                catch (Exception ex)
                {
                    RecordPluginError(identity, "プラグインの初期化に失敗しました。", ex);
                    failedPlugins.Add((plugin, identity));
                }
                finally
                {
                    if (!keepCtsForCleanup)
                    {
                        initializationCts.Dispose();
                    }
                }
            }

            foreach (var (failedPlugin, identity) in failedPlugins)
            {
                _editorPlugins.Remove(failedPlugin);
                UnregisterPluginTypes(identity);
                await SafeDisposePluginAsync(failedPlugin).ConfigureAwait(true);
                UnloadPluginContext(failedPlugin);
            }

            foreach (var (timedOutPlugin, identity, initializationTask, initializationCts) in timedOutPlugins)
            {
                _editorPlugins.Remove(timedOutPlugin);
                UnregisterPluginTypes(identity);
                DetachTimedOutPlugin(timedOutPlugin, identity.Identifier, initializationTask, initializationCts);
            }
        }

        private void DetachTimedOutPlugin(IEditorPlugin plugin, string pluginIdentifier, Task initializationTask, CancellationTokenSource initializationCts)
        {
            // 初期化が返らないプラグインを待たずに切り離す。読み込みコンテキストの解放要求はここで出し、
            // 初期化タスクが完了したときだけキャンセルと終了処理を行う。
            // Unload() は実行中のコードを止めないため、初期化が終わるまで実際の解放は行われない。
            // 解放要求後にプラグインが遅延読み込みを試みると失敗しうることを前提とする
            UnloadPluginContext(plugin);
            _ = CancelAndDisposeTimedOutPluginAsync(plugin, pluginIdentifier, initializationTask, initializationCts);
        }

        private async Task CancelAndDisposeTimedOutPluginAsync(IEditorPlugin plugin, string pluginIdentifier, Task initializationTask, CancellationTokenSource initializationCts)
        {
            try
            {
                // キャンセルコールバックをUIスレッドで実行しないよう、バックグラウンドでキャンセルする
                await Task.Run(() =>
                {
                    try
                    {
                        initializationCts.Cancel();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "タイムアウトしたプラグインのキャンセル処理に失敗しました。プラグイン: {PluginIdentifier}", pluginIdentifier);
                    }
                }).ConfigureAwait(false);

                try
                {
                    await initializationTask.ConfigureAwait(false);
                    _logger.LogInformation("タイムアウト後に初期化が完了したプラグインを終了します。プラグイン: {PluginIdentifier}", pluginIdentifier);
                }
                catch (OperationCanceledException)
                {
                    // 初期化の失敗はタイムアウトとして記録済み
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "タイムアウトしたプラグインの初期化が後から失敗しました。プラグイン: {PluginIdentifier}", pluginIdentifier);
                }
                finally
                {
                    initializationCts.Dispose();
                }

                await SafeDisposePluginAsync(plugin).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "タイムアウトしたプラグインの後片付けに失敗しました。プラグイン: {PluginIdentifier}", pluginIdentifier);
            }
        }

        private void UnloadPluginContext(IEditorPlugin plugin)
        {
            try
            {
                _pluginUnloader(plugin);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プラグインの読み込みコンテキストを解放できませんでした: {PluginType}", plugin.GetType().FullName);
            }
        }

        private void UnregisterPluginTypes(PluginIdentity identity)
        {
            _typeRegistry.UnregisterPlugin(identity.Identifier);
            _pluginClipTypes.RemoveAll(x => string.Equals(x.PluginIdentifier, identity.Identifier, StringComparison.Ordinal));
            _pluginVisualEffectTypes.RemoveAll(x => string.Equals(x.PluginIdentifier, identity.Identifier, StringComparison.Ordinal));
            _pluginAudioEffectTypes.RemoveAll(x => string.Equals(x.PluginIdentifier, identity.Identifier, StringComparison.Ordinal));
        }

        private async Task SafeDisposePluginAsync(IEditorPlugin plugin)
        {
            try
            {
                await plugin.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プラグインの終了処理に失敗しました: {PluginType}", plugin.GetType().FullName);
            }
        }

        private async Task UnloadPluginsAsync()
        {
            foreach (var plugin in _editorPlugins)
            {
                var identifier = plugin.GetType().FullName ?? "unknown";
                try
                {
                    var identity = plugin.Identity;
                    if (identity is not null)
                    {
                        identifier = identity.Identifier;
                    }

                    await plugin.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "プラグインの終了処理に失敗しました。プラグイン: {PluginIdentifier}", identifier);
                }

                _typeRegistry.UnregisterPlugin(identifier);
                _mediaAccessorRouter.UnregisterAccessor(identifier);
                UnloadPluginContext(plugin);
            }

            _editorPlugins.Clear();
            MediaInputPlugins.Clear();
            _mediaOutputPlugins.Clear();
            _mediaOutputRegistry.Clear();
            _pluginClipTypes.Clear();
            _pluginVisualEffectTypes.Clear();
            _pluginAudioEffectTypes.Clear();
            _detectedPlugins.Clear();
        }

        public ValueTask DisposeAsync()
        {
            Task disposeTask;
            TaskCompletionSource? starter = null;
            lock (_lifecycleStateLock)
            {
                if (_disposeTask is null)
                {
                    _disposeStarted = true;
                    _activeLifecycleOperations++;
                    starter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    _disposeTask = starter.Task;
                }
                disposeTask = _disposeTask;
            }

            if (starter is not null)
            {
                _ = DisposeCoreAsync(starter);
            }

            return new ValueTask(disposeTask);
        }

        private async Task DisposeCoreAsync(TaskCompletionSource starter)
        {
            try
            {
                await _lifecycleGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _disposed = true;
                    await UnloadPluginsAsync().ConfigureAwait(false);
                    _pluginLoadErrors.Clear();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
                starter.TrySetResult();
            }
            catch (Exception ex)
            {
                starter.TrySetException(ex);
            }
            finally
            {
                EndLifecycleOperation();
            }
        }

        private bool TryBeginLifecycleOperation()
        {
            lock (_lifecycleStateLock)
            {
                if (_disposeStarted || _lifecycleGateDisposed)
                {
                    return false;
                }

                _activeLifecycleOperations++;
                return true;
            }
        }

        private void EndLifecycleOperation()
        {
            lock (_lifecycleStateLock)
            {
                _activeLifecycleOperations--;
                if (_disposeStarted && _activeLifecycleOperations == 0 && !_lifecycleGateDisposed)
                {
                    _lifecycleGateDisposed = true;
                    _lifecycleGate.Dispose();
                }
            }
        }

        private void RecordPluginError(PluginIdentity identity, string message, Exception exception)
        {
            _logger.LogError(exception, "{Message} プラグイン: {PluginName} {PluginIdentifier}", message, identity.Name, identity.Identifier);
            _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, message, exception));
        }

        private void RegisterPluginTypes()
        {
            foreach (var plugin in _editorPlugins)
            {
                var identity = plugin.Identity;
                var seenIdentifiers = new HashSet<string>(StringComparer.Ordinal);
                try
                {
                    if (plugin is IClipTypeProvider clipProvider)
                    {
                        RegisterClipTypes(plugin, clipProvider, seenIdentifiers);
                    }
                    if (plugin is IVisualEffectTypeProvider visualEffectProvider)
                    {
                        RegisterVisualEffectTypes(plugin, visualEffectProvider, seenIdentifiers);
                    }
                    if (plugin is IAudioEffectTypeProvider audioEffectProvider)
                    {
                        RegisterAudioEffectTypes(plugin, audioEffectProvider, seenIdentifiers);
                    }
                }
                catch (Exception ex)
                {
                    RecordPluginError(identity, "プラグインの型登録に失敗しました。", ex);
                }
            }
        }

        private void RegisterClipTypes(IEditorPlugin plugin, IClipTypeProvider provider, HashSet<string> seenIdentifiers)
        {
            var identity = plugin.Identity;
            IEnumerable<Type> types;
            try
            {
                types = provider.GetClipTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(identity, "クリップ型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(ClipObject), typeof(ClipTypeIdentifierAttribute), identity, out var attribute))
                    continue;

                var identifier = ((ClipTypeIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("クリップ型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                if (!seenIdentifiers.Add(identifier))
                {
                    _logger.LogWarning("型の識別子が重複するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                var typeId = $"{identity.Identifier}:{identifier}";
                _typeRegistry.Register(identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveClipDisplayName(type);
                _pluginClipTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = identity.Name,
                    PluginIdentifier = identity.Identifier,
                    Type = type
                });
            }
        }

        private void RegisterVisualEffectTypes(IEditorPlugin plugin, IVisualEffectTypeProvider provider, HashSet<string> seenIdentifiers)
        {
            var identity = plugin.Identity;
            IEnumerable<Type> types;
            try
            {
                types = provider.GetVisualEffectTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(identity, "視覚エフェクト型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(VisualEffectBase), typeof(VisualEffectIdentifierAttribute), identity, out var attribute))
                    continue;

                var identifier = ((VisualEffectIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("視覚エフェクト型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                if (!seenIdentifiers.Add(identifier))
                {
                    _logger.LogWarning("型の識別子が重複するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                var typeId = $"{identity.Identifier}:{identifier}";
                _typeRegistry.Register(identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveVisualEffectDisplayName(type);
                _pluginVisualEffectTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = identity.Name,
                    PluginIdentifier = identity.Identifier,
                    Type = type
                });
            }
        }

        private void RegisterAudioEffectTypes(IEditorPlugin plugin, IAudioEffectTypeProvider provider, HashSet<string> seenIdentifiers)
        {
            var identity = plugin.Identity;
            IEnumerable<Type> types;
            try
            {
                types = provider.GetAudioEffectTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(identity, "音声エフェクト型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(AudioEffectBase), typeof(AudioEffectIdentifierAttribute), identity, out var attribute))
                    continue;

                var identifier = ((AudioEffectIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("音声エフェクト型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                if (!seenIdentifiers.Add(identifier))
                {
                    _logger.LogWarning("型の識別子が重複するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, identity.Identifier);
                    continue;
                }

                var typeId = $"{identity.Identifier}:{identifier}";
                _typeRegistry.Register(identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveAudioEffectDisplayName(type);
                _pluginAudioEffectTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = identity.Name,
                    PluginIdentifier = identity.Identifier,
                    Type = type
                });
            }
        }

        private bool TryValidatePluginType(Type type, Type requiredBaseType, Type requiredAttributeType, PluginIdentity identity, out Attribute? attribute)
        {
            attribute = null;

            if (!requiredBaseType.IsAssignableFrom(type))
            {
                _logger.LogWarning("{TypeName} は {BaseTypeName} を継承していないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, requiredBaseType.Name, identity.Identifier);
                return false;
            }

            if (type.IsAbstract || !type.IsClass)
            {
                _logger.LogWarning("{TypeName} は具象クラスではないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, identity.Identifier);
                return false;
            }

            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                _logger.LogWarning("{TypeName} に公開された引数なしのコンストラクターがないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, identity.Identifier);
                return false;
            }

            var existingType = _typeRegistry.GetTypeByTypeName(type.Name);
            if (existingType is not null && existingType != type)
            {
                _logger.LogWarning("{TypeName} が {ExistingTypeName} と名前で衝突するためスキップしました。プラグイン: {PluginIdentifier}", type.Name, existingType.FullName, identity.Identifier);
                return false;
            }

            var attr = Attribute.GetCustomAttribute(type, requiredAttributeType, inherit: false);
            if (attr is null)
            {
                _logger.LogWarning("{TypeName} に {AttributeName} がないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, requiredAttributeType.Name, identity.Identifier);
                return false;
            }

            attribute = attr;
            return true;
        }

        private void RegisterMediaInputPlugins()
        {
            foreach (var plugin in MediaInputPlugins)
            {
                TryRegisterMediaPlugin(
                    plugin,
                    "メディア入力プラグインの登録に失敗しました。",
                    identity => _mediaAccessorRouter.RegisterAccessor(identity.Identifier, identity.Name, plugin));
            }
        }

        private void RegisterMediaOutputPlugins()
        {
            foreach (var plugin in _mediaOutputPlugins)
            {
                TryRegisterMediaPlugin(
                    plugin,
                    "メディア出力プラグインの登録に失敗しました。",
                    identity => _mediaOutputRegistry.Register(identity.Identifier, plugin));
            }
        }

        private void TryRegisterMediaPlugin(IEditorPlugin plugin, string errorMessage, Action<PluginIdentity> register)
        {
            PluginIdentity? identity = null;
            try
            {
                identity = plugin.Identity ?? throw new InvalidOperationException("プラグインのIdentityがnullです。");
                register(identity);
            }
            catch (Exception ex)
            {
                if (identity is not null)
                {
                    RecordPluginError(identity, errorMessage, ex);
                }
                else
                {
                    string source = plugin.GetType().FullName ?? "unknown";
                    _logger.LogError(ex, "{Message} プラグイン: {PluginType}", errorMessage, source);
                    _pluginLoadErrors.Add(new PluginLoadError(source, errorMessage, ex));
                }
            }
        }

        public IEnumerable<IPluginSettingsProvider> GetSettingsProviders()
        {
            foreach (var plugin in _editorPlugins)
            {
                if (plugin is IPluginSettingsProvider settingsProvider)
                {
                    yield return settingsProvider;
                }
            }
        }

        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels()
        {
            foreach (var plugin in _editorPlugins)
            {
                if (plugin is not ILeftPanePanelProvider panelProvider)
                {
                    continue;
                }

                var identity = plugin.Identity;
                var safePanels = new List<LeftPanePanelDefinition>();
                try
                {
                    foreach (var panel in panelProvider.GetLeftPanePanels() ?? [])
                    {
                        if (panel is null)
                        {
                            continue;
                        }

                        safePanels.Add(new LeftPanePanelDefinition(
                            $"{identity.Identifier}:{panel.Id}",
                            panel.Title,
                            WrapCreateView(identity, panel),
                            panel.Tooltip,
                            panel.Icon));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "左ペインのパネルを取得できませんでした。プラグイン: {PluginIdentifier}", identity.Identifier);
                }

                foreach (var panel in safePanels)
                {
                    yield return panel;
                }
            }
        }

        private Func<Control> WrapCreateView(PluginIdentity identity, LeftPanePanelDefinition panel)
        {
            return () =>
            {
                try
                {
                    return panel.CreateView();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "左ペインのビューを作成できませんでした。パネル: {PanelId}, プラグイン: {PluginIdentifier}", panel.Id, identity.Identifier);
                    throw;
                }
            };
        }
    }
}

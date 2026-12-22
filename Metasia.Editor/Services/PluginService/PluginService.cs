using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using System;
using System.Collections.Generic;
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
        public List<IEditorPlugin> EditorPlugins { get; private set; } = [];

        public List<IMediaInputPlugin> MediaInputPlugins { get; private set; } = [];

        public List<IMediaOutputPlugin> MediaOutputPlugins { get; private set; } = [];

        public IReadOnlyList<PluginTypeInfo> PluginClipTypes => _pluginClipTypes;
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes => _pluginVisualEffectTypes;
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes => _pluginAudioEffectTypes;

        public IReadOnlyList<PluginIdentity> DetectedPlugins => _detectedPlugins;

        private readonly List<PluginTypeInfo> _pluginClipTypes = [];
        private readonly List<PluginTypeInfo> _pluginVisualEffectTypes = [];
        private readonly List<PluginTypeInfo> _pluginAudioEffectTypes = [];
        private readonly List<PluginIdentity> _detectedPlugins = [];

        private readonly MediaAccessorRouter _mediaAccessorRouter;
        private readonly TypeRegistry _typeRegistry;
        private readonly INotificationService _notificationService;
        private readonly Func<Task<IEnumerable<IEditorPlugin>>> _pluginLoader;
        private readonly ILogger<PluginService> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private readonly ISelectionState _selectionState;
        private readonly ITimelineViewStateStore _timelineViewStateStore;
        private readonly IPlaybackState _playbackState;
        private readonly IProjectService _projectService;
        private readonly IEditingService _editingService;
        private readonly ITimelineService _timelineService;
        private readonly IPropertyService _propertyService;
        private readonly ITypeCatalog _typeCatalog;
        private readonly ISettingsService? _settingsService;
        private readonly List<PluginLoadError> _pluginLoadErrors = [];
        private readonly TimeSpan _pluginInitializationTimeout;
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
        private bool _disposed;

        /// <summary>
        /// 直近のプラグイン読み込みで発生した問題。
        /// </summary>
        public IReadOnlyList<PluginLoadError> PluginLoadErrors => _pluginLoadErrors;

        public PluginService(
            MediaAccessorRouter mediaAccessorRouter,
            TypeRegistry typeRegistry,
            ISelectionState selectionState,
            ITimelineViewStateStore timelineViewStateStore,
            IPlaybackState playbackState,
            IProjectService projectService,
            IEditingService editingService,
            ITimelineService timelineService,
            IPropertyService propertyService,
            ITypeCatalog typeCatalog,
            INotificationService notificationService,
            Func<Task<IEnumerable<IEditorPlugin>>>? pluginLoader = null,
            ILogger<PluginService>? logger = null,
            ILoggerFactory? loggerFactory = null,
            TimeSpan? pluginInitializationTimeout = null,
            ISettingsService? settingsService = null)
        {
            _mediaAccessorRouter = mediaAccessorRouter;
            _typeRegistry = typeRegistry;
            _notificationService = notificationService;
            _logger = logger ?? NullLogger<PluginService>.Instance;
            _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
            _selectionState = selectionState;
            _timelineViewStateStore = timelineViewStateStore;
            _playbackState = playbackState;
            _projectService = projectService;
            _editingService = editingService;
            _timelineService = timelineService;
            _propertyService = propertyService;
            _typeCatalog = typeCatalog;
            _settingsService = settingsService;
            _pluginInitializationTimeout = pluginInitializationTimeout ?? TimeSpan.FromSeconds(30);
            _pluginLoader = pluginLoader ?? (() => PluginLoader.LoadEditorPluginsAsync(error => _pluginLoadErrors.Add(error)));
        }

        public async Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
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
                    EditorPlugins = (await _pluginLoader().ConfigureAwait(true)).ToList();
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
                    RegisterMediaOutputPlugins();
                }
                catch (Exception ex)
                {
                    _pluginLoadErrors.Add(new PluginLoadError("registration", "プラグインの登録処理に失敗しました。", ex));
                    _logger.LogError(ex, "プラグインの登録処理に失敗しました。");
                }

                _logger.LogInformation("{PluginCount} 個のプラグインを読み込み、{ErrorCount} 件の問題を検出しました。", EditorPlugins.Count, _pluginLoadErrors.Count);

                if (_pluginLoadErrors.Count > 0)
                {
                    _notificationService.ShowWarning(
                        "プラグイン読み込み警告",
                        $"{_pluginLoadErrors.Count} 件のプラグインの問題を検出しました。詳細はログを確認してください。");
                }

                return EditorPlugins;
            }
            finally
            {
                _lifecycleGate.Release();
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

            foreach (var plugin in EditorPlugins)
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
                EditorPlugins.Remove(rejectedPlugin);
                await SafeDisposePluginAsync(rejectedPlugin).ConfigureAwait(true);
            }

            var enabledPlugins = new List<(IEditorPlugin Plugin, PluginIdentity Identity)>();
            foreach (var entry in validPlugins)
            {
                _detectedPlugins.Add(entry.Identity);
                if (disabledPlugins.Contains(entry.Identity.Identifier))
                {
                    _logger.LogInformation("無効に設定されているためプラグインを読み込みません: {PluginIdentifier}", entry.Identity.Identifier);
                    EditorPlugins.Remove(entry.Plugin);
                    await SafeDisposePluginAsync(entry.Plugin).ConfigureAwait(true);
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
            foreach (var (plugin, identity) in enabledPlugins)
            {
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
                        _editingService,
                        _timelineService,
                        _propertyService,
                        _typeCatalog);

                    using var initializationCts = new CancellationTokenSource(_pluginInitializationTimeout);
                    await plugin.InitializeAsync(hostContext, initializationCts.Token)
                        .AsTask()
                        .WaitAsync(_pluginInitializationTimeout)
                        .ConfigureAwait(true);

                    if (plugin is IMediaInputPlugin mediaInputPlugin)
                    {
                        MediaInputPlugins.Add(mediaInputPlugin);
                    }
                    if (plugin is IMediaOutputPlugin mediaOutputPlugin)
                    {
                        MediaOutputPlugins.Add(mediaOutputPlugin);
                    }

                    _logger.LogInformation("プラグインを初期化しました: {PluginName} {PluginVersion} {PluginIdentifier}", identity.Name, identity.Version, identity.Identifier);
                }
                catch (TimeoutException)
                {
                    _logger.LogError("プラグインの初期化がタイムアウトしました。プラグイン: {PluginIdentifier}", identity.Identifier);
                    _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, "プラグインの初期化がタイムアウトしました。", null));
                    failedPlugins.Add((plugin, identity));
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
            }

            foreach (var (failedPlugin, identity) in failedPlugins)
            {
                EditorPlugins.Remove(failedPlugin);
                UnregisterPluginTypes(identity);
                await SafeDisposePluginAsync(failedPlugin).ConfigureAwait(true);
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
            foreach (var plugin in EditorPlugins)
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
            }

            EditorPlugins.Clear();
            MediaInputPlugins.Clear();
            MediaOutputPlugins.Clear();
            _pluginClipTypes.Clear();
            _pluginVisualEffectTypes.Clear();
            _pluginAudioEffectTypes.Clear();
            _detectedPlugins.Clear();
        }

        public async ValueTask DisposeAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                await UnloadPluginsAsync().ConfigureAwait(false);
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private void RecordPluginError(PluginIdentity identity, string message, Exception exception)
        {
            _logger.LogError(exception, "{Message} プラグイン: {PluginName} {PluginIdentifier}", message, identity.Name, identity.Identifier);
            _pluginLoadErrors.Add(new PluginLoadError(identity.Identifier, message, exception));
        }

        private void RegisterPluginTypes()
        {
            foreach (var plugin in EditorPlugins)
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
                var identity = plugin.Identity;
                try
                {
                    _mediaAccessorRouter.RegisterAccessor(identity.Identifier, identity.Name, plugin);
                }
                catch (Exception ex)
                {
                    RecordPluginError(identity, "メディア入力プラグインの登録に失敗しました。", ex);
                }
            }
        }

        private void RegisterMediaOutputPlugins()
        {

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

        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels()
        {
            foreach (var plugin in EditorPlugins)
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

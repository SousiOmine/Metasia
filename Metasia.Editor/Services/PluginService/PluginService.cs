using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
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
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.States;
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

        private readonly List<PluginTypeInfo> _pluginClipTypes = [];
        private readonly List<PluginTypeInfo> _pluginVisualEffectTypes = [];
        private readonly List<PluginTypeInfo> _pluginAudioEffectTypes = [];

        private readonly MediaAccessorRouter _mediaAccessorRouter;
        private readonly TypeRegistry _typeRegistry;
        private readonly INotificationService _notificationService;
        private readonly Func<Task<IEnumerable<IEditorPlugin>>> _pluginLoader;
        private readonly ILogger<PluginService> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private readonly IEditCommandManager _editCommandManager;
        private readonly ISelectionState _selectionState;
        private readonly ITimelineViewStateStore _timelineViewStateStore;
        private readonly IPlaybackState _playbackState;
        private readonly List<PluginLoadError> _pluginLoadErrors = [];
        private static readonly TimeSpan PluginInitializationTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// 直近のプラグイン読み込みで発生した問題。
        /// </summary>
        public IReadOnlyList<PluginLoadError> PluginLoadErrors => _pluginLoadErrors;

        public PluginService(
            MediaAccessorRouter mediaAccessorRouter,
            TypeRegistry typeRegistry,
            IEditCommandManager editCommandManager,
            ISelectionState selectionState,
            ITimelineViewStateStore timelineViewStateStore,
            IPlaybackState playbackState,
            INotificationService notificationService,
            Func<Task<IEnumerable<IEditorPlugin>>>? pluginLoader = null,
            ILogger<PluginService>? logger = null,
            ILoggerFactory? loggerFactory = null)
        {
            _mediaAccessorRouter = mediaAccessorRouter;
            _typeRegistry = typeRegistry;
            _notificationService = notificationService;
            _logger = logger ?? NullLogger<PluginService>.Instance;
            _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
            _editCommandManager = editCommandManager;
            _selectionState = selectionState;
            _timelineViewStateStore = timelineViewStateStore;
            _playbackState = playbackState;
            _pluginLoader = pluginLoader ?? (() => PluginLoader.LoadEditorPluginsAsync(error => _pluginLoadErrors.Add(error)));
        }

        public async Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            _logger.LogInformation("プラグインの読み込みを開始します。");
            _pluginLoadErrors.Clear();
            await UnloadPluginsAsync();

            try
            {
                EditorPlugins = (await _pluginLoader()).ToList();
            }
            catch (Exception ex)
            {
                _pluginLoadErrors.Add(new PluginLoadError("loader", "プラグイン一覧を取得できませんでした。", ex));
                _logger.LogError(ex, "プラグイン一覧を取得できませんでした。");
            }

            foreach (var plugin in EditorPlugins)
            {
                try
                {
                    var pluginLogger = _loggerFactory.CreateLogger($"Metasia.Plugin.{plugin.Identity.Identifier}");
                    var hostContext = new EditorHostContext(
                        _editCommandManager,
                        _selectionState,
                        _timelineViewStateStore,
                        _playbackState,
                        _notificationService,
                        new PluginLoggerAdapter(pluginLogger));

                    using var initializationCts = new CancellationTokenSource(PluginInitializationTimeout);
                    await plugin.InitializeAsync(hostContext, initializationCts.Token);

                    if (plugin is IMediaInputPlugin mediaInputPlugin)
                    {
                        MediaInputPlugins.Add(mediaInputPlugin);
                    }
                    if (plugin is IMediaOutputPlugin mediaOutputPlugin)
                    {
                        MediaOutputPlugins.Add(mediaOutputPlugin);
                    }

                    _logger.LogInformation("プラグインを初期化しました: {PluginName} {PluginVersion} {PluginIdentifier}", plugin.Identity.Name, plugin.Identity.Version, plugin.Identity.Identifier);
                }
                catch (Exception ex)
                {
                    RecordPluginError(plugin, "プラグインの初期化に失敗しました。", ex);
                }
            }

            try
            {
                RegisterMediaInputPlugins();
                RegisterMediaOutputPlugins();
                RegisterPluginTypes();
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

        private async Task UnloadPluginsAsync()
        {
            foreach (var plugin in EditorPlugins)
            {
                try
                {
                    await plugin.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "プラグインの終了処理に失敗しました。プラグイン: {PluginIdentifier}", plugin.Identity.Identifier);
                    _pluginLoadErrors.Add(new PluginLoadError(plugin.Identity.Identifier, "プラグインの終了処理に失敗しました。", ex));
                }
            }

            EditorPlugins.Clear();
            MediaInputPlugins.Clear();
            MediaOutputPlugins.Clear();
            _pluginClipTypes.Clear();
            _pluginVisualEffectTypes.Clear();
            _pluginAudioEffectTypes.Clear();
        }

        public async ValueTask DisposeAsync()
        {
            await UnloadPluginsAsync().ConfigureAwait(false);
        }

        private void RecordPluginError(IEditorPlugin plugin, string message, Exception exception)
        {
            _logger.LogError(exception, "{Message} プラグイン: {PluginName} {PluginIdentifier}", message, plugin.Identity.Name, plugin.Identity.Identifier);
            _pluginLoadErrors.Add(new PluginLoadError(plugin.Identity.Identifier, message, exception));
        }

        private void RegisterPluginTypes()
        {
            foreach (var plugin in EditorPlugins)
            {
                try
                {
                    if (plugin is IClipTypeProvider clipProvider)
                    {
                        RegisterClipTypes(plugin, clipProvider);
                    }
                    if (plugin is IVisualEffectTypeProvider visualEffectProvider)
                    {
                        RegisterVisualEffectTypes(plugin, visualEffectProvider);
                    }
                    if (plugin is IAudioEffectTypeProvider audioEffectProvider)
                    {
                        RegisterAudioEffectTypes(plugin, audioEffectProvider);
                    }
                }
                catch (Exception ex)
                {
                    RecordPluginError(plugin, "プラグインの型登録に失敗しました。", ex);
                }
            }
        }

        private void RegisterClipTypes(IEditorPlugin plugin, IClipTypeProvider provider)
        {
            IEnumerable<Type> types;
            try
            {
                types = provider.GetClipTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(plugin, "クリップ型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(ClipObject), typeof(ClipTypeIdentifierAttribute), plugin, out var attribute))
                    continue;

                var identifier = ((ClipTypeIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("クリップ型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, plugin.Identity.Identifier);
                    continue;
                }

                var typeId = $"{plugin.Identity.Identifier}:{identifier}";
                _typeRegistry.Register(plugin.Identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveClipDisplayName(type);
                _pluginClipTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = plugin.Identity.Name,
                    PluginIdentifier = plugin.Identity.Identifier,
                    Type = type
                });
            }
        }

        private void RegisterVisualEffectTypes(IEditorPlugin plugin, IVisualEffectTypeProvider provider)
        {
            IEnumerable<Type> types;
            try
            {
                types = provider.GetVisualEffectTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(plugin, "視覚エフェクト型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(VisualEffectBase), typeof(VisualEffectIdentifierAttribute), plugin, out var attribute))
                    continue;

                var identifier = ((VisualEffectIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("視覚エフェクト型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, plugin.Identity.Identifier);
                    continue;
                }

                var typeId = $"{plugin.Identity.Identifier}:{identifier}";
                _typeRegistry.Register(plugin.Identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveVisualEffectDisplayName(type);
                _pluginVisualEffectTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = plugin.Identity.Name,
                    PluginIdentifier = plugin.Identity.Identifier,
                    Type = type
                });
            }
        }

        private void RegisterAudioEffectTypes(IEditorPlugin plugin, IAudioEffectTypeProvider provider)
        {
            IEnumerable<Type> types;
            try
            {
                types = provider.GetAudioEffectTypes() ?? [];
            }
            catch (Exception ex)
            {
                RecordPluginError(plugin, "音声エフェクト型の取得に失敗しました。", ex);
                return;
            }

            foreach (var type in types)
            {
                if (!TryValidatePluginType(type, typeof(AudioEffectBase), typeof(AudioEffectIdentifierAttribute), plugin, out var attribute))
                    continue;

                var identifier = ((AudioEffectIdentifierAttribute)attribute).Identifier;
                if (!PluginIdentifierRules.IsValidTypeIdentifier(identifier))
                {
                    _logger.LogWarning("音声エフェクト型の識別子が規約に違反するためスキップしました。識別子: {Identifier}, プラグイン: {PluginIdentifier}", identifier, plugin.Identity.Identifier);
                    continue;
                }

                var typeId = $"{plugin.Identity.Identifier}:{identifier}";
                _typeRegistry.Register(plugin.Identity.Identifier, identifier, type);

                var displayName = DisplayTextResolver.ResolveAudioEffectDisplayName(type);
                _pluginAudioEffectTypes.Add(new PluginTypeInfo
                {
                    TypeId = typeId,
                    DisplayName = displayName,
                    PluginName = plugin.Identity.Name,
                    PluginIdentifier = plugin.Identity.Identifier,
                    Type = type
                });
            }
        }

        private bool TryValidatePluginType(Type type, Type requiredBaseType, Type requiredAttributeType, IEditorPlugin plugin, out Attribute? attribute)
        {
            attribute = null;

            if (!requiredBaseType.IsAssignableFrom(type))
            {
                _logger.LogWarning("{TypeName} は {BaseTypeName} を継承していないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, requiredBaseType.Name, plugin.Identity.Identifier);
                return false;
            }

            if (type.IsAbstract || !type.IsClass)
            {
                _logger.LogWarning("{TypeName} は具象クラスではないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, plugin.Identity.Identifier);
                return false;
            }

            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                _logger.LogWarning("{TypeName} に公開された引数なしのコンストラクターがないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, plugin.Identity.Identifier);
                return false;
            }

            var existingType = _typeRegistry.GetTypeByTypeName(type.Name);
            if (existingType is not null && existingType != type)
            {
                _logger.LogWarning("{TypeName} が {ExistingTypeName} と名前で衝突するためスキップしました。プラグイン: {PluginIdentifier}", type.Name, existingType.FullName, plugin.Identity.Identifier);
                return false;
            }

            var attr = type.GetCustomAttribute(requiredAttributeType);
            if (attr is null)
            {
                _logger.LogWarning("{TypeName} に {AttributeName} がないためスキップしました。プラグイン: {PluginIdentifier}", type.Name, requiredAttributeType.Name, plugin.Identity.Identifier);
                return false;
            }

            attribute = attr;
            return true;
        }

        private void RegisterMediaInputPlugins()
        {
            foreach (var plugin in MediaInputPlugins)
            {
                try
                {
                    _mediaAccessorRouter.RegisterAccessor(plugin.Identity.Identifier, plugin.Identity.Name, plugin);
                }
                catch (Exception ex)
                {
                    RecordPluginError(plugin, "メディア入力プラグインの登録に失敗しました。", ex);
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
                            $"{plugin.Identity.Identifier}:{panel.Id}",
                            panel.Title,
                            WrapCreateView(plugin, panel),
                            panel.Tooltip,
                            panel.Icon));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "左ペインのパネルを取得できませんでした。プラグイン: {PluginIdentifier}", plugin.Identity.Identifier);
                }

                foreach (var panel in safePanels)
                {
                    yield return panel;
                }
            }
        }

        private Func<Control> WrapCreateView(IEditorPlugin plugin, LeftPanePanelDefinition panel)
        {
            return () =>
            {
                try
                {
                    return panel.CreateView();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "左ペインのビューを作成できませんでした。パネル: {PanelId}, プラグイン: {PluginIdentifier}", panel.Id, plugin.Identity.Identifier);
                    throw;
                }
            };
        }
    }
}

using System;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System.Collections.Generic;
using System.Threading.Tasks;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Services.PluginService
{
    public interface IPluginService : IAsyncDisposable
    {
        IReadOnlyList<IEditorPlugin> EditorPlugins { get; }

        List<IMediaInputPlugin> MediaInputPlugins { get; }

        IReadOnlyList<PluginTypeInfo> PluginClipTypes { get; }

        IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes { get; }

        IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes { get; }

        /// <summary>
        /// 検出されたプラグインの識別情報。無効に設定されているプラグインと初期化に失敗したプラグインも含む。
        /// Identityを取得できなかったプラグインと識別子が重複したプラグインは含まない。
        /// </summary>
        IReadOnlyList<PluginIdentity> DetectedPlugins { get; }

        /// <summary>
        /// 直近のプラグイン読み込みで発生した問題と警告。
        /// 読み込めなかったプラグインの情報も含む。
        /// </summary>
        IReadOnlyList<PluginLoadError> PluginLoadErrors { get; }

        Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync();

        IEnumerable<ToolPanelDefinition> GetToolPanels();

        IEnumerable<IPluginSettingsProvider> GetSettingsProviders();
    }
}

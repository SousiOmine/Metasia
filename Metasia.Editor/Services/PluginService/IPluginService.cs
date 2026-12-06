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
        List<IEditorPlugin> EditorPlugins { get; }

        List<IMediaInputPlugin> MediaInputPlugins { get; }

        List<IMediaOutputPlugin> MediaOutputPlugins { get; }

        IReadOnlyList<PluginTypeInfo> PluginClipTypes { get; }

        IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes { get; }

        IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes { get; }

        Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync();

        IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels();

        IEnumerable<IPluginSettingsProvider> GetSettingsProviders();
    }
}

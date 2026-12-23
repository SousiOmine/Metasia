using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.ViewModels.Dialogs;

namespace Metasia.Editor.Tests.ViewModels.Dialogs;

[TestFixture]
public class PluginListViewModelTests
{
    [Test]
    public void Constructor_WhenNoPlugins_IsEmpty()
    {
        var viewModel = new PluginListViewModel(new FakePluginService());

        Assert.That(viewModel.Plugins, Is.Empty);
        Assert.That(viewModel.IsEmpty, Is.True);
    }

    [Test]
    public void Constructor_WhenPluginsExist_IsNotEmpty()
    {
        var service = new FakePluginService();
        service.AddPlugin(new FakePlugin());

        var viewModel = new PluginListViewModel(service);

        Assert.That(viewModel.Plugins, Has.Count.EqualTo(1));
        Assert.That(viewModel.IsEmpty, Is.False);
    }

    private sealed class FakePlugin : IEditorPlugin
    {
        public PluginIdentity Identity { get; } = new("test.plugin", "Test Plugin", "1.0.0");
        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments => [];

        public ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakePluginService : IPluginService
    {
        private readonly List<IEditorPlugin> _editorPlugins = [];
        public IReadOnlyList<IEditorPlugin> EditorPlugins => _editorPlugins;
        public List<IMediaInputPlugin> MediaInputPlugins { get; } = [];
        public void AddPlugin(IEditorPlugin plugin) => _editorPlugins.Add(plugin);
        public IReadOnlyList<PluginTypeInfo> PluginClipTypes => [];
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes => [];
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes => [];
        public IReadOnlyList<PluginIdentity> DetectedPlugins => [];

        public Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            return Task.FromResult<IEnumerable<IEditorPlugin>>(_editorPlugins);
        }

        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels()
        {
            return [];
        }

        public IEnumerable<IPluginSettingsProvider> GetSettingsProviders()
        {
            return [];
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}

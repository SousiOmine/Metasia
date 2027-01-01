using System;
using System.Collections.Generic;
using System.Threading;
using System.IO;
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

    [Test]
    public void Constructor_WarningForPlugin_IsShownOnPlugin()
    {
        var service = new FakePluginService();
        service.AddPlugin(new FakePlugin());
        service.AddLoadError(new PluginLoadError("test.plugin", "Metasia.Coreの版が一致しません。", null));

        var viewModel = new PluginListViewModel(service);

        Assert.That(viewModel.Plugins[0].HasWarnings, Is.True);
        Assert.That(viewModel.Plugins[0].WarningText, Does.Contain("Metasia.Coreの版が一致しません。"));
        Assert.That(viewModel.HasOtherMessages, Is.False);
    }

    [Test]
    public void Constructor_WarningWithAssemblyPath_IsShownOnPlugin()
    {
        var service = new FakePluginService();
        service.AddPlugin(new FakePlugin());
        string assemblyName = typeof(FakePlugin).Assembly.GetName().Name!;
        service.AddLoadError(new PluginLoadError(Path.Combine("plugins", "TestPlugin", assemblyName + ".dll"), "同梱DLLの版が異なります。", null)
        {
            AssemblyPath = Path.Combine("plugins", "TestPlugin", assemblyName + ".dll")
        });

        var viewModel = new PluginListViewModel(service);

        Assert.That(viewModel.Plugins[0].HasWarnings, Is.True);
        Assert.That(viewModel.HasOtherMessages, Is.False);
    }

    [Test]
    public void Constructor_InternalSource_IsNotPrefixedWithSource()
    {
        var service = new FakePluginService();
        service.AddLoadError(new PluginLoadError("loader", "プラグイン一覧を取得できませんでした。", null));

        var viewModel = new PluginListViewModel(service);

        Assert.That(viewModel.OtherMessages[0], Is.EqualTo("プラグイン一覧を取得できませんでした。"));
    }

    [Test]
    public void Constructor_WarningForMissingPlugin_IsListedSeparately()
    {
        var service = new FakePluginService();
        service.AddLoadError(new PluginLoadError(Path.Combine("plugins", "Other.dll"), "読み込めませんでした。", null));

        var viewModel = new PluginListViewModel(service);

        Assert.That(viewModel.HasOtherMessages, Is.True);
        Assert.That(viewModel.OtherMessages, Has.Count.EqualTo(1));
        Assert.That(viewModel.OtherMessages[0], Does.Contain("Other.dll"));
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
        private readonly List<PluginLoadError> _pluginLoadErrors = [];
        public IReadOnlyList<PluginLoadError> PluginLoadErrors => _pluginLoadErrors;
        public void AddLoadError(PluginLoadError error) => _pluginLoadErrors.Add(error);

        public Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            return Task.FromResult<IEnumerable<IEditorPlugin>>(_editorPlugins);
        }

        public IEnumerable<ToolPanelDefinition> GetToolPanels()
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

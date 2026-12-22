using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Models.Plugins;

[TestFixture]
public class PluginLoadContextTests
{
    [Test]
    public void Constructor_CreatesCollectibleContext()
    {
        var context = new PluginLoadContext(typeof(PluginLoadContext).Assembly.Location);

        Assert.That(context.IsCollectible, Is.True);
        context.Unload();
    }

    [Test]
    public void UnloadPlugin_ForPluginNotLoadedByLoader_DoesNothing()
    {
        var plugin = new FakePlugin();

        Assert.DoesNotThrow(() => PluginLoader.UnloadPlugin(plugin));
    }

    private sealed class FakePlugin : IEditorPlugin
    {
        public PluginIdentity Identity { get; } = new("test.plugin", "Test Plugin", "1.0.0");
        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments => [];

        public ValueTask InitializeAsync(Metasia.Editor.Abstractions.Hosting.IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }
    }
}

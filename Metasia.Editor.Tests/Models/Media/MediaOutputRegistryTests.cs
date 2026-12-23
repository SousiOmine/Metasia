using Avalonia.Controls;
using Metasia.Core.Encode;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Models.Media;

[TestFixture]
public class MediaOutputRegistryTests
{
    [Test]
    public void GetRegisteredPlugins_ReturnsPluginsInRegistrationOrder()
    {
        var registry = new MediaOutputRegistry();
        var first = new FakeOutputPlugin("plugin.first", "First");
        var second = new FakeOutputPlugin("plugin.second", "Second");

        registry.Register("plugin.first", first);
        registry.Register("plugin.second", second);

        Assert.That(registry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { first, second }));
    }

    [Test]
    public void Register_SameIdentifier_ReplacesPluginAtSamePosition()
    {
        var registry = new MediaOutputRegistry();
        var first = new FakeOutputPlugin("plugin.first", "First");
        var second = new FakeOutputPlugin("plugin.second", "Second");
        var replacement = new FakeOutputPlugin("plugin.first", "Replacement");
        registry.Register("plugin.first", first);
        registry.Register("plugin.second", second);

        registry.Register("plugin.first", replacement);

        Assert.That(registry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { replacement, second }));
    }

    [Test]
    public void GetRegisteredPlugins_ReturnsSnapshotCopy()
    {
        var registry = new MediaOutputRegistry();
        var first = new FakeOutputPlugin("plugin.first", "First");
        var second = new FakeOutputPlugin("plugin.second", "Second");
        registry.Register("plugin.first", first);

        IReadOnlyList<IMediaOutputPlugin> snapshot = registry.GetRegisteredPlugins();
        registry.Register("plugin.second", second);

        Assert.That(snapshot, Is.EqualTo(new IMediaOutputPlugin[] { first }));
    }

    [Test]
    public void Unregister_RemovesOnlySpecifiedPlugin()
    {
        var registry = new MediaOutputRegistry();
        var first = new FakeOutputPlugin("plugin.first", "First");
        var second = new FakeOutputPlugin("plugin.second", "Second");
        registry.Register("plugin.first", first);
        registry.Register("plugin.second", second);

        registry.Unregister("plugin.first");

        Assert.That(registry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { second }));
    }

    [Test]
    public void Unregister_NotRegisteredPlugin_DoesNothing()
    {
        var registry = new MediaOutputRegistry();
        var plugin = new FakeOutputPlugin("plugin.first", "First");
        registry.Register("plugin.first", plugin);

        registry.Unregister("plugin.missing");

        Assert.That(registry.GetRegisteredPlugins(), Is.EqualTo(new IMediaOutputPlugin[] { plugin }));
    }

    [Test]
    public void Unregister_InvalidIdentifier_ThrowsArgumentException()
    {
        var registry = new MediaOutputRegistry();

        Assert.Throws<ArgumentException>(() => registry.Unregister("Plugin.Invalid"));
    }

    [Test]
    public void Register_InvalidIdentifier_ThrowsArgumentException()
    {
        var registry = new MediaOutputRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register("Plugin.Invalid", new FakeOutputPlugin("plugin.valid", "Valid")));
    }

    [Test]
    public void Clear_RemovesAllPlugins()
    {
        var registry = new MediaOutputRegistry();
        registry.Register("plugin.first", new FakeOutputPlugin("plugin.first", "First"));

        registry.Clear();

        Assert.That(registry.GetRegisteredPlugins(), Is.Empty);
    }

    private sealed class FakeOutputPlugin : IMediaOutputPlugin
    {
        public FakeOutputPlugin(string id, string name)
        {
            Identity = new PluginIdentity(id, name, "1.0.0");
        }

        public PluginIdentity Identity { get; }

        public string Name => Identity.Name;

        public string[] SupportedExtensions => ["*.mp4"];

        public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments => [];

        public IMediaOutputSettings CreateSettings() => throw new NotSupportedException();

        public Control? CreateSettingsView(IMediaOutputSettings settings) => throw new NotSupportedException();

        public IMediaOutputSession CreateSession(IMediaOutputSettings settings) => throw new NotSupportedException();

        public ValueTask InitializeAsync(Metasia.Editor.Abstractions.Hosting.IEditorHostContext hostContext, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }
    }
}

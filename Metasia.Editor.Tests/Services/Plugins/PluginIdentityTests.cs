using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Services.Plugins;

[TestFixture]
public class PluginIdentityTests
{
    [Test]
    public void 有効な値で構築できる()
    {
        var identity = new PluginIdentity("com.example.plugin", "Example", "1.2.3");

        Assert.That(identity.Identifier, Is.EqualTo("com.example.plugin"));
        Assert.That(identity.Name, Is.EqualTo("Example"));
        Assert.That(identity.Version, Is.EqualTo("1.2.3"));
    }

    [Test]
    public void 不正な識別子は例外()
    {
        Assert.Throws<ArgumentException>(() => new PluginIdentity("Plugin", "Example", "1.0.0"));
    }

    [Test]
    public void 不正なバージョンは例外()
    {
        Assert.Throws<ArgumentException>(() => new PluginIdentity("com.example.plugin", "Example", "preview"));
    }

    [Test]
    public void 空の名前は例外()
    {
        Assert.Throws<ArgumentException>(() => new PluginIdentity("com.example.plugin", " ", "1.0.0"));
    }
}

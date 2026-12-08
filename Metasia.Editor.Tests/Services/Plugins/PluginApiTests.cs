using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Services.Plugins;

[TestFixture]
public class PluginApiTests
{
    [TestCase(0, 1, 0, 1, true)]
    [TestCase(0, 1, 0, 2, false)]
    [TestCase(0, 1, 1, 0, false)]
    [TestCase(1, 0, 1, 0, true)]
    [TestCase(1, 2, 1, 1, true)]
    [TestCase(1, 2, 1, 3, false)]
    [TestCase(1, 2, 2, 0, false)]
    public void ホストとプラグインのAPI版から互換性を判定する(
        int hostMajor,
        int hostMinor,
        int pluginMajor,
        int pluginMinor,
        bool expected)
    {
        var host = new Version(hostMajor, hostMinor);
        var plugin = new Version(pluginMajor, pluginMinor);

        Assert.That(PluginApi.IsCompatible(host, plugin), Is.EqualTo(expected));
    }

    [Test]
    public void 現在のAPI版はプラグインアセンブリの版と一致する()
    {
        var assemblyVersion = typeof(IEditorPlugin).Assembly.GetName().Version;

        Assert.That(PluginApi.Current, Is.EqualTo(assemblyVersion));
    }
}

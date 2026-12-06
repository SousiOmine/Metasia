using Metasia.Editor.Plugin;

namespace Metasia.Editor.Tests.Services.Plugins;

[TestFixture]
public class PluginIdentifierRulesTests
{
    [TestCase("a", true)]
    [TestCase("com.example.plugin", true)]
    [TestCase("plugin-1", true)]
    [TestCase("a.b-c", true)]
    [TestCase("", false)]
    [TestCase("Plugin", false)]
    [TestCase("1plugin", false)]
    [TestCase("plugin:name", false)]
    [TestCase("plugin name", false)]
    [TestCase("プラグイン", false)]
    public void プラグイン識別子の規約を判定する(string value, bool expected)
    {
        Assert.That(PluginIdentifierRules.IsValidPluginIdentifier(value), Is.EqualTo(expected));
    }

    [TestCase("Clip", true)]
    [TestCase("my_clip", true)]
    [TestCase("clip.v2", true)]
    [TestCase("1clip", false)]
    [TestCase("clip:name", false)]
    [TestCase("clip name", false)]
    public void 型識別子の規約を判定する(string value, bool expected)
    {
        Assert.That(PluginIdentifierRules.IsValidTypeIdentifier(value), Is.EqualTo(expected));
    }

    [Test]
    public void 長すぎるプラグイン識別子は無効()
    {
        var value = new string('a', PluginIdentifierRules.MaxPluginIdentifierLength + 1);
        Assert.That(PluginIdentifierRules.IsValidPluginIdentifier(value), Is.False);
    }

    [Test]
    public void 長すぎる型識別子は無効()
    {
        var value = new string('A', PluginIdentifierRules.MaxTypeIdentifierLength + 1);
        Assert.That(PluginIdentifierRules.IsValidTypeIdentifier(value), Is.False);
    }
}

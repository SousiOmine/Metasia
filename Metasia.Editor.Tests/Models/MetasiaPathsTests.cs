using System.IO;
using Metasia.Editor.Models;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Models;

[TestFixture]
public class MetasiaPathsTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, true);
        }
    }

    [Test]
    public void EnsurePluginDataDirectory_CreatesDirectoryUnderPluginData()
    {
        string result = MetasiaPaths.EnsurePluginDataDirectory("plugin.sample", _tempDirectory);
        string expected = Path.Combine(_tempDirectory, "PluginData", "plugin.sample");

        Assert.That(result, Is.EqualTo(expected));
        Assert.That(Directory.Exists(result), Is.True);
    }

    [Test]
    public void EnsurePluginDataDirectory_SameIdentifier_ReturnsSameExistingDirectory()
    {
        string first = MetasiaPaths.EnsurePluginDataDirectory("plugin.sample", _tempDirectory);
        File.WriteAllText(Path.Combine(first, "settings.json"), "{}");

        string second = MetasiaPaths.EnsurePluginDataDirectory("plugin.sample", _tempDirectory);

        Assert.That(second, Is.EqualTo(first));
        Assert.That(File.Exists(Path.Combine(second, "settings.json")), Is.True);
    }

    [TestCase("Plugin.Upper")]
    [TestCase("../escape")]
    [TestCase("plugin/child")]
    [TestCase("plugin\\child")]
    [TestCase("")]
    public void EnsurePluginDataDirectory_InvalidIdentifier_ThrowsArgumentException(string identifier)
    {
        Assert.Throws<ArgumentException>(() => MetasiaPaths.EnsurePluginDataDirectory(identifier, _tempDirectory));
    }

    [Test]
    public void EnsurePluginDataDirectory_DoesNotCreateOutsidePluginData()
    {
        Assert.Throws<ArgumentException>(() => MetasiaPaths.EnsurePluginDataDirectory("..", _tempDirectory));
        Assert.That(Directory.Exists(Path.Combine(_tempDirectory, "PluginData")), Is.False);
    }
}

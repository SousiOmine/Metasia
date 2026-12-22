using System.Text.Json;
using Metasia.Editor.Models.Settings;

namespace Metasia.Editor.Tests.Models.Settings
{
    [TestFixture]
    public class PluginSettingsTests
    {
        [Test]
        public void EditorSettings_RoundTripsDisabledPlugins()
        {
            var settings = new EditorSettings();
            settings.Plugins.DisabledPlugins.Add("plugin.a");

            var json = JsonSerializer.Serialize(settings);
            var restored = JsonSerializer.Deserialize<EditorSettings>(json);

            Assert.That(json, Does.Contain("\"disabledPlugins\""));
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored!.Plugins.DisabledPlugins, Is.EqualTo(new[] { "plugin.a" }));
        }

        [Test]
        public void Deserialize_WithoutPluginsSection_UsesEmptyList()
        {
            var restored = JsonSerializer.Deserialize<EditorSettings>("{}");

            Assert.That(restored, Is.Not.Null);
            Assert.That(restored!.Plugins.DisabledPlugins, Is.Empty);
        }
    }
}

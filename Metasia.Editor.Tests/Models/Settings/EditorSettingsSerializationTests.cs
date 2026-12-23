using System.Text.Json;
using Metasia.Editor.Models.Settings;

namespace Metasia.Editor.Tests.Models.Settings
{
    [TestFixture]
    public class EditorSettingsSerializationTests
    {
        [Test]
        public void EditorSettings_RoundTripsLeftPanePanelOrder()
        {
            var settings = new EditorSettings();
            settings.Editor.LeftPanePanelOrder = ["builtin.project", "plugin:x"];

            var json = JsonSerializer.Serialize(settings);
            var restored = JsonSerializer.Deserialize<EditorSettings>(json);

            Assert.That(json, Does.Contain("\"leftPanePanelOrder\""));
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored!.Editor.LeftPanePanelOrder, Is.EqualTo(new[] { "builtin.project", "plugin:x" }));
        }

        [Test]
        public void Deserialize_WithoutEditorSection_UsesEmptyLeftPanePanelOrder()
        {
            var restored = JsonSerializer.Deserialize<EditorSettings>("{}");

            Assert.That(restored, Is.Not.Null);
            Assert.That(restored!.Editor.LeftPanePanelOrder, Is.Empty);
        }
    }
}

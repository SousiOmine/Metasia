using System.Linq;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Plugin;
using Metasia.Editor.ViewModels.Settings;
using ReactiveUI.Builder;

namespace Metasia.Editor.Tests.ViewModels.Settings
{
    [TestFixture]
    public class PluginSettingsViewModelTests
    {
        [SetUp]
        public void Setup()
        {
            RxAppBuilder.CreateReactiveUIBuilder()
                .WithCoreServices()
                .BuildApp();
        }

        [Test]
        public void Constructor_ReflectsDisabledPlugins()
        {
            var settings = new EditorSettings();
            settings.Plugins.DisabledPlugins.Add("plugin.b");
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());

            Assert.That(vm.Name, Is.EqualTo("プラグイン"));
            Assert.That(vm.HasPlugins, Is.True);
            Assert.That(vm.Plugins, Has.Count.EqualTo(2));
            Assert.That(vm.Plugins[0].DisplayLabel, Does.Contain("Plugin A"));
            Assert.That(vm.Plugins[0].IsEnabled, Is.True);
            Assert.That(vm.Plugins[1].IsEnabled, Is.False);
        }

        [Test]
        public void Constructor_WhenNoPlugins_HasPluginsIsFalse()
        {
            var vm = new PluginSettingsViewModel(new EditorSettings(), []);

            Assert.That(vm.Plugins, Is.Empty);
            Assert.That(vm.HasPlugins, Is.False);
        }

        [Test]
        public void DisablingPlugin_AddsIdentifierAndNotifiesSettingsEdited()
        {
            var settings = new EditorSettings();
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());
            var edited = false;
            vm.SettingsEdited += () => edited = true;

            vm.Plugins[0].IsEnabled = false;

            Assert.That(settings.Plugins.DisabledPlugins, Is.EqualTo(new[] { "plugin.a" }));
            Assert.That(edited, Is.True);
        }

        [Test]
        public void EnablingDisabledPlugin_RemovesIdentifierAndNotifiesSettingsEdited()
        {
            var settings = new EditorSettings();
            settings.Plugins.DisabledPlugins.Add("plugin.a");
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());
            var edited = false;
            vm.SettingsEdited += () => edited = true;

            vm.Plugins[0].IsEnabled = true;

            Assert.That(settings.Plugins.DisabledPlugins, Is.Empty);
            Assert.That(edited, Is.True);
        }

        [Test]
        public void ToggleTwice_DoesNotDuplicateIdentifier()
        {
            var settings = new EditorSettings();
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());

            vm.Plugins[1].IsEnabled = false;
            vm.Plugins[1].IsEnabled = false;
            Assert.That(settings.Plugins.DisabledPlugins, Is.EqualTo(new[] { "plugin.b" }));

            vm.Plugins[1].IsEnabled = true;
            vm.Plugins[1].IsEnabled = true;
            Assert.That(settings.Plugins.DisabledPlugins, Is.Empty);
        }

        [Test]
        public void EnablingPlugin_RemovesAllDuplicateDisabledEntries()
        {
            var settings = new EditorSettings();
            settings.Plugins.DisabledPlugins.AddRange(["plugin.a", "plugin.a"]);
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());

            vm.Plugins[0].IsEnabled = true;

            Assert.That(settings.Plugins.DisabledPlugins, Is.Empty);
        }

        [Test]
        public void Toggle_WhenPluginSettingsAreNull_CreatesSettings()
        {
            var settings = new EditorSettings();
            settings.Plugins = null!;
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());

            vm.Plugins[0].IsEnabled = false;

            Assert.That(settings.Plugins, Is.Not.Null);
            Assert.That(settings.Plugins.DisabledPlugins, Is.EqualTo(new[] { "plugin.a" }));
        }

        [Test]
        public void EnabledPluginList_IsSortedByName()
        {
            var vm = new PluginSettingsViewModel(new EditorSettings(),
            [
                new PluginIdentity("plugin.b", "Beta", "1.0.0"),
                new PluginIdentity("plugin.a", "Alpha", "1.0.0")
            ]);

            Assert.That(vm.Plugins.Select(x => x.DisplayLabel),
                Is.EqualTo(new[] { "Alpha (plugin.a)", "Beta (plugin.b)" }));
        }

        [Test]
        public void UpdateSettings_RebuildsItemsFromNewSettings()
        {
            var settings = new EditorSettings();
            settings.Plugins.DisabledPlugins.Add("plugin.a");
            var vm = new PluginSettingsViewModel(settings, CreateIdentities());

            var newSettings = new EditorSettings();
            vm.UpdateSettings(newSettings);

            Assert.That(vm.Plugins.All(x => x.IsEnabled), Is.True);

            vm.Plugins[1].IsEnabled = false;
            Assert.That(newSettings.Plugins.DisabledPlugins, Is.EqualTo(new[] { "plugin.b" }));
        }

        private static PluginIdentity[] CreateIdentities()
        {
            return
            [
                new PluginIdentity("plugin.a", "Plugin A", "1.0.0"),
                new PluginIdentity("plugin.b", "Plugin B", "2.0.0")
            ];
        }
    }
}

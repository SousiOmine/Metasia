using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Plugin;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Settings
{
    public class PluginSettingsViewModel : SettingsCategoryViewModel
    {
        private readonly IReadOnlyList<PluginIdentity> _detectedPlugins;

        public override string Name => "プラグイン";

        public ObservableCollection<PluginSettingItemViewModel> Plugins { get; } = [];

        public bool HasPlugins => Plugins.Count > 0;

        public PluginSettingsViewModel(EditorSettings settings, IReadOnlyList<PluginIdentity> detectedPlugins) : base(settings)
        {
            _detectedPlugins = detectedPlugins.ToArray();
            RebuildItems();
        }

        protected override void OnSettingsUpdated()
        {
            RebuildItems();
        }

        private void RebuildItems()
        {
            Plugins.Clear();
            var disabledPlugins = new HashSet<string>(
                _settings.Plugins?.DisabledPlugins ?? [],
                StringComparer.Ordinal);

            foreach (var identity in _detectedPlugins
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Identifier, StringComparer.Ordinal))
            {
                Plugins.Add(new PluginSettingItemViewModel(
                    identity,
                    !disabledPlugins.Contains(identity.Identifier),
                    SetPluginEnabled));
            }

            this.RaisePropertyChanged(nameof(HasPlugins));
        }

        private void SetPluginEnabled(PluginIdentity identity, bool enabled)
        {
            _settings.Plugins ??= new PluginSettings();
            var disabledPlugins = _settings.Plugins.DisabledPlugins ??= [];

            if (enabled)
            {
                if (disabledPlugins.RemoveAll(x => string.Equals(x, identity.Identifier, StringComparison.Ordinal)) > 0)
                {
                    NotifySettingsEdited();
                }
            }
            else if (!disabledPlugins.Contains(identity.Identifier))
            {
                disabledPlugins.Add(identity.Identifier);
                NotifySettingsEdited();
            }
        }
    }

    public sealed class PluginSettingItemViewModel : ViewModelBase
    {
        private readonly PluginIdentity _identity;
        private readonly Action<PluginIdentity, bool> _setEnabled;
        private bool _isEnabled;

        public PluginSettingItemViewModel(PluginIdentity identity, bool isEnabled, Action<PluginIdentity, bool> setEnabled)
        {
            _identity = identity;
            _isEnabled = isEnabled;
            _setEnabled = setEnabled;
        }

        public string DisplayLabel => $"{_identity.Name} ({_identity.Identifier})";

        public string Version => _identity.Version;

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_isEnabled == value)
                {
                    return;
                }

                this.RaiseAndSetIfChanged(ref _isEnabled, value);
                _setEnabled(_identity, value);
            }
        }
    }
}

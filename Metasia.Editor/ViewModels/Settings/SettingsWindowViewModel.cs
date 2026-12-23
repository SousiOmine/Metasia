using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Metasia.Editor.Models.Media;
using ReactiveUI;
using RxVoid = ReactiveUI.Primitives.RxVoid;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.ViewModels.Settings;
using Metasia.Editor.Services;
using Metasia.Editor.Services.PluginService;

namespace Metasia.Editor.ViewModels
{
    public class SettingsWindowViewModel : ViewModelBase
    {
        private readonly ISettingsService _settingsService;
        private readonly MediaAccessorRouter _mediaAccessorRouter;
        private readonly IFileDialogService _fileDialogService;
        private EditorSettings _workingSettings;
        private EditorSettings _lastAppliedSettings;

        public ObservableCollection<SettingsCategoryViewModel> Categories { get; } = new();

        private SettingsCategoryViewModel _selectedCategory;
        public SettingsCategoryViewModel SelectedCategory
        {
            get => _selectedCategory;
            set => this.RaiseAndSetIfChanged(ref _selectedCategory, value);
        }

        private bool _hasChanges;
        public bool HasChanges
        {
            get => _hasChanges;
            private set => this.RaiseAndSetIfChanged(ref _hasChanges, value);
        }

        public ReactiveCommand<RxVoid, RxVoid> ApplyCommand { get; }
        public ReactiveCommand<RxVoid, RxVoid> CancelCommand { get; }
        public ReactiveCommand<RxVoid, RxVoid> ResetToDefaultsCommand { get; }

        public SettingsWindowViewModel(ISettingsService settingsService, MediaAccessorRouter mediaAccessorRouter, IFileDialogService fileDialogService, IPluginService pluginService)
        {
            _settingsService = settingsService;
            _mediaAccessorRouter = mediaAccessorRouter;
            _fileDialogService = fileDialogService;
            _workingSettings = CloneSettings(_settingsService.CurrentSettings);
            _lastAppliedSettings = CloneSettings(_settingsService.CurrentSettings);

            Categories.Add(new GeneralSettingsViewModel(_workingSettings, _fileDialogService));
            Categories.Add(new EditorSettingsViewModel(_workingSettings, _mediaAccessorRouter));
            Categories.Add(new PluginSettingsViewModel(_workingSettings, pluginService.DetectedPlugins));

            foreach (var category in Categories)
            {
                category.SettingsEdited += OnSettingsEdited;
            }

            var canApplyOrCancel = this.WhenAnyValue(vm => vm.HasChanges);
            ApplyCommand = ReactiveCommand.CreateFromTask(ApplyAsync, canApplyOrCancel);
            CancelCommand = ReactiveCommand.Create(CancelChanges, canApplyOrCancel);
            ResetToDefaultsCommand = ReactiveCommand.Create(ResetToDefaults);

            SelectedCategory = Categories.FirstOrDefault();
        }

        private void OnSettingsEdited()
        {
            HasChanges = true;
        }

        private async Task ApplyAsync()
        {
            _settingsService.UpdateSettingsSilent(CloneSettings(_workingSettings));
            _lastAppliedSettings = CloneSettings(_workingSettings);
            HasChanges = false;
            await Task.CompletedTask;
        }

        private void CancelChanges()
        {
            SetWorkingSettings(CloneSettings(_lastAppliedSettings));
            HasChanges = false;
        }

        private void ResetToDefaults()
        {
            SetWorkingSettings(new EditorSettings());
            HasChanges = true;
        }

        private void SetWorkingSettings(EditorSettings settings)
        {
            _workingSettings = settings;
            foreach (var category in Categories)
            {
                category.UpdateSettings(_workingSettings);
            }
        }

        private static EditorSettings CloneSettings(EditorSettings settings)
        {
            var json = JsonSerializer.Serialize(settings);
            return JsonSerializer.Deserialize<EditorSettings>(json) ?? new EditorSettings();
        }

        /// <summary>
        /// 設定ウィンドウを開く前に、最新の設定から編集用の複製を作り直す。
        /// 開いている間に別の画面が設定を更新していても、古い複製で上書きしないようにする。
        /// </summary>
        public void ReloadFromCurrentSettings()
        {
            var current = CloneSettings(_settingsService.CurrentSettings);
            _lastAppliedSettings = CloneSettings(current);
            SetWorkingSettings(current);
            HasChanges = false;
        }

        public void NotifySettingsChangedIfNeeded()
        {
            _settingsService.NotifySettingsChanged();
        }
    }
}

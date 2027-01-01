using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using ReactiveUI;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Services.Projects;
using Metasia.Core.Objects;
using Metasia.Editor.Plugin;
using Avalonia.Controls;
using Metasia.Editor.ViewModels.Notifications;

namespace Metasia.Editor.ViewModels
{
    public class MenuViewModel : ViewModelBase
    {
        public ICommand LoadEditingProject { get; }
        public ICommand CreateNewProject { get; }
        public ICommand SaveEditingProject { get; }
        public ICommand OpenProjectSettings { get; }
        public ICommand OpenSettings { get; }

        public ICommand Undo { get; }
        public ICommand Redo { get; }

        public ICommand Copy { get; }
        public ICommand Paste { get; }
        public ICommand Cut { get; }

        public ICommand SetTimelineSelectionStart { get; }
        public ICommand SetTimelineSelectionEnd { get; }
        public ICommand ClearTimelineSelection { get; }
        public ICommand OpenOutput { get; }
        public ICommand OpenPluginList { get; }
        public ICommand OpenPluginFolder { get; }
        public ICommand OpenNotifications { get; }
        public ICommand OpenAbout { get; }
        public ICommand Exit { get; }

        public ObservableCollection<object> SettingsMenuItems { get; }

        private bool _canOpenProjectSettings;
        public bool CanOpenProjectSettings
        {
            get => _canOpenProjectSettings;
            private set => this.RaiseAndSetIfChanged(ref _canOpenProjectSettings, value);
        }

        public Interaction<NewProjectViewModel, (bool Result, Metasia.Core.Project.ProjectInfo ProjectInfo, Metasia.Core.Project.MetasiaProject? SelectedTemplate)> NewProjectInteraction { get; } = new();
        public Interaction<OutputViewModel, object> OutputInteraction { get; } = new();
        public Interaction<ProjectSettingsViewModel, bool> ProjectSettingsInteraction { get; } = new();
        public Interaction<Unit, Unit> OpenSettingsInteraction { get; } = new();
        public Interaction<PluginListViewModel, Unit> PluginListInteraction { get; } = new();
        public Interaction<IPluginSettingsProvider, Unit> OpenPluginSettingsInteraction { get; } = new();
        public Interaction<NotificationCenterViewModel, Unit> OpenNotificationsInteraction { get; } = new();
        public Interaction<Unit, Unit> AboutInteraction { get; } = new();
        public Interaction<Unit, Unit> ExitInteraction { get; } = new();
        public Interaction<ConfirmRequest, ConfirmDialogResult> ConfirmInteraction { get; } = new();

        private readonly IFileDialogService _fileDialogService;
        private readonly IProjectState _projectState;
        private readonly IPlaybackState _playbackState;
        private readonly INewProjectViewModelFactory _newProjectViewModelFactory;
        private readonly IEditingService _editingService;
        private readonly IOutputViewModelFactory _outputViewModelFactory;
        private readonly IProjectSettingsViewModelFactory _projectSettingsViewModelFactory;
        private readonly PlayerParentViewModel _playerParentViewModel;
        private readonly TimelineParentViewModel _timelineParentViewModel;
        private readonly IPluginService _pluginService;
        private readonly INotificationService _notificationService;
        private readonly IProjectLifecycleService _projectLifecycleService;
        private readonly ProjectUiWorkflow _projectUiWorkflow;
        private readonly ILogger<MenuViewModel> _logger;
        private readonly NotificationCenterViewModel _notificationCenterViewModel;

        public MenuViewModel(
            PlayerParentViewModel playerParentViewModel,
            TimelineParentViewModel timelineParentViewModel,
            IKeyBindingService keyBindingService,
            IFileDialogService fileDialogService,
            IPlaybackState playbackState,
            IProjectState projectState,
            IEditingService editingService,
            INewProjectViewModelFactory newProjectViewModelFactory,
            IOutputViewModelFactory outputViewModelFactory,
            IProjectSettingsViewModelFactory projectSettingsViewModelFactory,
            IPluginService pluginService,
            INotificationService notificationService,
            NotificationCenterViewModel notificationCenterViewModel,
            IProjectLifecycleService projectLifecycleService,
            ProjectUiWorkflow projectUiWorkflow,
            ILogger<MenuViewModel>? logger = null)
        {
            ArgumentNullException.ThrowIfNull(projectLifecycleService);
            ArgumentNullException.ThrowIfNull(projectUiWorkflow);
            _playerParentViewModel = playerParentViewModel;
            _timelineParentViewModel = timelineParentViewModel;
            _fileDialogService = fileDialogService;
            _projectState = projectState;
            _playbackState = playbackState;
            _newProjectViewModelFactory = newProjectViewModelFactory;
            _outputViewModelFactory = outputViewModelFactory;
            _projectSettingsViewModelFactory = projectSettingsViewModelFactory;
            _editingService = editingService;
            _pluginService = pluginService;
            _notificationService = notificationService;
            _notificationCenterViewModel = notificationCenterViewModel;
            _projectLifecycleService = projectLifecycleService;
            _projectUiWorkflow = projectUiWorkflow;
            _logger = logger ?? NullLogger<MenuViewModel>.Instance;

            CanOpenProjectSettings = _projectState.CurrentProject is not null && _projectState.CurrentProjectInfo is not null;
            _projectState.ProjectLoaded += UpdateCanOpenProjectSettings;
            _projectState.ProjectClosed += UpdateCanOpenProjectSettings;
            _projectState.ProjectSettingsChanged += UpdateCanOpenProjectSettings;

            LoadEditingProject = ReactiveCommand.CreateFromTask(LoadEditingProjectExecuteAsync);
            CreateNewProject = ReactiveCommand.CreateFromTask(CreateNewProjectExecuteAsync);
            SaveEditingProject = ReactiveCommand.CreateFromTask(SaveEditingProjectExecuteAsync);
            OpenProjectSettings = ReactiveCommand.CreateFromTask(
                OpenProjectSettingsExecuteAsync,
                this.WhenAnyValue(x => x.CanOpenProjectSettings));
            OpenSettings = ReactiveCommand.CreateFromTask(OpenSettingsExecuteAsync);
            SetTimelineSelectionStart = ReactiveCommand.Create(SetTimelineSelectionStartMethod);
            SetTimelineSelectionEnd = ReactiveCommand.Create(SetTimelineSelectionEndMethod);
            ClearTimelineSelection = ReactiveCommand.Create(ClearTimelineSelectionMethod);
            OpenOutput = ReactiveCommand.CreateFromTask(OpenOutputExecuteAsync);
            OpenPluginList = ReactiveCommand.CreateFromTask(OpenPluginListExecuteAsync);
            OpenPluginFolder = ReactiveCommand.Create(OpenPluginFolderExecute);
            OpenNotifications = ReactiveCommand.CreateFromTask(OpenNotificationsExecuteAsync);
            OpenAbout = ReactiveCommand.CreateFromTask(OpenAboutExecuteAsync);
            Exit = ReactiveCommand.CreateFromTask(ExitExecuteAsync);

            Undo = ReactiveCommand.Create(UndoExecute);
            Redo = ReactiveCommand.Create(RedoExecute);

            Copy = ReactiveCommand.Create(() => _timelineParentViewModel.Copy());
            Paste = ReactiveCommand.Create(() => _timelineParentViewModel.Paste());
            Cut = ReactiveCommand.Create(() => _timelineParentViewModel.Cut());

            SettingsMenuItems = new ObservableCollection<object>();
            LoadSettingsMenuItems();

            RegisterCommands(keyBindingService);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _projectState.ProjectLoaded -= UpdateCanOpenProjectSettings;
                _projectState.ProjectClosed -= UpdateCanOpenProjectSettings;
                _projectState.ProjectSettingsChanged -= UpdateCanOpenProjectSettings;
            }

            base.Dispose(disposing);
        }

        private void LoadSettingsMenuItems()
        {
            SettingsMenuItems.Add(new MenuItem
            {
                Header = "環境設定",
                Command = OpenSettings,
            });

            var settingsProviders = _pluginService.GetSettingsProviders().ToList();
            if (settingsProviders.Count == 0)
            {
                return;
            }

            SettingsMenuItems.Add(new Separator());

            foreach (var settingsProvider in settingsProviders)
            {
                var openPluginSettingsCommand = ReactiveCommand.CreateFromTask(() =>
                    OpenPluginSettingsAsync(settingsProvider));
                SettingsMenuItems.Add(new MenuItem
                {
                    Header = settingsProvider.SettingsDisplayName,
                    Command = openPluginSettingsCommand,
                });
            }
        }

        private async Task OpenPluginSettingsAsync(IPluginSettingsProvider settingsProvider)
        {
            await OpenPluginSettingsInteraction.Handle(settingsProvider);
        }

        private void RegisterCommands(IKeyBindingService keyBindingService)
        {
            if (keyBindingService is not null)
            {
                keyBindingService.RegisterCommand("Undo", Undo);
                keyBindingService.RegisterCommand("Redo", Redo);
                keyBindingService.RegisterCommand("LoadEditingProject", LoadEditingProject);
                keyBindingService.RegisterCommand("CreateNewProject", CreateNewProject);
                keyBindingService.RegisterCommand("SaveEditingProject", SaveEditingProject);
                keyBindingService.RegisterCommand("OpenSettings", OpenSettings);
                keyBindingService.RegisterCommand("Copy", Copy);
                keyBindingService.RegisterCommand("Paste", Paste);
                keyBindingService.RegisterCommand("Cut", Cut);
            }
        }

        private async Task CreateNewProjectExecuteAsync()
        {
            try
            {
                var (proceed, discardUnsavedChanges) = await _projectUiWorkflow.ConfirmReplaceCurrentProjectAsync(ConfirmAsync);
                if (!proceed)
                {
                    return;
                }

                var vm = _newProjectViewModelFactory.Create();
                var result = await NewProjectInteraction.Handle(vm);

                if (result.Result)
                {
                    var info = result.ProjectInfo;
                    await _projectLifecycleService.CreateNewProjectAsync(new NewProjectOptions
                    {
                        Width = (int)info.Size.Width,
                        Height = (int)info.Size.Height,
                        Framerate = info.Framerate,
                        AudioSamplingRate = info.AudioSamplingRate,
                        AudioChannelLayout = info.AudioChannelLayout,
                    }, discardUnsavedChanges);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "新しいプロジェクトを作成できませんでした。");
                _notificationService.ShowError(
                    "新規プロジェクト作成失敗",
                    $"新しいプロジェクトを作成できませんでした。\n{ex.Message}");
            }
        }

        private void UpdateCanOpenProjectSettings()
        {
            CanOpenProjectSettings = _projectState.CurrentProject is not null && _projectState.CurrentProjectInfo is not null;
        }

        private async Task OpenProjectSettingsExecuteAsync()
        {
            try
            {
                if (_projectState.CurrentProject is null || _projectState.CurrentProjectInfo is null)
                {
                    _notificationService.ShowWarning("プロジェクト設定", "プロジェクトが開かれていません。");
                    return;
                }

                var viewModel = _projectSettingsViewModelFactory.Create();
                await ProjectSettingsInteraction.Handle(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プロジェクト設定ウィンドウを開けませんでした。");
                _notificationService.ShowError(
                    "プロジェクト設定表示失敗",
                    $"プロジェクト設定ウィンドウを開けませんでした。\n{ex.Message}");
            }
        }

        private async Task OpenSettingsExecuteAsync()
        {
            await OpenSettingsInteraction.Handle(Unit.Default);
        }

        private async Task SaveEditingProjectExecuteAsync()
        {
            try
            {
                if (_projectState.CurrentProject is not null)
                {
                    await _projectUiWorkflow.SaveCurrentProjectAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プロジェクトを保存できませんでした。");
                _notificationService.ShowError(
                    "プロジェクト保存失敗",
                    $"プロジェクトの保存に失敗しました。\n{ex.Message}");
            }
        }

        private async Task LoadEditingProjectExecuteAsync()
        {
            try
            {
                var file = await _fileDialogService.OpenFileDialogAsync("プロジェクトを開く", new[] { "*.mtpj" });
                if (file is null) return;

                var warnings = await _projectUiWorkflow.OpenProjectAsync(file.Path.LocalPath, ConfirmAsync);
                if (warnings is null) return;

                if (warnings.Count > 0)
                {
                    _notificationService.ShowWarning(
                        "プロジェクト読込警告",
                        string.Join("\n", warnings));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プロジェクトを読み込めませんでした。");
                _notificationService.ShowError(
                    "プロジェクト読込失敗",
                    $"プロジェクトを開けませんでした。\n{ex.Message}");
            }
        }

        private async Task<ConfirmDialogResult> ConfirmAsync(ConfirmRequest request)
        {
            try
            {
                return await ConfirmInteraction.Handle(request);
            }
            catch (UnhandledInteractionException<ConfirmRequest, ConfirmDialogResult>)
            {
                // 確認ダイアログの表示先が接続されていない場合はキャンセルとして扱う
                return ConfirmDialogResult.Cancel;
            }
        }

        private void UndoExecute()
        {
            if (_playerParentViewModel.TargetPlayerViewModel is not null)
            {
                try
                {
                    _playerParentViewModel.TryUndo();
                }
                catch (System.Exception ex)
                {
                    _notificationService.ShowWarning("元に戻せませんでした", ex.Message);
                }
            }
        }

        private void RedoExecute()
        {
            if (_playerParentViewModel.TargetPlayerViewModel is not null)
            {
                try
                {
                    _playerParentViewModel.TryRedo();
                }
                catch (System.Exception ex)
                {
                    _notificationService.ShowWarning("やり直せませんでした", ex.Message);
                }
            }
        }

        private void SetTimelineSelectionStartMethod()
        {
            if (_projectState.CurrentTimeline is not null)
            {
                _editingService.Edit("選択範囲を変更", session =>
                    session.SetTimelineSelectionRange(_projectState.CurrentTimeline, _playbackState.CurrentFrame, _projectState.CurrentTimeline.SelectionEnd));
            }
        }

        private void SetTimelineSelectionEndMethod()
        {
            if (_projectState.CurrentTimeline is not null)
            {
                _editingService.Edit("選択範囲を変更", session =>
                    session.SetTimelineSelectionRange(_projectState.CurrentTimeline, _projectState.CurrentTimeline.SelectionStart, _playbackState.CurrentFrame));
            }
        }

        private void ClearTimelineSelectionMethod()
        {
            if (_projectState.CurrentTimeline is not null)
            {
                _editingService.Edit("選択範囲を変更", session =>
                    session.SetTimelineSelectionRange(_projectState.CurrentTimeline, 0, TimelineObject.MAX_LENGTH));
            }
        }

        private async Task OpenOutputExecuteAsync()
        {
            try
            {
                var vm = _outputViewModelFactory.Create();
                await OutputInteraction.Handle(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "出力ウィンドウを開けませんでした。");
                _notificationService.ShowError(
                    "出力ウィンドウ表示失敗",
                    $"出力ウィンドウを開けませんでした。\n{ex.Message}");
            }
        }

        private async Task OpenPluginListExecuteAsync()
        {
            try
            {
                var vm = new PluginListViewModel(_pluginService);
                await PluginListInteraction.Handle(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プラグイン一覧ウィンドウを開けませんでした。");
                _notificationService.ShowError(
                    "プラグイン一覧表示失敗",
                    $"プラグイン一覧を開けませんでした。\n{ex.Message}");
            }
        }

        private void OpenPluginFolderExecute()
        {
            try
            {
                MetasiaPaths.EnsureDirectoriesExist();
                Process.Start(new ProcessStartInfo
                {
                    FileName = MetasiaPaths.UserPluginsDirectory,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プラグインフォルダを開けませんでした。");
                _notificationService.ShowError(
                    "プラグインフォルダ表示失敗",
                    $"プラグインフォルダを開けませんでした。\n{ex.Message}");
            }
        }

        private async Task OpenNotificationsExecuteAsync()
        {
            try
            {
                await OpenNotificationsInteraction.Handle(_notificationCenterViewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "通知履歴ウィンドウを開けませんでした。");
                _notificationService.ShowError(
                    "通知履歴表示失敗",
                    $"通知履歴を開けませんでした。\n{ex.Message}");
            }
        }

        private async Task OpenAboutExecuteAsync()
        {
            try
            {
                await AboutInteraction.Handle(Unit.Default);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "バージョン情報ウィンドウを開けませんでした。");
                _notificationService.ShowError(
                    "バージョン情報表示失敗",
                    $"バージョン情報を開けませんでした。\n{ex.Message}");
            }
        }

        private async Task ExitExecuteAsync()
        {
            await ExitInteraction.Handle(Unit.Default);
        }
    }
}

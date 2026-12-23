using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Reactive;
using System.Reactive.Disposables;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Logging;
using Metasia.Editor.Services;
using Metasia.Editor.ViewModels;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Views.Dialogs;
using Metasia.Editor.Views.Settings;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Views
{
    public partial class MenuView : UserControl
    {
        private MenuViewModel? _viewModel => DataContext as MenuViewModel;
        private IDisposable? _newProjectHandlerDisposable;
        private IDisposable? _outputHandlerDisposable;
        private IDisposable? _projectSettingsHandlerDisposable;
        private OutputWindow? _outputWindow;
        private NotificationHistoryWindow? _notificationHistoryWindow;
        private IDisposable? _openSettingsHandlerDisposable;
        private IDisposable? _pluginListHandlerDisposable;
        private IDisposable? _openPluginSettingsHandlerDisposable;
        private IDisposable? _openNotificationsHandlerDisposable;
        private IDisposable? _aboutHandlerDisposable;
        private IDisposable? _confirmHandlerDisposable;

        public MenuView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object? sender, EventArgs args)
        {
            _newProjectHandlerDisposable?.Dispose();
            _openSettingsHandlerDisposable?.Dispose();
            _outputHandlerDisposable?.Dispose();
            _projectSettingsHandlerDisposable?.Dispose();
            _pluginListHandlerDisposable?.Dispose();
            _openPluginSettingsHandlerDisposable?.Dispose();
            _aboutHandlerDisposable?.Dispose();
            _openNotificationsHandlerDisposable?.Dispose();
            _confirmHandlerDisposable?.Dispose();
            _newProjectHandlerDisposable = null;
            _outputHandlerDisposable = null;
            _projectSettingsHandlerDisposable = null;
            _outputWindow?.Close();
            _outputWindow = null;
            _notificationHistoryWindow?.Close();
            _notificationHistoryWindow = null;
            _openSettingsHandlerDisposable = null;
            _pluginListHandlerDisposable = null;
            _openPluginSettingsHandlerDisposable = null;
            _aboutHandlerDisposable = null;
            _openNotificationsHandlerDisposable = null;
            _confirmHandlerDisposable = null;

            if (_viewModel is not { } viewModel)
            {
                return;
            }

            _newProjectHandlerDisposable = viewModel.NewProjectInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    var dialog = new NewProjectDialog()
                    {
                        DataContext = interaction.Input
                    };
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        var result = await dialog.ShowDialog<(bool, Metasia.Core.Project.ProjectInfo, Metasia.Core.Project.MetasiaProject?)>(window);
                        interaction.SetOutput(result);
                    }
                    else
                    {
                        interaction.SetOutput((false, null, null));
                    }
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "新しいプロジェクトの処理に失敗しました。");
                    NotifyError("新規プロジェクトダイアログ失敗", $"新規プロジェクトダイアログの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput((false, null, null));
                }
            });

            _outputHandlerDisposable = viewModel.OutputInteraction.RegisterHandler(interaction =>
            {
                try
                {
                    if (_outputWindow is null)
                    {
                        var outputWindow = new OutputWindow()
                        {
                            DataContext = interaction.Input
                        };
                        _outputWindow = outputWindow;

                        if (TopLevel.GetTopLevel(this) is Window window)
                        {
                            outputWindow.Show(window);
                            outputWindow.Closed += (s, e) =>
                            {
                                (outputWindow.DataContext as OutputViewModel)?.Dispose();
                                if (ReferenceEquals(_outputWindow, outputWindow))
                                {
                                    _outputWindow = null;
                                }
                            };
                        }
                        else
                        {
                            outputWindow.Close();
                            (outputWindow.DataContext as OutputViewModel)?.Dispose();
                            _outputWindow = null;
                        }
                    }
                    else
                    {
                        _outputWindow.Activate();
                    }
                    interaction.SetOutput(null);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "出力の処理に失敗しました。");
                    NotifyError("出力ウィンドウ失敗", $"出力ウィンドウの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(null);
                }
            });

            _projectSettingsHandlerDisposable = viewModel.ProjectSettingsInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    var dialog = new ProjectSettingsDialog()
                    {
                        DataContext = interaction.Input
                    };
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        var result = await dialog.ShowDialog<bool>(window);
                        interaction.SetOutput(result);
                    }
                    else
                    {
                        interaction.SetOutput(false);
                    }
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "プロジェクト設定の処理に失敗しました。");
                    NotifyError("プロジェクト設定ダイアログ失敗", $"プロジェクト設定ダイアログの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(false);
                }
            });

            _openSettingsHandlerDisposable = viewModel.OpenSettingsInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    var serviceProvider = App.Current?.Services;
                    if (serviceProvider is not null && TopLevel.GetTopLevel(this) is Window window)
                    {
                        var settingsViewModel = serviceProvider.GetRequiredService<SettingsWindowViewModel>();
                        settingsViewModel.ReloadFromCurrentSettings();
                        var settingsWindow = new SettingsWindow()
                        {
                            DataContext = settingsViewModel
                        };
                        await settingsWindow.ShowDialog(window);
                        settingsViewModel.NotifySettingsChangedIfNeeded();
                    }
                    interaction.SetOutput(Unit.Default);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "設定を開く処理に失敗しました。");
                    NotifyError("設定ウィンドウ失敗", $"設定ウィンドウの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(Unit.Default);
                }
            });

            _pluginListHandlerDisposable = viewModel.PluginListInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        var pluginListWindow = new PluginListWindow()
                        {
                            DataContext = interaction.Input
                        };
                        await pluginListWindow.ShowDialog(window);
                    }
                    interaction.SetOutput(Unit.Default);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "プラグイン一覧の処理に失敗しました。");
                    NotifyError("プラグイン一覧失敗", $"プラグイン一覧の表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(Unit.Default);
                }
            });

            _openPluginSettingsHandlerDisposable = viewModel.OpenPluginSettingsInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        var settingsWindow = interaction.Input.CreateSettingsWindow();
                        await settingsWindow.ShowDialog(window);
                    }
                    interaction.SetOutput(Unit.Default);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "プラグイン設定の処理に失敗しました。");
                    NotifyError("プラグイン設定失敗", $"プラグイン設定画面の表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(Unit.Default);
                }
            });

            _aboutHandlerDisposable = viewModel.AboutInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        var aboutWindow = new AboutWindow()
                        {
                            DataContext = new AboutViewModel()
                        };
                        await aboutWindow.ShowDialog(window);
                    }
                    interaction.SetOutput(Unit.Default);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "バージョン情報の処理に失敗しました。");
                    NotifyError("バージョン情報失敗", $"バージョン情報の表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(Unit.Default);
                }
            });

            _confirmHandlerDisposable = viewModel.ConfirmInteraction.RegisterHandler(async interaction =>
            {
                try
                {
                    if (TopLevel.GetTopLevel(this) is Window window)
                    {
                        interaction.SetOutput(await ConfirmDialog.ShowAsync(window, interaction.Input));
                    }
                    else
                    {
                        interaction.SetOutput(ConfirmDialogResult.Cancel);
                    }
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "確認ダイアログの表示に失敗しました。");
                    NotifyError("確認ダイアログ失敗", $"確認ダイアログの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(ConfirmDialogResult.Cancel);
                }
            });

            _openNotificationsHandlerDisposable = viewModel.OpenNotificationsInteraction.RegisterHandler(interaction =>
            {
                try
                {
                    if (_notificationHistoryWindow is null)
                    {
                        _notificationHistoryWindow = new NotificationHistoryWindow
                        {
                            DataContext = interaction.Input
                        };

                        if (TopLevel.GetTopLevel(this) is Window window)
                        {
                            _notificationHistoryWindow.Show(window);
                            _notificationHistoryWindow.Closed += (_, _) => _notificationHistoryWindow = null;
                        }
                        else
                        {
                            _notificationHistoryWindow.Close();
                            _notificationHistoryWindow = null;
                        }
                    }
                    else
                    {
                        _notificationHistoryWindow.Activate();
                    }

                    interaction.SetOutput(Unit.Default);
                }
                catch (Exception ex)
                {
                    AppLogging.For<MenuView>().LogError(ex, "通知履歴の処理に失敗しました。");
                    NotifyError("通知履歴ウィンドウ失敗", $"通知履歴ウィンドウの表示に失敗しました。\n{ex.Message}");
                    interaction.SetOutput(Unit.Default);
                }
            });
        }

        private static void NotifyError(string title, string message)
        {
            var notificationService = App.Current?.Services?.GetService(typeof(INotificationService)) as INotificationService;
            notificationService?.ShowError(title, message);
        }

        protected override void OnUnloaded(Avalonia.Interactivity.RoutedEventArgs e)
        {
            _newProjectHandlerDisposable?.Dispose();
            _openSettingsHandlerDisposable?.Dispose();
            _outputHandlerDisposable?.Dispose();
            _projectSettingsHandlerDisposable?.Dispose();
            _pluginListHandlerDisposable?.Dispose();
            _openPluginSettingsHandlerDisposable?.Dispose();
            _openNotificationsHandlerDisposable?.Dispose();
            _aboutHandlerDisposable?.Dispose();
            _confirmHandlerDisposable?.Dispose();
            _newProjectHandlerDisposable = null;
            _outputHandlerDisposable = null;
            _projectSettingsHandlerDisposable = null;
            _outputWindow?.Close();
            _outputWindow = null;
            _notificationHistoryWindow?.Close();
            _notificationHistoryWindow = null;
            _openSettingsHandlerDisposable = null;
            _pluginListHandlerDisposable = null;
            _openPluginSettingsHandlerDisposable = null;
            _openNotificationsHandlerDisposable = null;
            _aboutHandlerDisposable = null;
            _confirmHandlerDisposable = null;

            DataContextChanged -= OnDataContextChanged;

            base.OnUnloaded(e);
        }
    }
}

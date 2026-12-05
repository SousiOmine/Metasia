using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;


using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects;
using Metasia.Core.Xml;
using Metasia.Editor.Models;
using Metasia.Editor.Models.DragDrop;
using Metasia.Editor.Models.DragDrop.Handlers;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Audio;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.Services.Logging;
using Metasia.Editor.Services.Rendering;
using Metasia.Editor.ViewModels;
using Metasia.Core.Render;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.ViewModels.Inspector;
using Metasia.Editor.ViewModels.Inspector.Properties;
using Metasia.Editor.ViewModels.Inspector.Properties.Components;
using Metasia.Editor.ViewModels.Notifications;
using Metasia.Editor.ViewModels.Settings;
using Metasia.Editor.ViewModels.Timeline;
using Metasia.Editor.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Metasia.Editor
{
    public partial class App : Application
    {
        public new static App? Current => Application.Current as App;

        /// <summary>
        /// DIコンテナのサービスプロバイダ
        /// </summary>
        public IServiceProvider? Services { get; private set; }

        private MainWindow? _mainWindow;
        private Window? _splashScreen;
        private ISettingsService? _settingsService;
        private string? _startupFilePath;

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                _splashScreen = new SplashScreen();
                desktop.MainWindow = _splashScreen;
                _splashScreen.Show();

                // アプリケーション終了時の処理を登録
                desktop.ShutdownRequested += OnShutdownRequested;

                // UIスレッドの未処理例外を記録する
                Dispatcher.UIThread.UnhandledException += OnUiThreadUnhandledException;

                // コマンドライン引数から .mtpj ファイルパスを取得
                if (desktop.Args is { Length: > 0 })
                {
                    var filePath = desktop.Args[0];
                    if (File.Exists(filePath) &&
                        Path.GetExtension(filePath).Equals(".mtpj", StringComparison.OrdinalIgnoreCase))
                    {
                        _startupFilePath = filePath;
                    }
                }

                LoadBeforeApplicationStartAsync().ContinueWith(_ =>
                {
                    Dispatcher.UIThread.Post(() => CompleteApplicationStart());
                });

            }

            base.OnFrameworkInitializationCompleted();
        }

        private async Task LoadBeforeApplicationStartAsync()
        {
            _mainWindow = new MainWindow();
            var services = new ServiceCollection();

            // TypeRegistryを作成し、Coreの型を登録
            var typeRegistry = new TypeRegistry();
            typeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
            typeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IInterpolationLogic).Assembly);

            services.AddSingleton<TypeRegistry>(typeRegistry);

            services.AddSingleton<IFileDialogService>(new FileDialogService(_mainWindow));
            services.AddSingleton<IKeyBindingService, KeyBindingService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<IAutoSaveService, AutoSaveService>();
            services.AddSingleton<SettingsWindowViewModel>();

            services.AddSingleton<IEditCommandManager, EditCommandManager>();
            services.AddSingleton<IAudioService>(_ =>
            {
                try
                {
                    return new MiniaudioService();
                }
                catch (Exception ex)
                {
                    AppLog.Error("Audio", "MiniaudioServiceの初期化に失敗したため、音声出力なしで起動します。", ex);
                    return new NullAudioService();
                }
            });

            services.AddSingleton<IProjectState, ProjectState>();
            services.AddSingleton<ISelectionState, SelectionState>();
            services.AddSingleton<IPlaybackState, PlaybackState>();
            services.AddSingleton<TimelineViewStateStore>();
            services.AddSingleton<IProjectTimelineViewStateRepository, ProjectTimelineViewStateRepository>();
            services.AddSingleton<ITimelineViewStateStore, PersistentTimelineViewStateStore>();
            services.AddSingleton<IClipColorProvider, DefaultClipColorProvider>();
            services.AddSingleton<IClipboardService, ClipboardService>();

            services.AddSingleton<MediaAccessorRouter>();
            services.AddSingleton<IPluginService, PluginService>();
            services.AddSingleton<IFontCatalogService, FontCatalogService>();
            services.AddSingleton<IAudioPlaybackService, AudioPlaybackService>();
            services.AddSingleton<IEncodeService, EncodeService>();
            services.AddSingleton<INotificationService, NotificationService>();
            services.AddSingleton<NotificationCenterViewModel>();

            services.AddSingleton<IRenderSurfaceFactory>(_ => CreateRenderSurfaceFactory());

            services.AddSingleton<IDropHandlerRegistry, DropHandlerRegistry>();
            services.AddSingleton<IDropHandler, ClipsMoveDropHandler>();
            services.AddSingleton<IDropHandler, ExternalFileDropHandler>();
            services.AddSingleton<IDropHandler, ProjectFileDropHandler>();
            services.AddSingleton<IDropHandler, ClipTemplateDropHandler>();

            services.AddTransient<IPlayerViewModelFactory, PlayerViewModelFactory>();
            services.AddTransient<ITimelineViewModelFactory, TimelineViewModelFactory>();
            services.AddTransient<ILayerButtonViewModelFactory, LayerButtonViewModelFactory>();
            services.AddTransient<ILayerCanvasViewModelFactory, LayerCanvasViewModelFactory>();
            services.AddTransient<IClipViewModelFactory, ClipViewModelFactory>();
            services.AddTransient<IPropertyRouterViewModelFactory, PropertyRouterViewModelFactory>();
            services.AddTransient<IClipSettingPaneViewModelFactory, ClipSettingPaneViewModelFactory>();
            services.AddTransient<IAudioEffectsViewModelFactory, AudioEffectsViewModelFactory>();
            services.AddTransient<IVisualEffectsViewModelFactory, VisualEffectsViewModelFactory>();
            services.AddTransient<IMetaNumberParamPropertyViewModelFactory, MetaNumberParamPropertyViewModelFactory>();
            services.AddTransient<IInterpolationLogicMenuItemViewModelFactory, InterpolationLogicMenuItemViewModelFactory>();
            services.AddTransient<IMetaNumberCoordPointViewModelFactory, MetaNumberCoordPointViewModelFactory>();
            services.AddTransient<IMediaPathPropertyViewModelFactory, MediaPathPropertyViewModelFactory>();
            services.AddTransient<IStringPropertyViewModelFactory, StringPropertyViewModelFactory>();
            services.AddTransient<IMetaDoubleParamPropertyViewModelFactory, MetaDoubleParamPropertyViewModelFactory>();
            services.AddTransient<IMetaEnumParamPropertyViewModelFactory, MetaEnumParamPropertyViewModelFactory>();
            services.AddTransient<IMetaFontParamPropertyViewModelFactory, MetaFontParamPropertyViewModelFactory>();
            services.AddTransient<IColorPropertyViewModelFactory, ColorPropertyViewModelFactory>();
            services.AddTransient<ILayerTargetPropertyViewModelFactory, LayerTargetPropertyViewModelFactory>();
            services.AddTransient<IBlendModeParamPropertyViewModelFactory, BlendModeParamPropertyViewModelFactory>();
            services.AddTransient<IBoolPropertyViewModelFactory, BoolPropertyViewModelFactory>();
            services.AddTransient<IIntParamPropertyViewModelFactory, IntParamPropertyViewModelFactory>();
            services.AddTransient<INewProjectViewModelFactory, NewProjectViewModelFactory>();
            services.AddTransient<IProjectSettingsViewModelFactory, ProjectSettingsViewModelFactory>();
            services.AddTransient<IOutputViewModelFactory, OutputViewModelFactory>();
            services.AddTransient<INewObjectSelectViewModelFactory, NewObjectSelectViewModelFactory>();


            services.AddTransient<MainWindowViewModel>();
            services.AddSingleton<MenuViewModel>();
            services.AddSingleton<PlayerParentViewModel>();
            services.AddSingleton<TimelineParentViewModel>();
            services.AddSingleton<InspectorViewModel>();
            services.AddSingleton<ToolsViewModel>();
            Services = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

            try
            {
                _settingsService = Services.GetRequiredService<ISettingsService>();
                await _settingsService.LoadAsync();
                ApplyTheme(_settingsService.CurrentSettings.General.Theme);
                _settingsService.SettingsChanged += OnSettingsChanged;
            }
            catch (Exception ex)
            {
                AppLog.Warn("Settings", "設定の読み込みに失敗したため、既定の設定を使用します。", ex);
            }

            try
            {
                Services.GetRequiredService<IAutoSaveService>().Start();
            }
            catch (Exception ex)
            {
                AppLog.Error("AutoSave", "自動保存を開始できませんでした。", ex);
            }
            // プラグインを読み込み（PluginService内でTypeRegistryにプラグイン型を登録）
            await Services.GetRequiredService<IPluginService>().LoadPluginsAsync();

            // プラグイン型を含めてSerializerを初期化
            MetasiaObjectXmlSerializer.Initialize(typeRegistry);

            await Task.Delay(1000);

        }

        private void CompleteApplicationStart()
        {
            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;


            _mainWindow!.DataContext = Services.GetRequiredService<MainWindowViewModel>();
            desktop.MainWindow = _mainWindow;

            _mainWindow!.Show();

            _splashScreen!.Close();

            if (_startupFilePath is not null)
            {
                try
                {
                    var warnings = new List<string>();
                    var project = ProjectSaveLoadManager.Load(_startupFilePath, warnings);
                    project.ProjectFilePath = _startupFilePath;
                    Services.GetRequiredService<IProjectState>().LoadProjectAsync(project);
                    AppLog.Info("Project", $"プロジェクトを読み込みました: {_startupFilePath}");

                    if (warnings.Count > 0)
                    {
                        Services.GetRequiredService<INotificationService>().ShowWarning(
                            "プロジェクト読込警告",
                            string.Join("\n", warnings));
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error("Project", $"プロジェクトを読み込めませんでした: {_startupFilePath}", ex);
                }
            }
        }

        private void OnSettingsChanged()
        {
            if (_settingsService is null) return;
            ApplyTheme(_settingsService.CurrentSettings.General.Theme);
        }

        private void OnUiThreadUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLog.Error("UI", "UIスレッドで未処理の例外が発生しました。", e.Exception);
        }

        private void ApplyTheme(string theme)
        {
            RequestedThemeVariant = theme switch
            {
                "dark" => ThemeVariant.Dark,
                "light" => ThemeVariant.Light,
                _ => ThemeVariant.Default
            };
        }

        private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
        {
            AppLog.Info("Shutdown", "アプリケーションを終了します。");

            // ServiceProviderを破棄
            if (Services is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private static IRenderSurfaceFactory CreateRenderSurfaceFactory()
        {
            IRenderSurfaceFactory factory;

            if (OperatingSystem.IsLinux())
            {
                factory = new FallbackRenderSurfaceFactory(
                    new VulkanRenderSurfaceFactory(),
                    new NullRenderSurfaceFactory());
            }
            else if (OperatingSystem.IsWindows())
            {
                // IRenderSurfaceFactory d3d12Factory = new D3D12RenderSurfaceFactory();
                // if (d3d12Factory.IsGpuAvailable)
                // {
                //     return d3d12Factory;
                // }

                // d3d12Factory.Dispose();
                factory = new FallbackRenderSurfaceFactory(
                    new VulkanRenderSurfaceFactory(),
                    new NullRenderSurfaceFactory());
            }
            else
            {
                factory = new NullRenderSurfaceFactory();
            }

            AppLog.Info("Render", $"レンダーバックエンド: {factory.GetType().Name}");
            return factory;
        }
    }
}

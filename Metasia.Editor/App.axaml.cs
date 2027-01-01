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
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Audio;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Abstractions.Types;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Properties;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.Services.Timelines;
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
using Metasia.Editor.Views.Dialogs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Metasia.Core.Logging;

namespace Metasia.Editor
{
    public partial class App : Application
    {
        public new static App? Current => Application.Current as App;

        /// <summary>
        /// DIコンテナのサービスプロバイダ
        /// </summary>
        public IServiceProvider? Services { get; internal set; }

        private MainWindow? _mainWindow;
        private ToolsViewModel? _toolsViewModel;
        private Window? _splashScreen;
        private ISettingsService? _settingsService;
        private ILogger<App>? _logger;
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

            var logWriter = AppLog.Writer;
            var providerWriter = logWriter;
            if (providerWriter is null)
            {
                try
                {
                    providerWriter = new FileLogWriter(MetasiaPaths.LogsDirectory);
                    AppLog.AttachWriter(providerWriter);
                }
                catch (Exception ex)
                {
                    AppLog.Error("Startup", "ログファイルを初期化できませんでした。", ex);
                }
            }

            ILoggerProvider? logProvider = providerWriter is not null
                ? new FileLoggerProvider(providerWriter)
                : null;
            var services = CreateServices(_mainWindow, logProvider);

            Services = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

            var loggerFactory = Services.GetRequiredService<ILoggerFactory>();
            AppLogging.Initialize(loggerFactory);
            CoreLog.Initialize(loggerFactory);
            _logger = Services.GetRequiredService<ILogger<App>>();

            try
            {
                _settingsService = Services.GetRequiredService<ISettingsService>();
                await _settingsService.LoadAsync();
                ApplyTheme(_settingsService.CurrentSettings.General.Theme);
                _settingsService.SettingsChanged += OnSettingsChanged;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "設定の読み込みに失敗したため、既定の設定を使用します。");
            }

            try
            {
                Services.GetRequiredService<IAutoSaveService>().Start();
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "自動保存を開始できませんでした。");
            }
            // プラグインを読み込み（PluginService内でTypeRegistryにプラグイン型を登録）
            await Services.GetRequiredService<IPluginService>().LoadPluginsAsync();

            // プラグイン型を含めてSerializerを初期化
            MetasiaObjectXmlSerializer.Initialize(Services.GetRequiredService<TypeRegistry>());
        }

        /// <summary>
        /// エディタのサービスを登録する。ウィンドウとログ出力先は呼び出し側が用意する。
        /// ヘッドレステストからも同じ登録内容を使えるようinternalで公開している。
        /// </summary>
        internal static ServiceCollection CreateServices(Window mainWindow, ILoggerProvider? logProvider)
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.SetMinimumLevel(LogLevel.Information);
                if (logProvider is not null)
                {
                    builder.AddProvider(logProvider);
                }
            });

            // TypeRegistryを作成し、Coreの型を登録
            var typeRegistry = new TypeRegistry();
            typeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
            typeRegistry.RegisterAssemblyTypes("metasia/core", typeof(IInterpolationLogic).Assembly);

            services.AddSingleton<TypeRegistry>(typeRegistry);
            services.AddSingleton<ITypeCatalog, TypeCatalogService>();

            services.AddSingleton<IFileDialogService>(new FileDialogService(mainWindow));
            services.AddSingleton<IKeyBindingService, KeyBindingService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<IAutoSaveService, AutoSaveService>();
            services.AddSingleton<SettingsWindowViewModel>();

            services.AddSingleton<IEditingService>(sp => new EditingService(
                new EditCommandManager(sp.GetRequiredService<IProjectState>()),
                sp.GetRequiredService<IProjectState>(),
                sp.GetRequiredService<TypeRegistry>()));
            services.AddSingleton<IAudioService>(sp =>
            {
                try
                {
                    return new MiniaudioService(sp.GetRequiredService<ILogger<MiniaudioService>>());
                }
                catch (Exception ex)
                {
                    sp.GetRequiredService<ILogger<App>>().LogError(ex, "MiniaudioServiceの初期化に失敗したため、音声出力なしで起動します。");
                    return new NullAudioService();
                }
            });

            services.AddSingleton<IProjectState, ProjectState>();
            services.AddSingleton<IProjectService, ProjectService>();
            services.AddSingleton<ProjectLifecycleService>();
            services.AddSingleton<IProjectLifecycleService>(sp => sp.GetRequiredService<ProjectLifecycleService>());
            services.AddSingleton<IProjectSnapshotService>(sp => sp.GetRequiredService<ProjectLifecycleService>());
            services.AddSingleton<ProjectUiWorkflow>();
            services.AddSingleton<ITimelineService, TimelineService>();
            services.AddSingleton<IPropertyService, PropertyService>();
            services.AddSingleton<ISelectionState, SelectionState>();
            services.AddSingleton<IPlaybackState, PlaybackState>();
            services.AddSingleton<TimelineViewStateStore>();
            services.AddSingleton<IProjectTimelineViewStateRepository, ProjectTimelineViewStateRepository>();
            services.AddSingleton<ITimelineViewStateStore, PersistentTimelineViewStateStore>();
            services.AddSingleton<IClipColorProvider, DefaultClipColorProvider>();
            services.AddSingleton<IClipboardService, ClipboardService>();

            services.AddSingleton<MediaAccessorRouter>();
            services.AddSingleton<MediaOutputRegistry>();
            services.AddSingleton<IPluginService, PluginService>();
            services.AddSingleton<IFontCatalogService, FontCatalogService>();
            services.AddSingleton<IAudioPlaybackService, AudioPlaybackService>();
            services.AddSingleton<IEncodeService, EncodeService>();
            services.AddSingleton<INotificationService, NotificationService>();
            services.AddSingleton<NotificationCenterViewModel>();

            services.AddSingleton<IRenderSurfaceFactory>(sp => CreateRenderSurfaceFactory(sp));
            services.AddSingleton<IRenderService>(sp => new RenderService(
                sp.GetRequiredService<IProjectState>(),
                sp.GetRequiredService<MediaAccessorRouter>(),
                sp.GetRequiredService<MediaAccessorRouter>(),
                sp.GetRequiredService<IRenderSurfaceFactory>()));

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
            return services;
        }

        private void CompleteApplicationStart()
        {
            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;


            _mainWindow!.DataContext = Services.GetRequiredService<MainWindowViewModel>();
            _toolsViewModel = Services.GetRequiredService<ToolsViewModel>();
            desktop.MainWindow = _mainWindow;

            _mainWindow!.Show();

            _splashScreen!.Close();

            if (_startupFilePath is not null)
            {
                _ = OpenStartupProjectAsync(_startupFilePath);
            }
        }

        private async Task OpenStartupProjectAsync(string filePath)
        {
            try
            {
                if (Services is null || _mainWindow is null)
                {
                    return;
                }

                var workflow = Services.GetRequiredService<ProjectUiWorkflow>();
                var warnings = await workflow.OpenProjectAsync(filePath, ShowConfirmDialogAsync);
                if (warnings is null)
                {
                    return;
                }

                _logger?.LogInformation("プロジェクトを読み込みました: {ProjectPath}", filePath);

                if (warnings.Count > 0)
                {
                    Services.GetRequiredService<INotificationService>().ShowWarning(
                        "プロジェクト読込警告",
                        string.Join("\n", warnings));
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "プロジェクトを読み込めませんでした: {ProjectPath}", filePath);
                Services?.GetService<INotificationService>()?.ShowError(
                    "プロジェクト読込失敗",
                    $"プロジェクトを開けませんでした。\n{ex.Message}");
            }
        }

        private Task<ConfirmDialogResult> ShowConfirmDialogAsync(ConfirmRequest request)
        {
            if (_mainWindow is null)
            {
                return Task.FromResult(ConfirmDialogResult.Cancel);
            }

            return ConfirmDialog.ShowAsync(_mainWindow, request);
        }

        private void OnSettingsChanged()
        {
            if (_settingsService is null) return;
            ApplyTheme(_settingsService.CurrentSettings.General.Theme);
        }

        private void OnUiThreadUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _logger?.LogError(e.Exception, "UIスレッドで未処理の例外が発生しました。");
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

            // パネルのControlはUIスレッドで破棄する必要があるため、コンテナを破棄する前にここで破棄する。
            // 起動完了前に終了要求が来た場合は_toolsViewModelがnullなので、生成せずに何もしない
            if (_toolsViewModel is not null)
            {
                try
                {
                    _toolsViewModel.Dispose();
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "ツールパネルを破棄できませんでした。");
                }
                finally
                {
                    _toolsViewModel = null;
                }
            }

            // ServiceProviderを破棄
            if (Services is IAsyncDisposable asyncDisposable)
            {
                Task.Run(async () => await asyncDisposable.DisposeAsync()).GetAwaiter().GetResult();
            }
            else if (Services is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private static IRenderSurfaceFactory CreateRenderSurfaceFactory(IServiceProvider services)
        {
            IRenderSurfaceFactory factory;

            if (OperatingSystem.IsLinux())
            {
                factory = new FallbackRenderSurfaceFactory(
                    new VulkanRenderSurfaceFactory(services.GetRequiredService<ILogger<VulkanRenderSurfaceFactory>>()),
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
                    new VulkanRenderSurfaceFactory(services.GetRequiredService<ILogger<VulkanRenderSurfaceFactory>>()),
                    new NullRenderSurfaceFactory());
            }
            else
            {
                factory = new NullRenderSurfaceFactory();
            }

            services.GetRequiredService<ILogger<App>>().LogInformation("レンダーバックエンド: {Backend}", factory.GetType().Name);
            return factory;
        }
    }
}

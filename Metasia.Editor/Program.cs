using Metasia.Editor.Services.Logging;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Avalonia;
using ReactiveUI.Avalonia;
using System;
using System.Threading.Tasks;

namespace Metasia.Editor
{
    internal class Program
    {
        // Initialization code. Don't use any Avalonia, third-party APIs or any
        // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
        // yet and stuff might break.
        [STAThread]
        public static void Main(string[] args)
        {
            AppLog.Initialize();
            AppLog.WriteStartupInfo();

            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

            try
            {
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            }
            catch (Exception ex)
            {
                AppLog.Fatal("Crash", "アプリケーションの起動または実行中に致命的な例外が発生しました。", ex);
                throw;
            }
            finally
            {
                AppLog.Shutdown();
            }
        }

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace()
                .UseReactiveUI(rxui => { });

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception exception)
            {
                AppLog.Fatal("Crash", "AppDomainで未処理の例外が発生しました。", exception);
            }
            else
            {
                AppLog.Fatal("Crash", $"AppDomainで未処理の例外が発生しました。 {e.ExceptionObject}");
            }
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLog.Error("Task", "観測されていないタスク例外が発生しました。", e.Exception);
            e.SetObserved();
        }

        private static void OnProcessExit(object? sender, EventArgs e)
        {
            AppLog.Info("Shutdown", "プロセスを終了します。");
            AppLog.Shutdown();
        }
    }
}

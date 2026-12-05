using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Metasia.Editor.Models;

namespace Metasia.Editor.Services.Logging;

/// <summary>
/// アプリケーションログの一時的な入り口。
/// ファイル出力と障害時の情報記録を担い、P1でMicrosoft.Extensions.Loggingへ移行する。
/// </summary>
public static class AppLog
{
    private static readonly object Sync = new();
    private static FileLogWriter? _writer;

    public static bool IsInitialized
    {
        get
        {
            lock (Sync)
            {
                return _writer is not null;
            }
        }
    }

    public static string? LogDirectory
    {
        get
        {
            lock (Sync)
            {
                return _writer?.DirectoryPath;
            }
        }
    }

    /// <summary>
    /// 起動時から使っているファイル出力。ILoggerの出力先と共有する。
    /// </summary>
    public static FileLogWriter? Writer
    {
        get
        {
            lock (Sync)
            {
                return _writer;
            }
        }
    }

    /// <summary>
    /// 既に開いているFileLogWriterをこのロガーへ紐付ける。
    /// 初期化に失敗した後、ILogger側で開けたwriterを共有するために使う。
    /// </summary>
    internal static void AttachWriter(FileLogWriter writer)
    {
        lock (Sync)
        {
            _writer = writer;
        }
    }

    public static void Initialize(string? directoryPath = null)
    {
        lock (Sync)
        {
            if (_writer is not null)
            {
                return;
            }

            try
            {
                _writer = new FileLogWriter(directoryPath ?? MetasiaPaths.LogsDirectory);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ログファイルを初期化できませんでした: {ex.Message}");
                Console.Error.WriteLine($"ログファイルを初期化できませんでした: {ex.Message}");
            }
        }
    }

    public static void Debug(string category, string message)
    {
        Write("DEBUG", category, message, null);
    }

    public static void Info(string category, string message)
    {
        Write("INFO", category, message, null);
    }

    public static void Warn(string category, string message, Exception? exception = null)
    {
        Write("WARN", category, message, exception);
    }

    public static void Error(string category, string message, Exception? exception = null)
    {
        Write("ERROR", category, message, exception);
    }

    public static void Fatal(string category, string message, Exception? exception = null)
    {
        Write("FATAL", category, message, exception);
    }

    public static void WriteStartupInfo()
    {
        var assembly = typeof(AppLog).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "unknown";

        Info("Startup", $"Metasia Editor {version} を起動しました。");
        Info("Startup", $"LogDirectory: {LogDirectory ?? "unknown"}");
        Info("Startup", $"OS: {RuntimeInformation.OSDescription}");
        Info("Startup", $"Architecture: {RuntimeInformation.ProcessArchitecture}");
        Info("Startup", $"Runtime: {RuntimeInformation.FrameworkDescription}");
        Info("Startup", $"ProcessPath: {Environment.ProcessPath ?? "unknown"}");
        Info("Startup", $"CurrentDirectory: {Environment.CurrentDirectory}");
        Info("Startup", $"CommandLine: {string.Join(" ", Environment.GetCommandLineArgs())}");
        Info("Startup", $"ProcessorCount: {Environment.ProcessorCount}");

        var cultureName = string.IsNullOrWhiteSpace(CultureInfo.CurrentCulture.Name)
            ? "invariant"
            : CultureInfo.CurrentCulture.Name;
        var uiCultureName = string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name)
            ? "invariant"
            : CultureInfo.CurrentUICulture.Name;
        Info("Startup", $"Culture: {cultureName}, UI: {uiCultureName}");
    }

    public static void Shutdown()
    {
        FileLogWriter? writer;
        lock (Sync)
        {
            writer = _writer;
            _writer = null;
        }

        writer?.Dispose();
    }

    public static void Write(string level, string category, string message, Exception? exception = null)
    {
        FileLogWriter? writer;
        lock (Sync)
        {
            writer = _writer;
        }

        if (writer is null)
        {
            if (level == "FATAL")
            {
                Console.Error.WriteLine($"[{level}] [{category}] {message}");
                if (exception is not null)
                {
                    Console.Error.WriteLine(exception);
                }
            }

            System.Diagnostics.Debug.WriteLine($"[{level}] [{category}] {message}");
            if (exception is not null)
            {
                System.Diagnostics.Debug.WriteLine(exception);
            }

            return;
        }

        writer.Write(DateTimeOffset.Now, level, category, message, exception);
    }
}

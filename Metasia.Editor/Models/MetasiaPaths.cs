using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.IO;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Models
{
    public static class MetasiaPaths
    {
        private const string APP_DATA_FOLDER_NAME = "Metasia";
        private const string PLUGINS_FOLDER_NAME = "Plugins";
        private const string LOGS_FOLDER_NAME = "logs";
        private const string PLUGIN_DATA_FOLDER_NAME = "PluginData";

        private static readonly Lazy<string> _appDataDirectory = new(() =>
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, APP_DATA_FOLDER_NAME);
        });

        /// <summary>
        /// テストからアプリデータの参照先を一時ディレクトリへ差し替える。通常はnull。
        /// </summary>
        internal static string? AppDataDirectoryOverride { get; set; }

        public static string AppDataDirectory => AppDataDirectoryOverride ?? _appDataDirectory.Value;

        public static string UserPluginsDirectory => Path.Combine(AppDataDirectory, PLUGINS_FOLDER_NAME);

        public static string LogsDirectory => Path.Combine(AppDataDirectory, LOGS_FOLDER_NAME);

        public static string AppBundledPluginsDirectory => Path.Combine(AppContext.BaseDirectory, PLUGINS_FOLDER_NAME);

        /// <summary>
        /// プラグイン識別子ごとのデータディレクトリを用意してフルパスを返す。
        /// ディレクトリがなければ作成し、パスがAppDataDirectory配下のPluginDataから外れないことを検証する。
        /// </summary>
        public static string EnsurePluginDataDirectory(string pluginIdentifier)
        {
            return EnsurePluginDataDirectory(pluginIdentifier, AppDataDirectory);
        }

        /// <summary>
        /// 指定したアプリケーションデータディレクトリの下にプラグイン識別子ごとのデータディレクトリを用意する。
        /// テストから基底ディレクトリを差し替えて確認する。
        /// </summary>
        internal static string EnsurePluginDataDirectory(string pluginIdentifier, string appDataDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(appDataDirectory);
            PluginIdentifierRules.ValidatePluginIdentifier(pluginIdentifier);

            string dataRoot = Path.GetFullPath(Path.Combine(appDataDirectory, PLUGIN_DATA_FOLDER_NAME));
            string directory = Path.GetFullPath(Path.Combine(dataRoot, pluginIdentifier));
            StringComparison comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            string rootPrefix = dataRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            // 識別子の規約上ここへは到達しないが、パスの組み立てを変えたときに外へ出ないよう防御的に確認する
            if (!directory.StartsWith(rootPrefix, comparison))
            {
                throw new InvalidOperationException("プラグインデータディレクトリが基底ディレクトリの外を指しています。");
            }

            Directory.CreateDirectory(directory);
            return directory;
        }

        public static void EnsureDirectoriesExist()
        {
            Directory.CreateDirectory(AppDataDirectory);
            Directory.CreateDirectory(UserPluginsDirectory);
            Directory.CreateDirectory(LogsDirectory);
        }
    }
}

using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Metasia.Editor.Services.Logging;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Models.Plugins
{
    public static class PluginLoader
    {
        private static List<IEditorPlugin> editorPlugins = [];
        private static List<PluginLoadContext> loadContexts = [];
        private static readonly HashSet<string> loadedPluginPaths = new(StringComparer.OrdinalIgnoreCase);

        public static async Task<IEnumerable<IEditorPlugin>> LoadEditorPluginsAsync(Action<PluginLoadError>? onError = null)
        {
            MetasiaPaths.EnsureDirectoriesExist();

            editorPlugins.Clear();
            loadContexts.Clear();
            loadedPluginPaths.Clear();

            var pluginDirectories = new[]
            {
                MetasiaPaths.AppBundledPluginsDirectory,
                MetasiaPaths.UserPluginsDirectory
            };

            AppLog.Info("Plugin", $"プラグインの検索対象: {string.Join(", ", pluginDirectories)}");

            foreach (var pluginDirectory in pluginDirectories)
            {
                await LoadPluginsFromDirectoryAsync(pluginDirectory, onError);
            }

            AppLog.Info("Plugin", $"{editorPlugins.Count} 個のプラグインを検出しました。");
            return editorPlugins;
        }

        private static async Task LoadPluginsFromDirectoryAsync(string directory, Action<PluginLoadError>? onError)
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            var pluginFiles = Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories);
            foreach (var pluginFile in pluginFiles)
            {
                try
                {
                    var fileName = Path.GetFileName(pluginFile);
                    if (!loadedPluginPaths.Contains(fileName))
                    {
                        loadedPluginPaths.Add(fileName);
                        LoadPluginFromFile(pluginFile, onError);
                    }
                    else
                    {
                        AppLog.Debug("Plugin", $"読み込み済みのプラグインをスキップしました: {fileName}");
                    }
                }
                catch (Exception e)
                {
                    AppLog.Error("Plugin", $"プラグインを読み込めませんでした: {pluginFile}", e);
                    onError?.Invoke(new PluginLoadError(pluginFile, "プラグインを読み込めませんでした。", e));
                }
            }

            await Task.CompletedTask;
        }

        private static void LoadPluginFromFile(string pluginFile, Action<PluginLoadError>? onError)
        {
            var loadContext = new PluginLoadContext(pluginFile);
            loadContexts.Add(loadContext);

            var assembly = loadContext.LoadFromAssemblyPath(pluginFile);

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                foreach (var loaderException in ex.LoaderExceptions.Where(x => x is not null))
                {
                    AppLog.Error("Plugin", $"プラグインの型を読み込めませんでした: {pluginFile}", loaderException);
                }

                onError?.Invoke(new PluginLoadError(pluginFile, "一部の型を読み込めませんでした。", ex));
                types = ex.Types.Where(x => x is not null).ToArray()!;
            }

            foreach (var type in types)
            {
                try
                {
                    if (typeof(IEditorPlugin).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                    {
                        if (Activator.CreateInstance(type) is IEditorPlugin pluginInstance)
                        {
                            editorPlugins.Add(pluginInstance);
                            AppLog.Info("Plugin", $"プラグインを検出しました: {pluginInstance.PluginName} {pluginInstance.PluginVersion} {pluginInstance.PluginIdentifier}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error("Plugin", $"プラグインの型をインスタンス化できませんでした: {type.FullName}", ex);
                    onError?.Invoke(new PluginLoadError(pluginFile, $"型 {type.FullName} をインスタンス化できませんでした。", ex));
                }
            }
        }
    }
}
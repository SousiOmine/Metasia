using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Logging;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Models.Plugins
{
    public static class PluginLoader
    {
        private static readonly Dictionary<IEditorPlugin, PluginLoadContext> pluginContexts = new(ReferenceEqualityComparer.Instance);
        private static readonly object pluginContextsLock = new();
        private static readonly HashSet<string> loadedPluginPaths = new(StringComparer.OrdinalIgnoreCase);

        public static async Task<IEnumerable<IEditorPlugin>> LoadEditorPluginsAsync(Action<PluginLoadError>? onError = null)
        {
            MetasiaPaths.EnsureDirectoriesExist();

            var editorPlugins = new List<IEditorPlugin>();
            loadedPluginPaths.Clear();

            lock (pluginContextsLock)
            {
                foreach (var context in pluginContexts.Values.Distinct())
                {
                    context.Unload();
                }
                pluginContexts.Clear();
            }

            var pluginDirectories = new[]
            {
                MetasiaPaths.AppBundledPluginsDirectory,
                MetasiaPaths.UserPluginsDirectory
            };

            AppLogging.For(typeof(PluginLoader)).LogInformation("プラグインの検索対象: {PluginDirectories}", string.Join(", ", pluginDirectories));

            try
            {
                foreach (var pluginDirectory in pluginDirectories)
                {
                    await LoadPluginsFromDirectoryAsync(pluginDirectory, editorPlugins, onError);
                }
            }
            catch
            {
                await DisposeLoadedPluginsAsync(editorPlugins).ConfigureAwait(false);
                throw;
            }

            AppLogging.For(typeof(PluginLoader)).LogInformation("{PluginCount} 個のプラグインを検出しました。", editorPlugins.Count);
            return editorPlugins;
        }

        /// <summary>
        /// 指定したプラグインの読み込みに使ったAssemblyLoadContextを解放する。
        /// 同じアセンブリから複数のプラグインが読み込まれている場合は、すべて解放後にUnloadする。
        /// </summary>
        public static void UnloadPlugin(IEditorPlugin plugin)
        {
            ArgumentNullException.ThrowIfNull(plugin);

            PluginLoadContext? context;
            lock (pluginContextsLock)
            {
                if (!pluginContexts.Remove(plugin, out context))
                {
                    return;
                }

                foreach (var remainingContext in pluginContexts.Values)
                {
                    if (ReferenceEquals(remainingContext, context))
                    {
                        return;
                    }
                }
            }

            context.Unload();
        }

        private static async Task DisposeLoadedPluginsAsync(List<IEditorPlugin> editorPlugins)
        {
            foreach (var plugin in editorPlugins.ToArray())
            {
                try
                {
                    await plugin.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AppLogging.For(typeof(PluginLoader)).LogError(ex, "プラグインの終了処理に失敗しました: {PluginType}", plugin.GetType().FullName);
                }
                finally
                {
                    UnloadPlugin(plugin);
                }
            }

            editorPlugins.Clear();
        }

        private static async Task LoadPluginsFromDirectoryAsync(string directory, List<IEditorPlugin> editorPlugins, Action<PluginLoadError>? onError)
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
                        LoadPluginFromFile(pluginFile, editorPlugins, onError);
                    }
                    else
                    {
                        AppLogging.For(typeof(PluginLoader)).LogDebug("読み込み済みのプラグインをスキップしました: {FileName}", fileName);
                    }
                }
                catch (Exception e)
                {
                    AppLogging.For(typeof(PluginLoader)).LogError(e, "プラグインを読み込めませんでした: {PluginPath}", pluginFile);
                    onError?.Invoke(new PluginLoadError(pluginFile, "プラグインを読み込めませんでした。", e));
                }
            }

            await Task.CompletedTask;
        }

        private static bool CheckApiCompatibility(Assembly assembly, string pluginFile, Action<PluginLoadError>? onError)
        {
            var references = assembly.GetReferencedAssemblies();

            var pluginApiReference = references.FirstOrDefault(reference =>
                string.Equals(reference.Name, "Metasia.Editor.Plugin", StringComparison.Ordinal));
            if (pluginApiReference?.Version is { } pluginApiVersion && !PluginApi.IsCompatible(pluginApiVersion))
            {
                var message = $"プラグインAPIの版が一致しません。プラグイン: {pluginApiVersion}, ホスト: {PluginApi.Current}";
                AppLogging.For(typeof(PluginLoader)).LogWarning("{Message} プラグイン: {PluginPath}", message, pluginFile);
                onError?.Invoke(new PluginLoadError(pluginFile, message, null));
                return false;
            }

            var avaloniaReference = references.FirstOrDefault(reference =>
                string.Equals(reference.Name, "Avalonia", StringComparison.Ordinal));
            var hostAvaloniaVersion = typeof(Avalonia.Controls.Control).Assembly.GetName().Version;
            if (avaloniaReference?.Version is { } avaloniaVersion
                && hostAvaloniaVersion is not null
                && avaloniaVersion.Major != hostAvaloniaVersion.Major)
            {
                var message = $"Avaloniaのメジャー版が一致しません。プラグイン: {avaloniaVersion}, ホスト: {hostAvaloniaVersion}";
                AppLogging.For(typeof(PluginLoader)).LogWarning("{Message} プラグイン: {PluginPath}", message, pluginFile);
                onError?.Invoke(new PluginLoadError(pluginFile, message, null));
                return false;
            }

            return true;
        }

        private static void LoadPluginFromFile(string pluginFile, List<IEditorPlugin> editorPlugins, Action<PluginLoadError>? onError)
        {
            var loadContext = new PluginLoadContext(pluginFile);
            var contextRetained = false;
            try
            {
                var assembly = loadContext.LoadFromAssemblyPath(pluginFile);

                if (!CheckApiCompatibility(assembly, pluginFile, onError))
                {
                    return;
                }

                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    foreach (var loaderException in ex.LoaderExceptions.Where(x => x is not null))
                    {
                        AppLogging.For(typeof(PluginLoader)).LogError(loaderException, "プラグインの型を読み込めませんでした: {PluginPath}", pluginFile);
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
                                if (pluginInstance.Identity is null)
                                {
                                    onError?.Invoke(new PluginLoadError(pluginFile, $"プラグインのIdentityがnullです: {type.FullName}", null));
                                    continue;
                                }

                                editorPlugins.Add(pluginInstance);
                                lock (pluginContextsLock)
                                {
                                    pluginContexts[pluginInstance] = loadContext;
                                }
                                contextRetained = true;
                                AppLogging.For(typeof(PluginLoader)).LogInformation("プラグインを検出しました: {PluginName} {PluginVersion} {PluginIdentifier}", pluginInstance.Identity.Name, pluginInstance.Identity.Version, pluginInstance.Identity.Identifier);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLogging.For(typeof(PluginLoader)).LogError(ex, "プラグインの型をインスタンス化できませんでした: {TypeName}", type.FullName);
                        onError?.Invoke(new PluginLoadError(pluginFile, $"型 {type.FullName} をインスタンス化できませんでした。", ex));
                    }
                }
            }
            finally
            {
                if (!contextRetained)
                {
                    loadContext.Unload();
                }
            }
        }
    }
}

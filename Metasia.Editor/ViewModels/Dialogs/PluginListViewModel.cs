using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services.PluginService;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Dialogs;

public class PluginListViewModel : ViewModelBase
{
    public ObservableCollection<PluginInfo> Plugins { get; } = [];

    public ObservableCollection<string> OtherMessages { get; } = [];

    public bool IsEmpty => Plugins.Count == 0;

    public bool HasOtherMessages => OtherMessages.Count > 0;

    public PluginListViewModel(IPluginService pluginService)
    {
        Plugins.CollectionChanged += (_, _) => this.RaisePropertyChanged(nameof(IsEmpty));
        OtherMessages.CollectionChanged += (_, _) => this.RaisePropertyChanged(nameof(HasOtherMessages));

        IReadOnlyList<PluginLoadError> errors = pluginService.PluginLoadErrors;
        HashSet<string> matchedKeys = new(StringComparer.OrdinalIgnoreCase);

        foreach (IEditorPlugin plugin in pluginService.EditorPlugins)
        {
            string identifier = plugin.Identity.Identifier;
            string assemblyName = plugin.GetType().Assembly.GetName().Name ?? string.Empty;
            string[] warnings = errors
                .Where(error => IsErrorForPlugin(error, identifier, assemblyName))
                .Select(error => error.Message)
                .ToArray();
            matchedKeys.Add(identifier);
            matchedKeys.Add(assemblyName);
            Plugins.Add(new PluginInfo(plugin.Identity.Name, plugin.Identity.Version, identifier, warnings));
        }

        foreach (PluginLoadError error in errors)
        {
            if (IsMatched(error, matchedKeys))
            {
                continue;
            }
            OtherMessages.Add(FormatOtherMessage(error));
        }
    }

    private static bool IsErrorForPlugin(PluginLoadError error, string identifier, string assemblyName)
    {
        if (string.Equals(error.PluginIdentifier, identifier, StringComparison.Ordinal))
        {
            return true;
        }
        if (!string.IsNullOrEmpty(error.PluginIdentifier))
        {
            return false;
        }
        if (string.Equals(error.Source, identifier, StringComparison.Ordinal))
        {
            return true;
        }
        string? fileName = error.AssemblyPath is null ? null : Path.GetFileName(error.AssemblyPath);
        return string.Equals(fileName, assemblyName + ".dll", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMatched(PluginLoadError error, HashSet<string> matchedKeys)
    {
        if (!string.IsNullOrEmpty(error.PluginIdentifier))
        {
            return matchedKeys.Contains(error.PluginIdentifier);
        }
        if (matchedKeys.Contains(error.Source))
        {
            return true;
        }
        if (error.AssemblyPath is not null)
        {
            return matchedKeys.Contains(Path.GetFileNameWithoutExtension(error.AssemblyPath));
        }
        return matchedKeys.Contains(Path.GetFileNameWithoutExtension(error.Source));
    }

    private static string FormatOtherMessage(PluginLoadError error)
    {
        string source = Path.GetFileName(error.AssemblyPath ?? error.Source);
        if (string.IsNullOrEmpty(source) || !LooksLikePath(error.AssemblyPath ?? error.Source))
        {
            return error.Message;
        }
        return $"{source}: {error.Message}";
    }

    private static bool LooksLikePath(string text)
    {
        return text.Contains('/') || text.Contains('\\') || text.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
    }
}

public class PluginInfo
{
    public string Name { get; }
    public string Version { get; }
    public string Identifier { get; }
    public IReadOnlyList<string> Warnings { get; }
    public bool HasWarnings => Warnings.Count > 0;
    public string WarningText => string.Join("\n", Warnings);

    public PluginInfo(string name, string version, string identifier, IReadOnlyList<string>? warnings = null)
    {
        Name = name;
        Version = version;
        Identifier = identifier;
        Warnings = warnings ?? [];
    }
}

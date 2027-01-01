using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Models.Plugins;

/// <summary>
/// プラグインが参照するアセンブリの版をホストの版と比べ、読み込むときに警告を出す。
/// 版が合わないプラグインは拒否せず、読み込みを試みたうえで警告を残す。
/// </summary>
public static class PluginCompatibility
{
    public const string PluginAssemblyName = "Metasia.Editor.Plugin";
    public const string CoreAssemblyName = "Metasia.Core";
    public const string AbstractionsAssemblyName = "Metasia.Editor.Abstractions";
    public const string AvaloniaAssemblyName = "Avalonia";

    /// <summary>
    /// 参照アセンブリの一覧をホストの版と比較し、警告の文言を返す。
    /// プラグインAPIは<see cref="PluginApi.IsCompatible"/>の規則、CoreとAbstractionsは同じ規則、
    /// Avaloniaはmajor版の一致で判定する。参照がないアセンブリは判定しない。
    /// </summary>
    public static IReadOnlyList<string> GetWarnings(IEnumerable<AssemblyName> references)
    {
        ArgumentNullException.ThrowIfNull(references);
        var referenceList = references.ToList();
        var warnings = new List<string>();

        bool apiVersionMismatch = false;
        AssemblyName? pluginReference = FindReference(referenceList, PluginAssemblyName);
        if (pluginReference?.Version is { } pluginApiVersion && !PluginApi.IsCompatible(pluginApiVersion))
        {
            apiVersionMismatch = true;
            warnings.Add($"プラグインAPIの版が一致しません。プラグイン: {pluginApiVersion}, ホスト: {PluginApi.Current}");
        }

        AddAssemblyVersionWarning(warnings, referenceList, CoreAssemblyName,
            typeof(Metasia.Core.Objects.TimelineObject).Assembly.GetName().Version);
        AddAssemblyVersionWarning(warnings, referenceList, AbstractionsAssemblyName,
            typeof(Metasia.Editor.Abstractions.Hosting.IEditorHostContext).Assembly.GetName().Version);

        // プラグインAPIのmajorとAvaloniaのmajorは1対1に対応するため、API版の不一致があればAvaloniaの警告は重複する
        AssemblyName? avaloniaReference = FindReference(referenceList, AvaloniaAssemblyName);
        Version? hostAvaloniaVersion = typeof(Avalonia.Controls.Control).Assembly.GetName().Version;
        if (!apiVersionMismatch
            && avaloniaReference?.Version is { } avaloniaVersion
            && hostAvaloniaVersion is not null
            && avaloniaVersion.Major != hostAvaloniaVersion.Major)
        {
            warnings.Add($"Avaloniaのメジャー版が一致しません。プラグイン: {avaloniaVersion}, ホスト: {hostAvaloniaVersion}");
        }

        return warnings;
    }

    /// <summary>
    /// プラグインのフォルダに同梱されたDLLのうち、ホストが読み込み済みのアセンブリと同じ単純名のものを判定する。
    /// 同梱されたコピーは使われず、ホストのアセンブリが使われる。
    /// 版が異なる場合だけ警告の文言を返し、同じ版かホストにないアセンブリならnullを返す。
    /// AssemblyVersionの3要素と4要素は同じ版として扱う。
    /// </summary>
    public static string? GetBundledHostDuplicateWarning(string fileName, AssemblyName bundledAssembly, IReadOnlyDictionary<string, Version?> hostAssemblies)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(bundledAssembly);
        ArgumentNullException.ThrowIfNull(hostAssemblies);

        if (bundledAssembly.Name is null || !hostAssemblies.TryGetValue(bundledAssembly.Name, out Version? hostVersion))
        {
            return null;
        }
        if (bundledAssembly.Version is null || hostVersion is null || Normalize(bundledAssembly.Version) == Normalize(hostVersion))
        {
            return null;
        }

        return $"プラグインに同梱された {fileName} の版がホストと異なるため、ホストの版を使用します。同梱: {bundledAssembly.Version}, ホスト: {hostVersion}";
    }

    private static void AddAssemblyVersionWarning(List<string> warnings, IEnumerable<AssemblyName> references, string assemblyName, Version? hostVersion)
    {
        if (hostVersion is null)
        {
            return;
        }
        AssemblyName? reference = FindReference(references, assemblyName);
        if (reference?.Version is { } referenceVersion && !PluginApi.IsCompatible(hostVersion, referenceVersion))
        {
            warnings.Add($"{assemblyName}の版が一致しません。プラグイン: {referenceVersion}, ホスト: {hostVersion}");
        }
    }

    private static Version Normalize(Version version)
    {
        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
    }

    private static AssemblyName? FindReference(IEnumerable<AssemblyName> references, string name)
    {
        return references.FirstOrDefault(reference => string.Equals(reference.Name, name, StringComparison.Ordinal));
    }
}

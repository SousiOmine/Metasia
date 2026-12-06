using System.Reflection;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Plugin;

namespace Metasia.Editor.Plugin.Contract;

/// <summary>
/// プラグイン契約の走査対象と除外型を定義する。
/// </summary>
public static class ContractTypeCatalog
{
    public static Assembly PluginAssembly { get; } = typeof(IEditorPlugin).Assembly;

    public static Assembly AbstractionsAssembly { get; } = typeof(IEditorHostContext).Assembly;

    public static Assembly CoreAssembly { get; } = typeof(ClipObject).Assembly;

    /// <summary>
    /// Plugin と Abstractions の公開型でも、Editor 内部の DTO として契約から外す型。
    /// </summary>
    public static IReadOnlySet<string> ExcludedTypeNames { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Metasia.Editor.Plugin.PluginTypeInfo",
    };

    /// <summary>
    /// Plugin と Abstractions の公開型からは到達しないが、プラグインが継承する Core の型。
    /// </summary>
    public static IReadOnlyList<Type> ModelRootTypes { get; } =
    [
        typeof(ClipObject),
        typeof(VisualEffectBase),
        typeof(AudioEffectBase),
    ];

    public static bool IsTargetAssembly(Assembly assembly)
    {
        return assembly == PluginAssembly || assembly == AbstractionsAssembly || assembly == CoreAssembly;
    }
}

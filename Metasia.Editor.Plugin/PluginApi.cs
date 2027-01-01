using System;

namespace Metasia.Editor.Plugin;

/// <summary>
/// このアセンブリが提供するプラグインAPIの版。
/// パッケージ版の major.minor と一致し、値はアセンブリ版から導出する。
/// </summary>
/// <remarks>
/// 公開シグネチャがAvaloniaの型を含むため、Avaloniaのmajor版はこのAPIのmajor版ごとに1つだけ対応する。
/// APIのmajor版を上げるときにAvaloniaのmajor版も上げ、1つのmajor版の期間中はAvaloniaのmajor版を変えない。
/// </remarks>
public static class PluginApi
{
    public static Version Current { get; } = typeof(IEditorPlugin).Assembly.GetName().Version ?? new Version(0, 0);

    public static int Major => Current.Major;

    public static int Minor => Current.Minor;

    /// <summary>
    /// プラグインが参照したAPI版をこのホストが受け入れられるか判定する。
    /// 0.x では minor の完全一致、1.0 以降は major の一致とプラグイン minor がホスト minor 以下であることを要求する。
    /// </summary>
    public static bool IsCompatible(Version pluginApiVersion)
    {
        return IsCompatible(Current, pluginApiVersion);
    }

    /// <summary>
    /// ホストとプラグインのAPI版から互換性を判定する。
    /// 判定規則の検証用に公開している。
    /// </summary>
    public static bool IsCompatible(Version hostApiVersion, Version pluginApiVersion)
    {
        ArgumentNullException.ThrowIfNull(hostApiVersion);
        ArgumentNullException.ThrowIfNull(pluginApiVersion);

        if (hostApiVersion.Major == 0)
        {
            return pluginApiVersion.Major == 0 && pluginApiVersion.Minor == hostApiVersion.Minor;
        }

        return pluginApiVersion.Major == hostApiVersion.Major && pluginApiVersion.Minor <= hostApiVersion.Minor;
    }
}

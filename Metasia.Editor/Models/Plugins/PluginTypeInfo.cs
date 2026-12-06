using System;

namespace Metasia.Editor.Models.Plugins;

/// <summary>
/// プラグインが登録した型の表示情報。ホスト内部で使う。
/// </summary>
public sealed class PluginTypeInfo
{
    public string TypeId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string PluginName { get; init; } = string.Empty;
    public string PluginIdentifier { get; init; } = string.Empty;
    public Type Type { get; init; } = null!;
}

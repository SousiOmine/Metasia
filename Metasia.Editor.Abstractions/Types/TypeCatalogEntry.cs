namespace Metasia.Editor.Abstractions.Types;

/// <summary>
/// 型カタログに登録された型の情報。
/// </summary>
public sealed class TypeCatalogEntry
{
    public TypeCatalogEntry(string typeId, TypeKind kind, string displayName, string? pluginIdentifier)
    {
        TypeId = typeId ?? throw new ArgumentNullException(nameof(typeId));
        Kind = kind;
        DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        PluginIdentifier = pluginIdentifier;
    }

    /// <summary>
    /// 型を一意に表すID。例: metasia/core:Text、my.plugin:MyClip
    /// </summary>
    public string TypeId { get; }

    /// <summary>
    /// 型の種類
    /// </summary>
    public TypeKind Kind { get; }

    /// <summary>
    /// 画面に表示する名前
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// プラグインが登録した型のプラグイン識別子。組み込み型の場合はnull。
    /// </summary>
    public string? PluginIdentifier { get; }
}

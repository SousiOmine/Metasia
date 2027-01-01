namespace Metasia.Core.Attributes;

/// <summary>
/// クリップ型の識別子を指定する属性。クリップ型には必須で、プロジェクトファイルのtypeIdに使われる。
/// Identifierは英字で始まり、英字、数字、アンダースコア、ピリオド、ハイフンだけを64文字以内で使える。
/// 末尾のピリオドとハイフン、連続するピリオドは使えない。
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class ClipTypeIdentifierAttribute : Attribute
{
    /// <summary>型識別子。プラグインの型はtypeIdのプラグイン識別子の後ろにこの値が付く。</summary>
    public string Identifier { get; }
    /// <summary>表示名に使う言語リソースのキー。リソースに見つからない場合はFallbackTextを使う。</summary>
    public string? DisplayKey { get; init; }
    /// <summary>表示名の代替文字列。指定しない場合はIdentifierの区切り文字を空白にし、単語の先頭を大文字にして表示する。</summary>
    public string? FallbackText { get; init; }

    /// <summary>クリップ型の識別子を指定して属性を作成する。</summary>
    public ClipTypeIdentifierAttribute(string clipType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clipType);
        Identifier = clipType;
    }
}

namespace Metasia.Core.Attributes;

/// <summary>
/// 視覚エフェクト型の識別子を指定する属性。識別子の規約は<see cref="ClipTypeIdentifierAttribute"/>と同じ。
/// 視覚エフェクト型には必須で、プロジェクトファイルのtypeIdに使われる。
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class VisualEffectIdentifierAttribute : Attribute
{
    /// <summary>型識別子。プラグインの型はtypeIdのプラグイン識別子の後ろにこの値が付く。</summary>
    public string Identifier { get; }
    /// <summary>表示名に使う言語リソースのキー。リソースに見つからない場合はFallbackTextを使う。</summary>
    public string? DisplayKey { get; init; }
    /// <summary>表示名の代替文字列。指定しない場合はIdentifierの区切り文字を空白にし、単語の先頭を大文字にして表示する。</summary>
    public string? FallbackText { get; init; }

    /// <summary>視覚エフェクト型の識別子を指定して属性を作成する。</summary>
    public VisualEffectIdentifierAttribute(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        Identifier = identifier;
    }
}

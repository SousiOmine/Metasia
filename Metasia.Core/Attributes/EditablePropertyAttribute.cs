namespace Metasia.Core.Attributes;

/// <summary>
/// インスペクターで編集できるプロパティであることを示す属性。編集可能なプロパティには必須。
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class EditablePropertyAttribute : Attribute
{
    /// <summary>プロパティの識別子。</summary>
    public string PropertyIdentifier { get; }
    /// <summary>表示名に使う言語リソースのキー。</summary>
    public string? DisplayKey { get; init; }
    /// <summary>表示名の代替文字列。指定しない場合はPropertyIdentifierの区切り文字を空白にし、単語の先頭を大文字にして表示する。</summary>
    public string? FallbackText { get; init; }

    /// <summary>プロパティの識別子を指定して属性を作成する。</summary>
    public EditablePropertyAttribute(string propertyIdentifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyIdentifier);
        PropertyIdentifier = propertyIdentifier;
    }
}

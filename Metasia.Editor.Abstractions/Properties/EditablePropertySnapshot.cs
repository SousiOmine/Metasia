namespace Metasia.Editor.Abstractions.Properties;

/// <summary>
/// 編集可能なプロパティの情報と、取得時点の値の複製。
/// </summary>
public sealed class EditablePropertySnapshot
{
    public EditablePropertySnapshot(
        string identifier,
        PropertyValueKind kind,
        string displayName,
        string? displayKey,
        string? fallbackText,
        object? value,
        double? min,
        double? max,
        double? recommendedMin,
        double? recommendedMax)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        Identifier = identifier;
        Kind = kind;
        DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        DisplayKey = displayKey;
        FallbackText = fallbackText;
        Value = value;
        Min = min;
        Max = max;
        RecommendedMin = recommendedMin;
        RecommendedMax = recommendedMax;
    }

    /// <summary>
    /// EditableProperty属性の識別子
    /// </summary>
    public string Identifier { get; }

    /// <summary>
    /// 値の種類
    /// </summary>
    public PropertyValueKind Kind { get; }

    /// <summary>
    /// 画面に表示する名前
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// 言語リソースのキー。属性で指定されていない場合はnull
    /// </summary>
    public string? DisplayKey { get; }

    /// <summary>
    /// 言語リソースが見つからない場合に表示する名前。属性で指定されていない場合はnull
    /// </summary>
    public string? FallbackText { get; }

    /// <summary>
    /// 取得時点の値の複製。プロパティの型はKindに対応するCoreの型。
    /// KindがOtherの場合は複製できないため元のインスタンス
    /// </summary>
    public object? Value { get; }

    /// <summary>
    /// 値の最小値。ValueRange属性がない場合はnull
    /// </summary>
    public double? Min { get; }

    /// <summary>
    /// 値の最大値。ValueRange属性がない場合はnull
    /// </summary>
    public double? Max { get; }

    /// <summary>
    /// 推奨する最小値。ValueRange属性がない場合はnull
    /// </summary>
    public double? RecommendedMin { get; }

    /// <summary>
    /// 推奨する最大値。ValueRange属性がない場合はnull
    /// </summary>
    public double? RecommendedMax { get; }
}

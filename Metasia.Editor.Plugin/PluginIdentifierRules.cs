using System;
using System.Text.RegularExpressions;

namespace Metasia.Editor.Plugin;

/// <summary>
/// プラグイン識別子と型識別子の規約。
/// </summary>
public static partial class PluginIdentifierRules
{
    /// <summary>プラグイン識別子の最大文字数。</summary>
    public const int MaxPluginIdentifierLength = 64;

    /// <summary>型識別子の最大文字数。</summary>
    public const int MaxTypeIdentifierLength = 64;

    /// <summary>
    /// プラグイン識別子が規約に合うか判定する。nullと空文字はfalseを返す。
    /// 英小文字で始まり、英小文字、数字、ピリオド、ハイフンだけを64文字以内で使い、末尾のピリオドとハイフン、連続するピリオドを含まない。
    /// </summary>
    public static bool IsValidPluginIdentifier(string? value)
    {
        return value is not null
            && value.Length <= MaxPluginIdentifierLength
            && PluginIdentifierPattern().IsMatch(value)
            && !value.EndsWith('.')
            && !value.EndsWith('-')
            && !value.Contains("..");
    }

    /// <summary>
    /// 型識別子が規約に合うか判定する。nullと空文字はfalseを返す。
    /// 英字で始まり、英字、数字、アンダースコア、ピリオド、ハイフンだけを64文字以内で使い、末尾のピリオドとハイフン、連続するピリオドを含まない。
    /// </summary>
    public static bool IsValidTypeIdentifier(string? value)
    {
        return value is not null
            && value.Length <= MaxTypeIdentifierLength
            && TypeIdentifierPattern().IsMatch(value)
            && !value.EndsWith('.')
            && !value.EndsWith('-')
            && !value.Contains("..");
    }

    /// <summary>
    /// プラグイン識別子を検証し、規約に合わない場合はArgumentExceptionを投げる。ParamNameはvalue。
    /// </summary>
    public static void ValidatePluginIdentifier(string value)
    {
        if (!IsValidPluginIdentifier(value))
        {
            throw new ArgumentException(
                "プラグイン識別子は英小文字で始まり、英小文字、数字、ピリオド、ハイフンだけを64文字以内で使えます。",
                nameof(value));
        }
    }

    /// <summary>
    /// 型識別子を検証し、規約に合わない場合はArgumentExceptionを投げる。ParamNameはvalue。
    /// </summary>
    public static void ValidateTypeIdentifier(string value)
    {
        if (!IsValidTypeIdentifier(value))
        {
            throw new ArgumentException(
                "型識別子は英字で始まり、英字、数字、アンダースコア、ピリオド、ハイフンだけを64文字以内で使えます。",
                nameof(value));
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9.-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex PluginIdentifierPattern();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex TypeIdentifierPattern();
}

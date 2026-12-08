using System;
using System.Text.RegularExpressions;

namespace Metasia.Editor.Plugin;

/// <summary>
/// プラグイン識別子と型識別子の規約。
/// </summary>
public static partial class PluginIdentifierRules
{
    public const int MaxPluginIdentifierLength = 64;

    public const int MaxTypeIdentifierLength = 64;

    public static bool IsValidPluginIdentifier(string? value)
    {
        return value is not null
            && value.Length <= MaxPluginIdentifierLength
            && PluginIdentifierPattern().IsMatch(value)
            && !value.EndsWith('.')
            && !value.EndsWith('-')
            && !value.Contains("..");
    }

    public static bool IsValidTypeIdentifier(string? value)
    {
        return value is not null
            && value.Length <= MaxTypeIdentifierLength
            && TypeIdentifierPattern().IsMatch(value)
            && !value.EndsWith('.')
            && !value.EndsWith('-')
            && !value.Contains("..");
    }

    public static void ValidatePluginIdentifier(string value)
    {
        if (!IsValidPluginIdentifier(value))
        {
            throw new ArgumentException(
                "プラグイン識別子は英小文字で始まり、英小文字、数字、ピリオド、ハイフンだけを64文字以内で使えます。",
                nameof(value));
        }
    }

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

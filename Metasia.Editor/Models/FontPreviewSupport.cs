using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using SkiaSharp;

namespace Metasia.Editor.Models;

/// <summary>
/// フォント名をそのフォント自身で表示できるか判定する
/// </summary>
public static class FontPreviewSupport
{
    /// <summary>
    /// ASCIIを記号へ割り当てるフォント。グリフは存在するため文字の有無だけでは判定できない
    /// </summary>
    private static readonly HashSet<string> SymbolFontNames = new(StringComparer.CurrentCultureIgnoreCase)
    {
        "D050000L",
        "Standard Symbols PS",
        "Symbol",
        "Wingdings",
        "Wingdings 2",
        "Wingdings 3",
        "Webdings",
        "Marlett",
        "Zapf Dingbats",
    };

    private static readonly ConcurrentDictionary<string, bool> Cache = new(StringComparer.CurrentCultureIgnoreCase);

    /// <summary>
    /// 指定したフォントでフォント名を読める形で描画できるか
    /// </summary>
    public static bool CanRenderName(string familyName)
    {
        if (string.IsNullOrWhiteSpace(familyName))
        {
            return false;
        }

        if (SymbolFontNames.Contains(familyName))
        {
            return false;
        }

        return Cache.GetOrAdd(familyName, static name =>
        {
            try
            {
                using var typeface = SKTypeface.FromFamilyName(name);
                if (typeface is null)
                {
                    return false;
                }

                return typeface.ContainsGlyphs(name);
            }
            catch
            {
                return false;
            }
        });
    }
}

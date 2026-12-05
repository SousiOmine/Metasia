using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Metasia.Core.Objects.Parameters;

namespace Metasia.Editor.Services;

public class FontCatalogService : IFontCatalogService
{
    /// <summary>
    /// 最近使ったフォントとして保持する件数
    /// </summary>
    public const int MaxRecentFonts = 5;

    private IReadOnlyList<string>? _cachedFonts;
    private readonly List<string> _recentFonts = new();
    private readonly object _lock = new();

    public IReadOnlyList<string> GetInstalledFonts()
    {
        if (_cachedFonts is not null)
        {
            return _cachedFonts;
        }

        lock (_lock)
        {
            if (_cachedFonts is not null)
            {
                return _cachedFonts;
            }

            var fonts = FontManager.Current.SystemFonts
                .Select(font => font.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var defaultFont = MetaFontParam.Default.FamilyName;
            if (!fonts.Any(name => string.Equals(name, defaultFont, StringComparison.CurrentCultureIgnoreCase)))
            {
                fonts.Insert(0, defaultFont);
            }

            _cachedFonts = fonts;
            return _cachedFonts;
        }
    }

    public IReadOnlyList<string> GetRecentFonts()
    {
        lock (_lock)
        {
            return _recentFonts.ToArray();
        }
    }

    public void RegisterRecentFont(string familyName)
    {
        if (string.IsNullOrWhiteSpace(familyName))
        {
            return;
        }

        string trimmed = familyName.Trim();
        lock (_lock)
        {
            _recentFonts.RemoveAll(name => string.Equals(name, trimmed, StringComparison.CurrentCultureIgnoreCase));
            _recentFonts.Insert(0, trimmed);

            if (_recentFonts.Count > MaxRecentFonts)
            {
                _recentFonts.RemoveRange(MaxRecentFonts, _recentFonts.Count - MaxRecentFonts);
            }
        }
    }
}

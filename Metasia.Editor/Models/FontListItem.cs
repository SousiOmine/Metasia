using Avalonia.Media;

namespace Metasia.Editor.Models;

/// <summary>
/// フォント選択の1項目。項目名をそのフォント自身で描画するためにFontFamilyを保持する。
/// 最近使ったフォントと通常一覧では同じフォント名でも別の項目として扱う。
/// </summary>
public sealed class FontListItem
{
    public string Name { get; }

    /// <summary>
    /// そのフォント自身のFontFamily
    /// </summary>
    public FontFamily FontFamily { get; }

    /// <summary>
    /// フォント名の描画に使うFontFamily。名前を描画できないフォントでは既定フォントになる
    /// </summary>
    public FontFamily PreviewFontFamily { get; }

    public bool IsSeparator { get; }
    public bool IsHeader { get; }
    public bool IsRecent { get; }

    /// <summary>
    /// ComboBoxで選択できる項目かどうか
    /// </summary>
    public bool IsSelectable => !IsSeparator && !IsHeader;

    /// <summary>
    /// フォント名を表示する項目かどうか
    /// </summary>
    public bool IsFont => !IsSeparator && !IsHeader;

    public FontListItem(string name, bool isRecent = false)
    {
        Name = name;
        FontFamily = new FontFamily(name);
        PreviewFontFamily = FontPreviewSupport.CanRenderName(name) ? FontFamily : FontFamily.Default;
        IsRecent = isRecent;
    }

    private FontListItem()
    {
        Name = string.Empty;
        FontFamily = FontFamily.Default;
        PreviewFontFamily = FontFamily.Default;
        IsSeparator = true;
    }

    private FontListItem(bool isHeader)
    {
        Name = string.Empty;
        FontFamily = FontFamily.Default;
        PreviewFontFamily = FontFamily.Default;
        IsHeader = isHeader;
    }

    /// <summary>
    /// 最近使ったフォントの見出し
    /// </summary>
    public static FontListItem Header { get; } = new(true);

    /// <summary>
    /// 最近使ったフォントと通常一覧の区切り
    /// </summary>
    public static FontListItem Separator { get; } = new();
}

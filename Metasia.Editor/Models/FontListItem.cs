using Avalonia.Media;

namespace Metasia.Editor.Models;

/// <summary>
/// フォント選択の1項目。項目名をそのフォント自身で描画するためにFontFamilyを保持する。
/// </summary>
public sealed class FontListItem
{
    public string Name { get; }
    public FontFamily FontFamily { get; }

    public FontListItem(string name)
    {
        Name = name;
        FontFamily = new FontFamily(name);
    }
}

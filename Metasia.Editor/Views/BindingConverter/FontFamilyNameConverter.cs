using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Metasia.Editor.Views.BindingConverter;

/// <summary>
/// フォントファミリ名の文字列をFontFamilyへ変換する。
/// フォント選択肢をそのフォント自身で描画するために使用する。
/// </summary>
public class FontFamilyNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string familyName && !string.IsNullOrWhiteSpace(familyName))
        {
            return new FontFamily(familyName);
        }

        return FontFamily.Default;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

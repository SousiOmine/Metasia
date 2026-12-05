using SkiaSharp;

namespace Metasia.Core.Media;

public class ImageFileAccessorResult
{
    public bool IsSuccessful { get; set; } = false;

    /// <summary>
    /// 読み込みに失敗した理由。取得できなかった場合はnull。
    /// </summary>
    public string? ErrorMessage { get; set; }
    public SKImage? Image { get; set; } = null;
}

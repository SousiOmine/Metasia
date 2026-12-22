namespace Metasia.Editor.Abstractions.Rendering;

/// <summary>
/// <see cref="IRenderService.RenderFrameAsync"/>の描画設定。
/// WidthとHeightは両方指定するか両方省略する。省略した場合はプロジェクト解像度で描画する。
/// </summary>
public sealed class RenderFrameOptions
{
    /// <summary>
    /// 出力画像の幅。1以上、プロジェクト解像度以下である必要がある。
    /// Heightと両方指定するか両方省略する。
    /// </summary>
    public int? Width { get; init; }

    /// <summary>
    /// 出力画像の高さ。1以上、プロジェクト解像度以下である必要がある。
    /// Widthと両方指定するか両方省略する。
    /// </summary>
    public int? Height { get; init; }
}

using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using SkiaSharp;

namespace Metasia.Editor.Abstractions.Rendering;

/// <summary>
/// プラグインが現在開いているプロジェクトのタイムラインを描画し、画像として取得するためのAPI。
/// 呼び出しはUIスレッドで行う。返されたSKImageは呼び出し側がDisposeする。
/// 同時に複数回呼ばれた場合はホストが順番に描画する。
/// 描画中にタイムラインが編集されると、結果には編集前後の状態が混ざることがある。
/// </summary>
public interface IRenderService
{
    /// <summary>
    /// 指定したタイムラインの指定フレームを描画し、呼び出し時点の新しい画像を返す。
    /// 入れ子のタイムライン参照、有効状態、エフェクト、登録済みのメディアアクセサーを反映する。
    /// 背景は黒、画素形式はRGBA8888の乗算済みアルファになる。
    /// </summary>
    /// <param name="timeline">描画するタイムライン。現在のプロジェクトに含まれている必要がある</param>
    /// <param name="frame">タイムライン先頭を0とする絶対フレーム。0以上である必要がある</param>
    /// <param name="options">出力解像度の指定。nullの場合はプロジェクト解像度で描画する</param>
    /// <param name="cancellationToken">待機と描画を中断するためのトークン</param>
    /// <returns>描画結果の画像。呼び出し側がDisposeする</returns>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、またはプロジェクトが開かれていない場合</exception>
    /// <exception cref="ArgumentNullException">timelineがnullの場合</exception>
    /// <exception cref="ArgumentOutOfRangeException">frameが負の値、または出力解像度がプロジェクト解像度を超えるか0以下の場合</exception>
    /// <exception cref="ArgumentException">timelineが現在のプロジェクトに含まれていない場合、またはWidthとHeightの片方だけを指定した場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task<SKImage> RenderFrameAsync(
        TimelineObject timeline,
        int frame,
        RenderFrameOptions? options = null,
        CancellationToken cancellationToken = default);
}

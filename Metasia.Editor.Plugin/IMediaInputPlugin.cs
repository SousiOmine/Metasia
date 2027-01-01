using Metasia.Core.Media;

namespace Metasia.Editor.Plugin;

/// <summary>
/// 画像、動画、音声ファイルを読み込むプラグイン。
/// 取得は描画、プレビュー、書き出しから呼ばれるため、複数のスレッドから同時に呼ばれても問題ないように実装する。
/// </summary>
public interface IMediaInputPlugin : IEditorPlugin, IImageFileAccessor, IVideoFileAccessor, IAudioFileAccessor
{
}

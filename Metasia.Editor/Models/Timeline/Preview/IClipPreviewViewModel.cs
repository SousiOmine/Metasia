namespace Metasia.Editor.Models.Timeline.Preview;

/// <summary>
/// クリップ内に表示するプレビューの共通インターフェース。
/// 音声波形や動画サムネイルなど、クリップ種別ごとの実装を差し替える。
/// </summary>
public interface IClipPreviewViewModel
{
    /// <summary>
    /// 表示に必要なデータの読み込みを開始する。初回だけ実際に読み込む。
    /// </summary>
    void EnsureLoaded();

    /// <summary>
    /// クリップの長さや位置が変わったときに表示範囲を更新する。
    /// </summary>
    void OnClipChanged();
}

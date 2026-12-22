using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Abstractions.Editing;

/// <summary>
/// <see cref="IEditingService.Edit"/>のコールバック内で使う編集操作。
/// 操作の呼び出し時点で対象を検証し、実際の変更はEditのコールバックが正常に終わったときにまとめて反映する。
/// コールバックの外で呼び出すとInvalidOperationExceptionを投げる。
/// </summary>
public interface IEditSession
{
    /// <summary>
    /// レイヤーへクリップを追加する。
    /// Idが空のクリップには呼び出し時にIdを割り当てる。
    /// </summary>
    /// <param name="layer">追加先のレイヤー。現在のタイムラインに属している必要がある</param>
    /// <param name="clip">追加するクリップ</param>
    /// <returns>追加したクリップ。引数で渡したインスタンスをそのまま返す</returns>
    ClipObject AddClip(LayerObject layer, ClipObject clip);

    /// <summary>
    /// 型IDからクリップを生成してレイヤーへ追加する。
    /// 型IDはTypeRegistryに登録されたものを使う。
    /// 生成したクリップには新しいIdを割り当て、開始フレームと終了フレームを設定する。
    /// </summary>
    /// <param name="layer">追加先のレイヤー。現在のタイムラインに属している必要がある</param>
    /// <param name="typeId">生成するクリップの型ID。例: metasia/core:Text</param>
    /// <param name="startFrame">開始フレーム</param>
    /// <param name="endFrame">終了フレーム</param>
    /// <returns>生成して追加したクリップ</returns>
    ClipObject AddClip(LayerObject layer, string typeId, int startFrame, int endFrame);

    /// <summary>
    /// 現在のタイムラインからクリップを削除する。
    /// </summary>
    /// <param name="clips">削除するクリップ。現在のタイムラインに属している必要がある</param>
    void RemoveClips(IEnumerable<ClipObject> clips);

    /// <summary>
    /// クリップを指定したレイヤーとフレームへ移動する。
    /// </summary>
    /// <param name="moves">移動するクリップと移動先</param>
    void MoveClips(IEnumerable<ClipMove> moves);

    /// <summary>
    /// クリップの開始フレームと終了フレームを変更する。
    /// </summary>
    /// <param name="clip">対象のクリップ。現在のタイムラインに属している必要がある</param>
    /// <param name="newStartFrame">新しい開始フレーム</param>
    /// <param name="newEndFrame">新しい終了フレーム</param>
    void ResizeClip(ClipObject clip, int newStartFrame, int newEndFrame);

    /// <summary>
    /// クリップを指定したフレームで分割する。
    /// 分割できるのは開始フレームより後、終了フレームより前のフレームだけである。
    /// </summary>
    /// <param name="clips">分割するクリップ。現在のタイムラインに属している必要がある</param>
    /// <param name="splitFrame">分割するフレーム</param>
    void SplitClips(IEnumerable<ClipObject> clips, int splitFrame);

    /// <summary>
    /// クリップを有効にするか無効にするかを変更する。
    /// </summary>
    /// <param name="clips">対象のクリップ。現在のタイムラインに属している必要がある</param>
    /// <param name="isActive">変更後の有効状態</param>
    void SetClipsActive(IEnumerable<ClipObject> clips, bool isActive);

    /// <summary>
    /// プロジェクトへタイムラインを追加する。プロジェクトが開かれている必要がある。
    /// </summary>
    /// <param name="timeline">追加するタイムライン。プロジェクトに含まれていない必要がある</param>
    void AddTimeline(TimelineObject timeline);

    /// <summary>
    /// プロジェクトからタイムラインを削除する。プロジェクトが開かれている必要がある。
    /// </summary>
    /// <param name="timeline">削除するタイムライン。プロジェクトに含まれている必要がある</param>
    void RemoveTimeline(TimelineObject timeline);
}

using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Editor.Abstractions.Timelines;

/// <summary>
/// プラグインがタイムラインの内容を検索して読むためのAPI。
/// タイムラインの内容はエディタのUIスレッドで更新されるため、検索はUIスレッドで行う。
/// フレームはタイムラインの先頭を0とする絶対フレームで扱う。
/// 結果に含まれるTimeline、Layer、Clipはプロジェクト本体のオブジェクトへの参照であり、スナップショットではない。
/// 変更はIEditingServiceを通して行う。
/// </summary>
public interface ITimelineService
{
    /// <summary>
    /// 指定したタイムラインから、指定したフレーム範囲に重なるクリップを検索する。
    /// 範囲の両端を含む。有効状態が無効のレイヤーとクリップも対象にする。
    /// 結果はタイムラインのレイヤーの並び順、レイヤー内のクリップの格納順で返す。
    /// </summary>
    /// <param name="timeline">検索するタイムライン。現在のプロジェクトに含まれている必要がある</param>
    /// <param name="startFrame">検索する範囲の開始フレーム。0以上でendFrame以下である必要がある</param>
    /// <param name="endFrame">検索する範囲の終了フレーム</param>
    /// <param name="predicate">追加の絞り込み条件。nullの場合は範囲に重なるすべてのクリップ</param>
    /// <returns>条件に一致したクリップの場所の一覧</returns>
    /// <exception cref="ArgumentNullException">timelineがnullの場合</exception>
    /// <exception cref="ArgumentOutOfRangeException">startFrameが負の値か、endFrameがstartFrameより小さい場合</exception>
    /// <exception cref="InvalidOperationException">プロジェクトが開かれていない場合</exception>
    /// <exception cref="ArgumentException">timelineが現在のプロジェクトに含まれていない場合</exception>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合</exception>
    IReadOnlyList<ClipLocation> FindClips(TimelineObject timeline, int startFrame, int endFrame, Func<ClipObject, bool>? predicate = null);
}

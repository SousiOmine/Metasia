using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Render;
using Metasia.Core.Sounds;

namespace Metasia.Editor.Abstractions.Editing;

/// <summary>
/// <see cref="IEditingService.Edit"/>と<see cref="IEditingService.PreviewEdit"/>のコールバック内で使う編集操作。
/// 操作は呼び出し時点で対象を検証してすぐに実行し、モデルへ反映する。
/// コールバックが例外で終了した場合や、Editの終了時にまとめて失敗した場合は、記録済みの操作を逆順に巻き戻す。
/// コールバックの中では、それまでの操作による変更が反映済みの状態を読める。
/// コールバックの外で呼び出すとInvalidOperationExceptionを投げる。
/// </summary>
public interface IEditSession
{
    /// <summary>
    /// レイヤーへクリップを追加する。
    /// Idが空のクリップには呼び出し時にIdを割り当てる。
    /// 追加するクリップの範囲がレイヤーの他のクリップと重なる場合は拒否する。
    /// </summary>
    /// <param name="layer">追加先のレイヤー。現在のタイムラインに属している必要がある</param>
    /// <param name="clip">追加するクリップ</param>
    /// <returns>追加したクリップ。引数で渡したインスタンスをそのまま返す</returns>
    ClipObject AddClip(LayerObject layer, ClipObject clip);

    /// <summary>
    /// 型IDからクリップを生成してレイヤーへ追加する。
    /// 型IDは型カタログに登録されたものを使う。例: metasia/core:Text
    /// 生成したクリップには新しいIdを割り当て、開始フレームと終了フレームを設定する。
    /// </summary>
    /// <param name="layer">追加先のレイヤー。現在のタイムラインに属している必要がある</param>
    /// <param name="typeId">生成するクリップの型ID</param>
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
    /// 移動後の範囲が移動先レイヤーの他のクリップ、または同時に移動する別のクリップと重なる場合は拒否する。
    /// </summary>
    /// <param name="moves">移動するクリップと移動先</param>
    void MoveClips(IEnumerable<ClipMove> moves);

    /// <summary>
    /// クリップの開始フレームと終了フレームを変更する。
    /// 新しい範囲が同じレイヤーの他のクリップと重なる場合は拒否する。1フレームのクリップは許す。
    /// </summary>
    /// <param name="clip">対象のクリップ。現在のタイムラインに属している必要がある</param>
    /// <param name="newStartFrame">新しい開始フレーム</param>
    /// <param name="newEndFrame">新しい終了フレーム</param>
    void ResizeClip(ClipObject clip, int newStartFrame, int newEndFrame);

    /// <summary>
    /// 隣接する2つのクリップの境界を動かすロールエディットを行う。
    /// 2つの新しい範囲は現在のモデルに対して有効で、互いに重ならず、同じレイヤーの他のクリップとも重ならない必要がある。
    /// </summary>
    /// <param name="clip">対象のクリップ。現在のタイムラインに属している必要がある</param>
    /// <param name="newStartFrame">対象のクリップの新しい開始フレーム</param>
    /// <param name="newEndFrame">対象のクリップの新しい終了フレーム</param>
    /// <param name="adjacentClip">隣接するクリップ。clipと同じレイヤーに属している必要がある</param>
    /// <param name="adjacentNewStartFrame">隣接するクリップの新しい開始フレーム</param>
    /// <param name="adjacentNewEndFrame">隣接するクリップの新しい終了フレーム</param>
    void RollEditClips(ClipObject clip, int newStartFrame, int newEndFrame, ClipObject adjacentClip, int adjacentNewStartFrame, int adjacentNewEndFrame);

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
    /// ルートタイムラインは削除できない。
    /// </summary>
    /// <param name="timeline">削除するタイムライン。プロジェクトに含まれている必要がある</param>
    void RemoveTimeline(TimelineObject timeline);

    /// <summary>
    /// 文字列プロパティの値を変更する。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditablePropertyの識別子</param>
    /// <param name="value">新しい値</param>
    void SetString(IMetasiaObject owner, string propertyIdentifier, string value);

    /// <summary>
    /// 真偽値プロパティの値を変更する。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditablePropertyの識別子</param>
    /// <param name="value">新しい値</param>
    void SetBool(IMetasiaObject owner, string propertyIdentifier, bool value);

    /// <summary>
    /// 色プロパティの値を変更する。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditablePropertyの識別子</param>
    /// <param name="value">新しい値</param>
    void SetColor(IMetasiaObject owner, string propertyIdentifier, ColorRgb8 value);

    /// <summary>
    /// フォントプロパティの値を変更する。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditablePropertyの識別子</param>
    /// <param name="value">新しい値</param>
    void SetFont(IMetasiaObject owner, string propertyIdentifier, MetaFontParam value);

    /// <summary>
    /// 対象レイヤー指定プロパティの値を変更する。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditablePropertyの識別子</param>
    /// <param name="value">新しい値</param>
    void SetLayerTarget(IMetasiaObject owner, string propertyIdentifier, LayerTarget value);

    /// <summary>
    /// MetaDoubleParamの値を変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="value">新しい値</param>
    void SetDoubleParamValue(MetaDoubleParam param, double value);

    /// <summary>
    /// MetaIntParamの値を変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="value">新しい値</param>
    void SetIntParamValue(MetaIntParam param, int value);

    /// <summary>
    /// MetaEnumParamの選択インデックスを変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="selectedIndex">新しい選択インデックス</param>
    void SetEnumParamIndex(MetaEnumParam param, int selectedIndex);

    /// <summary>
    /// BlendModeParamの値を変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="value">新しい値</param>
    void SetBlendMode(BlendModeParam param, BlendModeKind value);

    /// <summary>
    /// MediaPathのファイル名とディレクトリを変更する。
    /// </summary>
    /// <param name="target">変更するMediaPath</param>
    /// <param name="newPath">変更後のファイル名とディレクトリを持つMediaPath</param>
    void SetMediaPath(MediaPath target, MediaPath newPath);

    /// <summary>
    /// MetaNumberParamの点の値を変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="point">対象の点。paramに含まれている必要がある</param>
    /// <param name="value">新しい値</param>
    void SetNumberPointValue(MetaNumberParam<double> param, CoordPoint point, double value);

    /// <summary>
    /// MetaNumberParamの点のフレームを変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="point">対象の点。paramに含まれている必要がある</param>
    /// <param name="frame">新しいフレーム</param>
    void MoveNumberPoint(MetaNumberParam<double> param, CoordPoint point, int frame);

    /// <summary>
    /// MetaNumberParamの中間点を追加する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="point">追加する点。同じIdの点がparamに含まれていない必要がある</param>
    void AddNumberPoint(MetaNumberParam<double> param, CoordPoint point);

    /// <summary>
    /// MetaNumberParamの中間点を削除する。始点と終点は削除できない。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="point">削除する中間点。paramに含まれている必要がある</param>
    void RemoveNumberPoint(MetaNumberParam<double> param, CoordPoint point);

    /// <summary>
    /// MetaNumberParamの点の補間ロジックを変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="point">対象の点。paramに含まれている必要がある</param>
    /// <param name="interpolationLogic">新しい補間ロジック</param>
    void SetNumberPointInterpolation(MetaNumberParam<double> param, CoordPoint point, InterpolationLogicBase interpolationLogic);

    /// <summary>
    /// MetaNumberParamの移動の有効状態を変更する。
    /// </summary>
    /// <param name="param">対象のパラメータ</param>
    /// <param name="isMovable">変更後の有効状態</param>
    void SetNumberParamMovable(MetaNumberParam<double> param, bool isMovable);

    /// <summary>
    /// 視覚エフェクトを対象へ追加する。
    /// </summary>
    /// <param name="target">追加先のオブジェクト</param>
    /// <param name="effect">追加するエフェクト。まだ追加されていない必要がある</param>
    void AddVisualEffect(IRenderable target, VisualEffectBase effect);

    /// <summary>
    /// 視覚エフェクトを対象から削除する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">削除するエフェクト。targetに含まれている必要がある</param>
    void RemoveVisualEffect(IRenderable target, VisualEffectBase effect);

    /// <summary>
    /// 視覚エフェクトの順序を変更する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">移動するエフェクト。targetに含まれている必要がある</param>
    /// <param name="newIndex">移動後のインデックス</param>
    void MoveVisualEffect(IRenderable target, VisualEffectBase effect, int newIndex);

    /// <summary>
    /// 視覚エフェクトの有効状態を変更する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">対象のエフェクト。targetに含まれている必要がある</param>
    /// <param name="isActive">変更後の有効状態</param>
    void SetVisualEffectActive(IRenderable target, VisualEffectBase effect, bool isActive);

    /// <summary>
    /// 型IDから視覚エフェクトを生成して対象へ追加する。
    /// 型IDは型カタログに登録されたものを使う。例: metasia/core:FlipEffect
    /// 生成したエフェクトには新しいIdを割り当てる。
    /// </summary>
    /// <param name="target">追加先のオブジェクト</param>
    /// <param name="typeId">生成する視覚エフェクトの型ID</param>
    /// <returns>生成して追加したエフェクト</returns>
    VisualEffectBase AddVisualEffect(IRenderable target, string typeId);

    /// <summary>
    /// 音声エフェクトを対象へ追加する。
    /// </summary>
    /// <param name="target">追加先のオブジェクト</param>
    /// <param name="effect">追加するエフェクト。まだ追加されていない必要がある</param>
    void AddAudioEffect(IAudible target, AudioEffectBase effect);

    /// <summary>
    /// 音声エフェクトを対象から削除する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">削除するエフェクト。targetに含まれている必要がある</param>
    void RemoveAudioEffect(IAudible target, AudioEffectBase effect);

    /// <summary>
    /// 音声エフェクトの順序を変更する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">移動するエフェクト。targetに含まれている必要がある</param>
    /// <param name="newIndex">移動後のインデックス</param>
    void MoveAudioEffect(IAudible target, AudioEffectBase effect, int newIndex);

    /// <summary>
    /// 音声エフェクトの有効状態を変更する。
    /// </summary>
    /// <param name="target">エフェクトが属するオブジェクト</param>
    /// <param name="effect">対象のエフェクト。targetに含まれている必要がある</param>
    /// <param name="isActive">変更後の有効状態</param>
    void SetAudioEffectActive(IAudible target, AudioEffectBase effect, bool isActive);

    /// <summary>
    /// 型IDから音声エフェクトを生成して対象へ追加する。
    /// 型IDは型カタログに登録されたものを使う。例: metasia/core:VolumeFadeEffect
    /// 生成したエフェクトには新しいIdを割り当てる。
    /// </summary>
    /// <param name="target">追加先のオブジェクト</param>
    /// <param name="typeId">生成する音声エフェクトの型ID</param>
    /// <returns>生成して追加したエフェクト</returns>
    AudioEffectBase AddAudioEffect(IAudible target, string typeId);

    /// <summary>
    /// タイムラインへレイヤーを追加する。
    /// </summary>
    /// <param name="timeline">追加先のタイムライン。プロジェクトに含まれている必要がある</param>
    /// <param name="layer">追加するレイヤー。まだタイムラインに含まれていない必要がある</param>
    void AddLayer(TimelineObject timeline, LayerObject layer);

    /// <summary>
    /// レイヤーの有効状態を変更する。
    /// </summary>
    /// <param name="layer">対象のレイヤー。現在のタイムラインに属している必要がある</param>
    /// <param name="isActive">変更後の有効状態</param>
    void SetLayerActive(LayerObject layer, bool isActive);

    /// <summary>
    /// タイムラインの選択範囲を変更する。
    /// </summary>
    /// <param name="timeline">対象のタイムライン</param>
    /// <param name="startFrame">選択範囲の開始フレーム</param>
    /// <param name="endFrame">選択範囲の終了フレーム</param>
    void SetTimelineSelectionRange(TimelineObject timeline, int startFrame, int endFrame);
}

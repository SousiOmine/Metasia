using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Objects.AudioEffects;

namespace Metasia.Editor.Abstractions.Types;

/// <summary>
/// 組み込み型とプラグイン型を共通に扱う型カタログ。
/// 型IDは「プレフィックス:識別子」で、組み込み型はmetasia/core、プラグイン型はプラグイン識別子を使う。
/// 一覧と生成は複数のスレッドから呼べる。
/// </summary>
public interface ITypeCatalog
{
    /// <summary>
    /// 登録されているすべての型の情報を型IDの昇順で返す。
    /// </summary>
    IReadOnlyList<TypeCatalogEntry> GetTypes();

    /// <summary>
    /// 指定した種類の型の情報を型IDの昇順で返す。
    /// </summary>
    /// <param name="kind">取得する型の種類</param>
    IReadOnlyList<TypeCatalogEntry> GetTypes(TypeKind kind);

    /// <summary>
    /// 型IDに一致する型の情報を返す。見つからない場合はnull。
    /// </summary>
    /// <param name="typeId">型ID</param>
    TypeCatalogEntry? Find(string typeId);

    /// <summary>
    /// 型IDからクリップを生成する。生成したクリップには新しいIdが割り当てられる。
    /// </summary>
    /// <param name="typeId">クリップ型の型ID</param>
    /// <exception cref="ArgumentException">型IDが未登録か、クリップ型ではない場合</exception>
    /// <exception cref="InvalidOperationException">インスタンスを生成できなかった場合</exception>
    ClipObject CreateClip(string typeId);

    /// <summary>
    /// 型IDから視覚エフェクトを生成する。生成したエフェクトには新しいIdが割り当てられる。
    /// </summary>
    /// <param name="typeId">視覚エフェクト型の型ID</param>
    /// <exception cref="ArgumentException">型IDが未登録か、視覚エフェクト型ではない場合</exception>
    /// <exception cref="InvalidOperationException">インスタンスを生成できなかった場合</exception>
    VisualEffectBase CreateVisualEffect(string typeId);

    /// <summary>
    /// 型IDから音声エフェクトを生成する。生成したエフェクトには新しいIdが割り当てられる。
    /// </summary>
    /// <param name="typeId">音声エフェクト型の型ID</param>
    /// <exception cref="ArgumentException">型IDが未登録か、音声エフェクト型ではない場合</exception>
    /// <exception cref="InvalidOperationException">インスタンスを生成できなかった場合</exception>
    AudioEffectBase CreateAudioEffect(string typeId);
}

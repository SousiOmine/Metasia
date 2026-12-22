using Metasia.Core.Objects;

namespace Metasia.Editor.Abstractions.Properties;

/// <summary>
/// プラグインがオブジェクトの編集可能なプロパティを読み取るAPI。
/// 対象はEditableProperty属性を持つプロパティで、クリップ・エフェクトを含む任意のIMetasiaObjectを扱う。
/// 値は呼び出し時点の複製で、返した値を変更してもモデルには反映されない。
/// ただしPropertyValueKind.Otherの値は複製できないため元のインスタンスを返す。
/// モデルはUIスレッドで更新されるため、呼び出しはUIスレッドで行う。UIスレッド以外から呼ぶとInvalidOperationExceptionを投げる。
/// </summary>
public interface IPropertyService
{
    /// <summary>
    /// 指定したオブジェクトの編集可能なプロパティの一覧を、取得時点の値の複製付きで返す。
    /// 一覧の順序は保証しない。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <returns>編集可能なプロパティの一覧</returns>
    /// <exception cref="ArgumentNullException">ownerがnullの場合</exception>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合</exception>
    IReadOnlyList<EditablePropertySnapshot> GetEditableProperties(IMetasiaObject owner);

    /// <summary>
    /// 指定した識別子の編集可能なプロパティを、取得時点の値の複製付きで返す。
    /// 見つからない場合はnull。
    /// </summary>
    /// <param name="owner">プロパティを持つオブジェクト</param>
    /// <param name="propertyIdentifier">EditableProperty属性の識別子</param>
    /// <exception cref="ArgumentNullException">ownerがnullの場合</exception>
    /// <exception cref="ArgumentException">propertyIdentifierが空の場合</exception>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合</exception>
    EditablePropertySnapshot? FindEditableProperty(IMetasiaObject owner, string propertyIdentifier);
}

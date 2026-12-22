namespace Metasia.Editor.Abstractions.Properties;

/// <summary>
/// 編集可能なプロパティの値の種類。
/// </summary>
public enum PropertyValueKind
{
    /// <summary>文字列</summary>
    String,
    /// <summary>真偽値</summary>
    Bool,
    /// <summary>色</summary>
    Color,
    /// <summary>フォント</summary>
    Font,
    /// <summary>対象レイヤー指定</summary>
    LayerTarget,
    /// <summary>double型パラメータ</summary>
    DoubleParam,
    /// <summary>int型パラメータ</summary>
    IntParam,
    /// <summary>列挙型パラメータ</summary>
    EnumParam,
    /// <summary>描画の合成モード</summary>
    BlendMode,
    /// <summary>メディアのパス</summary>
    MediaPath,
    /// <summary>キーフレームを持つ数値パラメータ</summary>
    NumberParam,
    /// <summary>上記以外の型。値を複製できないため元のインスタンスを返す</summary>
    Other
}

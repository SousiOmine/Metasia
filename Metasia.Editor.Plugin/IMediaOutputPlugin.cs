using Avalonia.Controls;
using Metasia.Core.Encode;

namespace Metasia.Editor.Plugin;

/// <summary>
/// メディアを書き出すプラグイン。
/// </summary>
public interface IMediaOutputPlugin : IEditorPlugin
{
    /// <summary>
    /// エンコーダーの名前として表示する文字列
    /// </summary>
    string Name { get; }

    /// <summary>
    /// サポートするファイル拡張子の配列 *.mp4, *.png, *.avi など
    /// </summary>
    string[] SupportedExtensions { get; }

    /// <summary>
    /// 出力ウィンドウごとの設定オブジェクトを生成する。
    /// 呼び出すたびに独立したインスタンスを返すこと。
    /// </summary>
    IMediaOutputSettings CreateSettings();

    /// <summary>
    /// 設定オブジェクトを編集するViewを生成する。設定UIを持たない場合はnullを返す。
    /// 呼び出すたびに新しいViewを返すこと。
    /// </summary>
    Control? CreateSettingsView(IMediaOutputSettings settings);

    /// <summary>
    /// エンコード開始時に出力セッションを生成する。
    /// 実装はこの時点で設定値を複製し、以後の設定変更が実行中のエンコードへ影響しないようにすること。
    /// </summary>
    IMediaOutputSession CreateSession(IMediaOutputSettings settings);
}

/// <summary>
/// 出力プラグインの設定を表す不透明なハンドル。
/// 中身はプラグインが定義し、エディタは値を読み書きせずViewとセッションへ渡すだけ。
/// 永続化するかどうかもプラグインが決める。
/// </summary>
public interface IMediaOutputSettings
{
}

/// <summary>
/// 1回のエンコードに対応する出力セッション。
/// エンコード開始時に生成され、完了・失敗・キャンセルの後に破棄される。
/// </summary>
public interface IMediaOutputSession : IAsyncDisposable
{
    /// <summary>
    /// このセッションに紐づくエンコーダーを生成する。
    /// </summary>
    EncoderBase CreateEncoderInstance();
}

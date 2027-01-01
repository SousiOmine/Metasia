using Avalonia.Controls;

namespace Metasia.Editor.Plugin;

/// <summary>
/// 設定ウィンドウを持つプラグイン。IEditorPluginを実装するクラスに追加で実装する。
/// </summary>
public interface IPluginSettingsProvider
{
    /// <summary>
    /// 設定メニューに表示する名前。
    /// </summary>
    string SettingsDisplayName { get; }

    /// <summary>
    /// 設定ウィンドウを生成する。UIスレッドから呼ばれる。呼び出すたびに新しいWindowを返す。
    /// </summary>
    Window CreateSettingsWindow();
}

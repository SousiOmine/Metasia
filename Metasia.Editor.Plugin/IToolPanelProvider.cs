namespace Metasia.Editor.Plugin;

/// <summary>
/// ツールパネルを提供するプラグイン。IEditorPluginを実装するクラスに追加で実装する。
/// ツールパネルはホストが編集画面のペインへ配置する。配置先はホストが決め、プラグインから指定することはできない。
/// </summary>
public interface IToolPanelProvider
{
    /// <summary>
    /// プラグインが提供するツールパネルの定義を返す。
    /// 取得は起動時のプラグイン読み込みが終わった後に1回だけ行う。
    /// </summary>
    IEnumerable<ToolPanelDefinition> GetToolPanels();
}

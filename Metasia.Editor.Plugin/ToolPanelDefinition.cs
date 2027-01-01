using Avalonia.Controls;
using Avalonia.Media;

namespace Metasia.Editor.Plugin;

/// <summary>
/// ツールパネルの定義。ツールパネルは編集画面のペインのタブとして表示される。
/// 配置先のペインはホストが決め、プラグインから指定することはできない。現在は左ペインに表示される。
/// プラグインは<see cref="IToolPanelProvider.GetToolPanels"/>からこの定義を返す。
/// </summary>
public sealed class ToolPanelDefinition
{
    /// <summary>
    /// パネルの定義を作成する。
    /// </summary>
    /// <param name="id">パネルを識別するID。<see cref="IToolPanelProvider.GetToolPanels"/>が返す複数の定義の間で一意にすること。並び順の設定にはこのIDが保存されるため、変更すると保存済みの並び順を引き継げない。</param>
    /// <param name="title">パネルの名前。アイコンを省略したときは、この文字列の先頭1文字を大文字化してタブに表示する。<paramref name="tooltip"/>を省略した場合はツールチップにも使われる。</param>
    /// <param name="createView">タブを初めて開いたときにパネルの内容を生成する処理。呼び出し条件は<see cref="CreateView"/>に記載する。</param>
    /// <param name="tooltip">タブに表示するツールチップ。nullまたは空白の場合は<paramref name="title"/>と同じ文字列になる。</param>
    /// <param name="icon">タブに表示するアイコン。省略した場合は<paramref name="title"/>の先頭1文字を大文字化して表示する。</param>
    public ToolPanelDefinition(
        string id,
        string title,
        Func<Control> createView,
        string? tooltip = null,
        Geometry? icon = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(createView);

        Id = id;
        Title = title;
        Tooltip = string.IsNullOrWhiteSpace(tooltip) ? title : tooltip;
        Icon = icon;
        CreateView = createView;
    }

    /// <summary>パネルを識別するID。</summary>
    public string Id { get; }

    /// <summary>パネルの名前。</summary>
    public string Title { get; }

    /// <summary>タブに表示するツールチップ。</summary>
    public string Tooltip { get; }

    /// <summary>タブに表示するアイコン。省略した場合はnull。</summary>
    public Geometry? Icon { get; }

    /// <summary>
    /// タブを初めて開いたときにパネルの内容を生成する処理。
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>この処理はUIスレッドで呼ばれる。プラグインのInitializeAsyncはUIスレッド以外のスレッドで実行されるため、InitializeAsyncやその中で開始した処理からUI要素を生成してはならない。</description></item>
    /// <item><description>1つの定義につき呼び出されるのは最大1回である。返したControlはToolsViewModelの生存期間中キャッシュされ、タブを切り替えても同じControlが再利用される。パネルの状態はControl側で保持すること。</description></item>
    /// <item><description>例外を投げた場合、ホストは内容をログへ記録してタブ内にエラーを表示する。呼び出しは再試行されない。</description></item>
    /// <item><description>ControlがIDisposableを実装している場合、ホストはアプリケーションの終了時にUIスレッドでそのDisposeを呼ぶ。プラグインはControlを自分で破棄しないこと。イベントの購読を解除する処理はControlのDisposeへ置くこと。</description></item>
    /// <item><description>パネルの一覧は起動時のプラグイン読み込みが終わった後に1回だけ取得する。起動後にプラグインを再読み込みする機能はない。</description></item>
    /// </list>
    /// </remarks>
    public Func<Control> CreateView { get; }
}

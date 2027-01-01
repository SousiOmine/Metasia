using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Logging;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.Properties;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Timelines;
using Metasia.Editor.Abstractions.Types;

namespace Metasia.Editor.Abstractions.Hosting;

/// <summary>
/// プラグインに渡すホストのサービス群。
/// 各サービスのスレッド要件に従うこと。プラグインの初期化はUIスレッド以外のスレッドで実行される。
/// UIスレッドでの利用が明記されているサービスは、プラグイン自身がUIスレッドへディスパッチしてから呼ぶこと。
/// </summary>
public interface IEditorHostContext
{
    /// <summary>選択中のクリップとレイヤーの状態。UIスレッドから扱う。</summary>
    ISelectionState SelectionState { get; }

    /// <summary>タイムラインごとの表示状態の保管場所。UIスレッドから扱う。</summary>
    ITimelineViewStateStore TimelineViewStateStore { get; }

    /// <summary>再生の状態。UIスレッドから扱う。</summary>
    IPlaybackState PlaybackState { get; }

    /// <summary>画面へ通知を表示するサービス。任意のスレッドから呼べる。</summary>
    INotificationService NotificationService { get; }

    /// <summary>ホストのログへメッセージを出力するロガー。任意のスレッドから呼べる。</summary>
    IPluginLogger Logger { get; }

    /// <summary>プロジェクトの読み取りとイベント購読。UIスレッドから扱う。</summary>
    IProjectService ProjectService { get; }

    /// <summary>プロジェクトの作成、読み込み、保存。UIスレッドから呼ぶ。</summary>
    IProjectLifecycleService ProjectLifecycleService { get; }

    /// <summary>編集履歴とクリップ・エフェクト・プロパティの編集。UIスレッドから呼ぶ。</summary>
    IEditingService EditingService { get; }

    /// <summary>タイムラインの検索。UIスレッドから呼ぶ。</summary>
    ITimelineService TimelineService { get; }

    /// <summary>編集可能なプロパティの読み取り。UIスレッドから呼ぶ。</summary>
    IPropertyService PropertyService { get; }

    /// <summary>登録済みのクリップ型・エフェクト型の一覧と生成。任意のスレッドから呼べる。</summary>
    ITypeCatalog TypeCatalog { get; }

    /// <summary>タイムラインの描画。UIスレッドから呼ぶ。</summary>
    IRenderService RenderService { get; }

    /// <summary>
    /// このプラグイン専用のデータディレクトリのフルパス。
    /// プラグイン識別子ごとに分かれ、ホストが作成とパスの検証を行って存在を保証する。
    /// 初期化中の専用スレッドを含む任意のスレッドから参照できる。
    /// プラグインが設定やキャッシュを保存するときは、固定パスを組み立てずにこのディレクトリを使う。
    /// </summary>
    string PluginDataDirectory { get; }
}

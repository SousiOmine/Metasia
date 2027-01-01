using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Editor.Abstractions.Hosting;

namespace Metasia.Editor.Plugin
{
    /// <summary>
    /// エディタプラグインの基本インターフェース。
    /// 破棄処理はUIスレッド以外から呼ばれることがあるため、DisposeAsyncもUIスレッドに依存してはならない。
    /// </summary>
    public interface IEditorPlugin : IAsyncDisposable
    {
        /// <summary>
        /// エディタプラグインの識別情報
        /// </summary>
        PluginIdentity Identity { get; }

        /// <summary>
        /// プラグインが動作を想定するOSとCPUの組み合わせ。
        /// </summary>
        public enum SupportEnvironment
        {
            Windows_x64,
            Windows_arm64,
            MacOS_x64,
            MacOS_arm64,
            Linux_x64,
            Linux_arm64,
        }

        /// <summary>
        /// エディタプラグインがサポートする環境
        /// </summary>
        IEnumerable<SupportEnvironment> SupportedEnvironments { get; }

        /// <summary>
        /// プラグインを初期化する。キャンセルされた場合はOperationCanceledExceptionを投げる。
        /// 初期化はホストのUIスレッド以外の専用スレッドで実行される。
        /// UIスレッドへの依存やUI要素の直接操作をしてはならない。
        /// UIスレッドでの処理やUIスレッド限定のホストAPIの呼び出しが必要な場合は、プラグイン自身でUIスレッドへディスパッチすること。
        /// 初期化は速やかにTaskを返し、渡されたCancellationTokenを観測すること。
        /// 同期的に長時間ブロックすると専用スレッドを占有し続け、初期化が返るまで破棄は呼ばれない。
        /// タイムアウトした場合、初期化の完了を待たずに読み込みコンテキストの解放が要求され、以降のアセンブリの遅延読み込みは失敗しうる。
        /// </summary>
        ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken);

        /// <summary>
        /// 終了処理が必要ないプラグインはこの既定実装をそのまま使える。
        /// </summary>
        ValueTask IAsyncDisposable.DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}

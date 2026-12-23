using Metasia.Editor.Abstractions.Hosting;
using Metasia.Editor.Plugin;

namespace Metasia.PluginTemplate;

/// <summary>
/// プラグインの入口。読み込まれるとエディタがインスタンスを生成し、専用スレッドでInitializeAsyncを呼ぶ。
/// </summary>
public sealed class SamplePlugin : IEditorPlugin
{
    /// <summary>
    /// プラグインの識別情報。識別子は英小文字で始まり、英小文字、数字、ピリオド、ハイフンだけを64文字以内で使う。
    /// 末尾のピリオドとハイフン、連続するピリオドは使えない。作成するプラグインに合わせて書き換える。
    /// </summary>
    public PluginIdentity Identity { get; } = new("com.example.sampleplugin", "Sample Plugin", "1.0.0");

    /// <summary>
    /// このプラグインが想定するOSとCPUの組み合わせ。現在のホストはこの情報で読み込み可否を判定しない。
    /// </summary>
    public IEnumerable<IEditorPlugin.SupportEnvironment> SupportedEnvironments { get; } =
    [
        IEditorPlugin.SupportEnvironment.Windows_x64,
        IEditorPlugin.SupportEnvironment.MacOS_arm64,
        IEditorPlugin.SupportEnvironment.Linux_x64
    ];

    /// <summary>
    /// プラグインを初期化する。初期化はUIスレッド以外の専用スレッドで実行される。
    /// UI要素の生成やUIスレッド限定のAPIの呼び出しはここでは行わない。
    /// 非同期処理を行う場合は渡されたCancellationTokenを観測する。
    /// </summary>
    public ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        hostContext.Logger.Info($"Sample Pluginを初期化しました。データディレクトリ: {hostContext.PluginDataDirectory}");
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// 終了処理。終了処理が必要ない場合はこの実装のままでよい。
    /// </summary>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}

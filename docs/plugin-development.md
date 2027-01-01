# プラグイン開発ガイド

Metasiaエディタはプラグインで機能を追加できます。プラグインは.NETのライブラリとしてビルドし、プラグインフォルダへ配置します。この文書では作成から配布までの手順と、ライフサイクルの注意点を説明します。公開されているAPIの詳細は [プラグインAPIリファレンス](plugin-api-reference.md) を参照してください。

## テンプレートから始める

最小構成の雛形を [templates/Metasia.PluginTemplate](../templates/Metasia.PluginTemplate/README.md) に用意しています。フォルダをコピーし、csprojと識別情報を書き換えると最初のプラグインを作れます。

プラグインのプロジェクトは.NET 10を対象にし、次のパッケージを参照します。

| パッケージ | 用途 |
| --- | --- |
| `Metasia.Editor.Plugin` | `IEditorPlugin` と機能追加用のインターフェース |
| `Metasia.Editor.Abstractions` | ホストサービス、状態、プロジェクト、編集、描画のインターフェース |
| `Metasia.Core` | クリップ、エフェクト、入出力、シリアライズの型 |

パッケージの版は `versions.props` で管理します。プラグインが参照するホストAPIの版は `Metasia.Editor.Plugin` の版の major.minor で判定されます。版の対応規則はこの文書の最後にまとめます。

プラグインがAvaloniaのコントロールを使う場合は、ホストと同じmajor版のAvaloniaを参照します。ホストは読み込み時にプラグインが参照する `Metasia.Editor.Plugin` と `Avalonia` の版を検証し、合わない場合は読み込みません。ホストが提供するパッケージとAvaloniaは、テンプレートと同じく`ExcludeAssets`に`runtime`を指定して、プラグインの出力へ重複して入らないようにします。

## ビルドと配置

`dotnet build -c Release` でビルドします。プラグインの出力先は `bin/Release/net10.0` です。

プラグインは次のディレクトリから読み込まれます。

- エディタの実行ファイルと同じ場所にある `Plugins`
- アプリケーションデータディレクトリにある `Metasia/Plugins`

Linuxでは `~/.config/Metasia/Plugins`、macOSでは `~/Library/Application Support/Metasia/Plugins`、Windowsでは `%APPDATA%\Metasia\Plugins` がアプリケーションデータ側です。プラグインごとにフォルダを作り、その中へビルド出力を置きます。プラグインフォルダはサブディレクトリを再帰的に検索し、拡張子が `.dll` のファイルを調べます。同じファイル名のDLLは、最初に見つかったものだけを候補にします。

エディタを起動し、メニューの「プラグイン一覧」にプラグインの名前と版が表示されれば読み込まれています。読み込みに失敗した場合は、アプリケーションデータディレクトリの `Metasia/logs/metasia-YYYYMMDD.log` に理由が記録され、画面にも警告が表示されます。

### 依存ライブラリの同梱

プラグインが独自のNuGetパッケージを使う場合は、csprojで `CopyLocalLockFileAssemblies` をtrueにします。ビルド出力に依存DLLと `deps.json` が含まれ、ホストがプラグインの読み込みコンテキストから解決します。

このとき `Metasia.Core` などの推移的依存、たとえばSkiaSharp、Jint、Microsoft.Extensions.* も出力に現れることがあります。ホストが読み込んでいるアセンブリはホスト側が優先されますが、配布物には不要なDLLを含めないようにしてください。

## ライフサイクルとスレッド

プラグインのアセンブリが読み込まれると、`IEditorPlugin` を実装した公開の非抽象クラスをホストが探し、公開の引数なしコンストラクターでインスタンスを作ります。インスタンスの `Identity` はnullにできません。識別子がほかのプラグインと重複する場合は、後に見つかったプラグインが読み込まれません。

読み込みの流れは次のとおりです。

1. アセンブリのAPI版とAvaloniaのmajor版を検証します。
2. `IEditorPlugin` の実装をインスタンス化します。`Identity` の取得、識別子の重複確認、設定で無効にされたプラグインの除外を行います。
3. `IClipTypeProvider` などの型提供インターフェースの一覧を取得し、型カタログへ登録します。これは `InitializeAsync` より前に実行されるため、型一覧の取得処理は初期化の完了に依存させません。
4. プラグインごとに `InitializeAsync` を専用スレッドで実行します。既定のタイムアウトは30秒です。
5. 初期化に成功したメディア入力プラグインと出力プラグインを、それぞれのレジストリへ登録します。
6. ツールパネルの一覧は起動時の読み込み後に1回取得し、設定画面は画面が必要になったときに取得します。

### 初期化と終了のスレッド

`InitializeAsync` はUIスレッド以外の専用スレッドで実行されます。UI要素の生成、Avaloniaのコントロール操作、UIスレッド限定のホストAPIの呼び出しは、ここで直接行えません。画面に関わる処理は、プラグイン自身がUIスレッドへディスパッチするか、UIスレッドから呼ばれるタイミングを待ちます。

`InitializeAsync` は速やかにTaskを返し、渡された `CancellationToken` を観測します。初期化がタイムアウトした場合、ホストは完了を待たずに読み込みコンテキストへ解放を要求し、そのプラグインを読み込み済み一覧から外します。このとき初期化タスクは残り続け、完了したときだけ終了処理が呼ばれます。同期ブロックする処理を初期化に書くと、プラグインが永久に解放されず、再起動までスレッドと読み込みコンテキストが残る原因になります。

`DisposeAsync` はUIスレッド以外から呼ばれることがあります。UIスレッドやUI要素に依存させず、イベントの購読解除と保持しているリソースの解放を行います。終了処理が不要な場合は `IEditorPlugin` の既定実装をそのまま使えます。

### 表示名の変更通知

クリップのタイムライン表示名は `ClipObject.GetTimelineDisplayText()` が返します。nullまたは空白を返した場合は、`ClipTypeIdentifierAttribute` の `DisplayKey` のリソース、`FallbackText`、`Identifier` の順に解決した表示名をホストが表示します。プラグインのクリップが内部状態を変えて表示名が変わるときは、状態を変更した後に `NotifyTimelineDisplayTextChanged()` をUIスレッドで呼びます。ホストが `TimelineDisplayTextChanged` を受けて、タイムラインの表示名を再計算します。

### プラグイン用のデータディレクトリ

設定やキャッシュを保存するときは `IEditorHostContext.PluginDataDirectory` を使います。アプリケーションデータディレクトリの `Metasia/PluginData/<プラグイン識別子>` を指すフルパスを返し、ホストが存在を保証します。パスを自分で組み立てないでください。

## 追加できる機能

プラグインのクラスに次のインターフェースを実装すると、ホストが機能を検出します。

| インターフェース | 追加できる機能 |
| --- | --- |
| `IClipTypeProvider` | クリップ型。`ClipObject` を継承し、`ClipTypeIdentifierAttribute` を付けた型を返す |
| `IVisualEffectTypeProvider` | 視覚エフェクト型。`VisualEffectBase` を継承し、`VisualEffectIdentifierAttribute` を付けた型を返す |
| `IAudioEffectTypeProvider` | 音声エフェクト型。`AudioEffectBase` を継承し、`AudioEffectIdentifierAttribute` を付けた型を返す |
| `IMediaInputPlugin` | 画像、動画、音声の読み込み。`IImageFileAccessor`、`IVideoFileAccessor`、`IAudioFileAccessor` を実装する |
| `IMediaOutputPlugin` | 書き出しエンコーダー。設定、設定画面、出力セッションを提供する |
| `IPluginSettingsProvider` | プラグイン設定ウィンドウ。`IEditorPlugin` を継承しない |
| `IToolPanelProvider` | ツールパネル。`IEditorPlugin` を継承しない |

クリップ型とエフェクト型は、公開の引数なしコンストラクターを持ち、プロジェクトファイルへ保存できる形である必要があります。条件は [プラグインのクリップ型とXMLシリアライズ](plugin-clip-serialization.md) にまとめています。

ツールパネルは現在、編集画面の左ペインにタブとして表示されます。配置先のペインはホストが決め、プラグインから指定することはできません。`CreateView` は、タブを初めて開いたときにUIスレッドで最大1回呼ばれます。返した `Control` は繰り返し使われるため、パネルの状態はコントロール側に保持します。コントロールが `IDisposable` を実装している場合、ホストはアプリケーションの終了時にUIスレッドで `Dispose` を呼びます。プラグインはコントロールを自分で破棄しません。ホストサービスのイベントを購読した場合は、コントロールを破棄するときに解除します。パネルの一覧は起動時のプラグイン読み込みが終わった後に1回だけ取得します。起動後にプラグインを再読み込みする機能はありません。

## API版の互換性

プラグインが参照した `Metasia.Editor.Plugin` のアセンブリ版と、ホストの `PluginApi.Current` を比べます。

- 0.x の間は major が0で、minor がホストと完全に一致するプラグインだけを読み込みます。パッチとプレビュー番号の違いは判定に含みません。
- 1.0 以降は major が一致し、プラグインの minor がホストの minor 以下なら読み込みます。
- Avalonia は major が一致する必要があります。

プラグインUIの型がプラグインAPIの公開シグネチャに含まれるため、Avaloniaのmajor版はプラグインAPIのmajor版ごとに1つだけ対応します。プラグインAPIのmajor版を上げるときにAvaloniaのmajor版も上げ、1つのプラグインAPIのmajor版の期間中はAvaloniaのmajor版を変えません。Avaloniaだけを先にmajor更新した場合、ホストは古いAvaloniaを参照するプラグインをメジャー版不一致として読み込みません。ホストは読み込み時に、プラグインが参照する `Metasia.Editor.Plugin` と `Avalonia` のmajor版を検証します。

ホストAPIの追加で minor が上がったときは、プラグインも同じ minor のパッケージを参照してビルドし直します。この規則により、0.x の間はプラグインとホストの版の組み合わせを合わせる必要があります。

## 配布

配布するときは、プラグインのビルド出力と依存DLL、`deps.json` をZIPなどにまとめます。インストール先は利用者のプラグインフォルダです。プラグインの設定やキャッシュを配布物へ含める必要はありません。保存先は `PluginDataDirectory` を使います。

配布前に確認することは次のとおりです。

1. Release構成でビルドしている。
2. 参照するMetasiaのパッケージ版が、利用者のエディタのプラグインAPIと互換である。0.xではminorが一致し、1.0以降はプラグインのminorがホストのminor以下である。
3. アセンブリ名とファイル名がほかのプラグインと重複していない。
4. プラグインフォルダへ配置した状態でエディタを起動し、プラグイン一覧に表示される。
5. 初期化、終了、設定の保存と読み込みを確認している。

## 関連文書

- [プラグインAPIリファレンス](plugin-api-reference.md)
- [プラグインのクリップ型とXMLシリアライズ](plugin-clip-serialization.md)
- [プロジェクトファイル形式](project-format.md)
- [開発手順](development.md)

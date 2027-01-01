# Metasiaプラグインテンプレート

Metasiaエディタに読み込まれる最小のプラグインの雛形です。
このフォルダをコピーし、プロジェクト名と識別情報を書き換えて使います。

## 作る手順

1. このフォルダを `templates` の下に別の名前でコピーするか、リポジトリの外へコピーします。フォルダ名と `Metasia.PluginTemplate.csproj` のファイル名を `MyPlugin` などに揃えます。
2. csproj の `AssemblyName` を作成するプラグインの名前に変えます。`MetasiaPluginVersion`、`MetasiaAbstractionsVersion`、`MetasiaCoreVersion` は `versions.props`、`AvaloniaVersion` は `Metasia.Editor.csproj` と `Metasia.Editor.Plugin.csproj` に書かれた版に合わせます。
3. `SamplePlugin.cs` のファイル名、クラス名、名前空間を変え、`PluginIdentity` の識別子、名前、版を書き換えます。識別子は英小文字で始まり、英小文字、数字、ピリオド、ハイフンだけを64文字以内で使えます。末尾のピリオドとハイフン、連続するピリオドは使えません。ほかのプラグインと同じ識別子は読み込まれません。
4. 追加する機能に応じて、`SamplePlugin` クラスへ必要なインターフェースを実装します。クリップ型は `IClipTypeProvider`、視覚エフェクト型は `IVisualEffectTypeProvider`、音声エフェクト型は `IAudioEffectTypeProvider`、メディア入力は `IMediaInputPlugin`、メディア出力は `IMediaOutputPlugin` を実装します。設定画面とツールパネルは `IEditorPlugin` を継承しない `IPluginSettingsProvider` と `IToolPanelProvider` を同じクラスに実装します。APIの詳細は `Metasia.Editor.Plugin` と `Metasia.Editor.Abstractions` のXMLドキュメントを参照してください。
5. リリース構成でビルドします。

```sh
dotnet build -c Release
```

このリポジトリの中から試す場合は、`templates` の直下に置いたまま次のコマンドでビルドできます。

```sh
dotnet build -c Release -p:UseLocalMetasiaSource=true
```

リポジトリ内でも `templates` 以外へコピーした場合は、ProjectReferenceの相対パスを合わせてください。

## 配置

ビルドした `bin/Release/net10.0` の中身を、プラグインフォルダの下に作ったプラグインごとのフォルダへコピーします。
プラグインフォルダはOSのアプリケーションデータディレクトリの下の `Metasia/Plugins` です。Linuxでは `~/.config/Metasia/Plugins`、macOSでは `~/Library/Application Support/Metasia/Plugins`、Windowsでは `%APPDATA%\Metasia\Plugins` になります。

エディタを起動し、メニューの「プラグイン一覧」に作成したプラグインの名前と版が表示されれば読み込まれています。
読み込まれない場合はアプリケーションデータディレクトリの `Metasia/logs/metasia-YYYYMMDD.log` に理由が記録されます。

## 依存ライブラリを使う場合

プラグインが独自のNuGetパッケージを使う場合は、csprojへ `CopyLocalLockFileAssemblies` をtrueで追加します。依存DLLと `deps.json` が出力に含まれ、ホストがプラグインの読み込みコンテキストから解決します。

このとき、MetasiaのパッケージやAvaloniaが依存するDLL、たとえばSkiaSharpやJint、Microsoft.Extensions.* も出力に含まれることがあります。ホストが読み込み済みのアセンブリはホスト側が優先されますが、重複するDLLは配布物から除くか、必要なものだけを配置してください。

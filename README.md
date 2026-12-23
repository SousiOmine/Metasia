# Metasia

Metasiaは、無料でオープンソースな動画編集ソフトです。

> [!IMPORTANT]
> 現在のMetasiaエディタのビルドには、動画や音声といったメディアファイルの読み込みおよび出力に必要な実装が含まれていません。  
> これらの機能を利用するために、別途プラグインを導入する必要があります。

### 主な特徴
- マルチプラットフォーム   
  Windows, macOS, Debian系Linuxで動作します。
- 高度なアニメーション機能  
  中間点毎に設定可能な移動ロジックにより、思うがままにアニメーションを表現できます。
- プラグインによる機能拡張  
  プラグインからクリップやエフェクト、ユーザーインターフェースを追加できます。
- 開発はベータ段階のため、破壊的変更が行われる可能性があります。

### 動作環境
- Windows 11 x64系CPU搭載のPC  
  (arm系CPU搭載機でも互換モードで動くかもしれませんが未確認)
- macOS 15.0以上 Apple Silicon搭載モデル
- Debian系Linux x64系CPU搭載のPC RAM4GB以上

### 使用方法
1. [Releaseページ](https://github.com/SousiOmine/Metasia/releases)から最新のバイナリをダウンロードし、解凍してください。  
1. 解凍してできた全てのファイルをアプリケーションをインストールしたいフォルダにコピーしてください。
1. コピーしたフォルダのうち、Windowsであれば`Metasia.Editor.exe`、
macOSであれば`MetasiaEditor.app`、Linuxであれば`Metasia.Editor`を実行してください。

> [!WARNING]
> macOS向けバイナリは現在署名されずに配布されています。
> これは開発者に、署名に必要なApple Developer Programを登録する資金的余裕がないためです。  
> ウェブからダウンロードした未署名のAppを実行するには、ダウンロード時に付与される属性`com.apple.quarantine`を削除する必要があります。
> `MetasiaEditor.app`と同じ階層のターミナルで`xattr -cr MetasiaEditor.app`を実行することでこの属性を削除することができますが、この行為によって発生した損害について、開発者は一切の責任を負いません。
### 開発

ソースからビルドして開発する場合は、.NET 10 SDKとTaskを用意します。
TaskはWindowsなら`winget install Task.Task`、macOSなら`brew install go-task`、LinuxならディストリビューションのパッケージかGitHubのリリースから導入します。

リポジトリをcloneした直後は、リポジトリのルートで`task setup`を実行します。依存パッケージの復元、コミット前フックの有効化、環境確認をまとめて行います。
リポジトリのルートで`task`を実行するとタスクの一覧が出ます。
主なタスクは次のとおりです。

- `task setup`: 依存パッケージを復元し、コミット前フックを有効にして環境を確認する
- `task doctor`: dotnet、task、ffmpeg、ffprobe、コミット前フックの設定を確認する
- `task build`: ソリューションをビルドする。`task build CONFIG=Release`で構成を変える
- `task template:build`: プラグインテンプレートをローカルソース参照でビルドする
- `task test`: 全テストを実行する
- `task lint`: コードの整形とアナライザーの指摘がないか確認する
- `task check`: ビルド、テンプレートのビルド、lint、全テストを順に実行する
- `task smoke`: 描画サービスのテストと、ウィンドウ生成からプロジェクト作成・1フレーム描画・保存・再読み込みまでのヘッドレス起動テストを実行する
- `task run -- <プロジェクトファイル>`: エディタを起動する
- `task smoke:plugin`: FFmpegPluginとffmpeg、ffprobeが配置された環境で、テスト用プロジェクトを生成して短く書き出し、出力ファイルの存在・解像度・長さを確認する。どれかが見つからない場合は理由を表示してスキップする。見つかるのにプラグインを読み込めない場合やツールを実行できない場合は失敗する。`task ci`では実行しない。CIで実行する場合はubuntuなら`sudo apt-get install -y ffmpeg`、Windowsなら`choco install ffmpeg`、macOSなら`brew install ffmpeg`でffmpegとffprobeを導入し、`task smoke:plugin`を呼ぶジョブを追加する
- `task package`: ホストOS向けの配布zipをdistへ作る
- `task ci`: `task check`と`task smoke`をRelease構成で実行する。GitHub Actionsと同じ手順
- `task hook:install`: コミット前に`task check`を実行するgit hookを有効にする

`task setup`または`task hook:install`を一度実行すると、C#やプロジェクト設定を変更したコミットの前に`task check`が自動で動きます。
ビルドとテストは`task ci`、個別の確認は上記のタスクから実行できます。

### ドキュメント

開発手順、プロジェクトファイル形式、プラグインの作成とAPIについては [docs](docs/README.md) にまとめています。
プラグイン作成の雛形は [templates/Metasia.PluginTemplate](templates/Metasia.PluginTemplate/README.md) にあります。

# 開発手順

## 必要なもの

- .NET SDK 10.0。リポジトリの `global.json` で版を固定しています。
- Task 3.x。タスクの実行と `Taskfile.yml` のタスク定義に使います。
- 任意で ffmpeg と ffprobe。`task smoke:plugin` とメディア入出力を確認するときに使います。

## 初回セットアップ

リポジトリをcloneしたら、ルートで `task setup` を実行します。NuGetパッケージの復元、コミット前フックの有効化、環境確認をまとめて行います。

`task setup` を一度実行すると、C#ファイルやプロジェクト設定を変更したコミットの前に `task check` が動きます。フックは `.githooks/pre-commit` にあり、`git config core.hooksPath .githooks` で有効になります。手動で同じ準備をするときは `task restore`、`task hook:install`、`task doctor` を順に実行します。

## タスク

| タスク | 内容 |
| --- | --- |
| `task doctor` | .NET、Task、ffmpeg、ffprobe、gitフックの設定を表示する |
| `task restore` | `Metasia.sln` のNuGetパッケージを復元する |
| `task build` | ソリューションをビルドする。`CONFIG=Release` で構成を変えられる |
| `task template:build` | `templates/Metasia.PluginTemplate` をローカルソース参照でビルドする |
| `task test` | `PluginSmoke` カテゴリを除く全テストを実行する。絞り込みは `TEST_FILTER` で変えられる |
| `task test:core` | `Metasia.Core.Tests` を実行する |
| `task test:editor` | `Metasia.Editor.Tests` を実行する。絞り込みは `TEST_FILTER` |
| `task lint` | `dotnet format` で整形差分がないか確認する |
| `task check` | ビルド、テンプレートのビルド、lint、全テストを順に実行する |
| `task smoke` | 描画サービスのテストとヘッドレス起動スモークテストを実行する |
| `task smoke:plugin` | FFmpegPluginがある環境で、書き出しまでのプラグイン連携を確認する |
| `task run -- <プロジェクトファイル>` | エディタを起動する |
| `task package` | ホストOS向けの配布zipを `dist` へ作る |
| `task ci` | Release構成で `task check` と `task smoke` を実行する。GitHub Actionsと同じ手順 |
| `task clean` | ビルド生成物と配布物を削除する |

`task smoke:plugin` は FFmpegPlugin、ffmpeg、ffprobe のいずれかが見つからない場合に理由を表示してスキップします。見つかるのにプラグインを読み込めない場合やツールを実行できない場合は失敗します。通常の `task test` と `task ci` では実行しません。

## ビルドとテストの構成

- `Metasia.Core`: 描画、音声、プロジェクトモデル、XMLシリアライズ。UIフレームワークに依存しません。
- `Metasia.Editor.Abstractions`: プラグインとエディタ本体が共有するインターフェースとデータ型。Avaloniaに依存しません。
- `Metasia.Editor.Plugin`: プラグインが参照するSDKパッケージの公開型。
- `Metasia.Editor`: Avaloniaによるエディタ本体。DIは `App.CreateServices` で組み立てます。
- `Metasia.Editor.Plugin.Contract`: プラグインAPIの公開シグネチャを `PluginContract.snapshot.txt` に固定し、変更を検知するテストがあります。
- `Metasia.Core.Tests` と `Metasia.Editor.Tests`: NUnitのテスト。Editor側には Avalonia.Headless.NUnit によるヘッドレステストも含みます。
- `tools/Metasia.DevTools`: zip作成、リリース版の更新、環境確認、契約スナップショット更新を行う補助ツールです。

ヘッドレス起動テストはディスプレイのないWindows、macOS、LinuxのCIで実行できます。一時的なアプリデータディレクトリへ設定を隔離し、メインウィンドウの生成、プロジェクト作成、クリップ追加、1フレーム描画、保存、再読み込みを確認します。テストのアプリケーションビルダーは本番と同じフォントとReactiveUIの設定を使います。

プラグインAPIの公開シグネチャを意図的に変更したときは、`task contract:update` で `Metasia.Editor.Plugin.Contract/PluginContract.snapshot.txt` を更新します。版の上げ方と互換性の規則は `RELEASING.md` を確認してください。

## 変更の進め方

現在の機能開発は `v1` ブランチへ積みます。機能追加は `v1` から作業ブランチを分け、テストを追加し、`task check` を通してから `--no-ff` で `v1` へマージします。小さな修正は `v1` へ直接コミットして構いません。`master` はリリース用で、マージ前に確認します。

コミット前には `task check` を実行します。フックを有効にしていれば自動で動きます。整形だけなら `task format`、lintだけなら `task lint` を実行します。

## リリース

版は `versions.props` の4つのプロパティで決めます。リリース作業、プレビュー版のタグ作成、NuGet公開、GitHub Releaseの手順は `RELEASING.md` にまとめています。配布zipの作成は `task package`、NuGetパッケージの作成は `task pack` です。

## ドキュメント

- [ドキュメント一覧](README.md)
- [プロジェクトファイル形式](project-format.md)
- [プラグイン開発ガイド](plugin-development.md)
- [プラグインAPIリファレンス](plugin-api-reference.md)
- [プラグインのクリップ型とXMLシリアライズ](plugin-clip-serialization.md)

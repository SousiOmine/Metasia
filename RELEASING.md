# リリース手順

バージョンは`versions.props`の4つのプロパティで決めます。
`MetasiaEditorVersion`はエディタの版、`MetasiaCoreVersion`と`MetasiaAbstractionsVersion`は各NuGetパッケージの版、`MetasiaPluginVersion`はプラグインSDKの版です。
プラグインAPIの互換性は`MetasiaPluginVersion`のmajor.minorで判定します。
0.xではminorが完全一致するプラグインだけをホストが読み込みます。
1.0以降はmajorが一致し、プラグインのminorがホストのminor以下であれば読み込みます。

破壊的変更はminorを上げます。
パッチとプリリリース番号の更新では非破壊的な変更だけを行います。

## プレビュー版を公開する

プレビュー版は次のminorの破壊的変更を先に試してもらうための版です。
タグをpushすると`.github/workflows/release.yml`が動き、エディタのGitHub ReleaseとNuGetパッケージを公開します。
版に`-preview.1`のようなプリリリース識別子が付いている場合、GitHub Releaseはprereleaseとして作成されます。
NuGetのパッケージもprereleaseとして公開され、版を指定しない復元では選ばれません。

1. `v1`ブランチで`versions.props`の版を更新します。公開するものをすべてプリリリース形式にします。
2. ビルドとテストを通し、変更を`v1`へcommitしてpushします。
3. タグをまとめて作る場合は`task release-preview`を実行します。確認を省略する場合は`task release-preview -- --yes`、タグだけ表示する場合は`task release-preview -- --dry-run`です。個別のパッケージだけ出す場合は`scripts/release-preview.sh editor plugin`のようにパッケージ名を渡します。
4. GitHub ActionsのRelease workflowの完了を確認します。

スクリプトは作業ツリーがきれいで、`v1`のHEADが`origin/v1`と同じ場合だけ動きます。
作成するタグは`editor-v<版>`、`core-v<版>`、`abstractions-v<版>`、`plugin-v<版>`です。
同じ名前のタグがすでにリモートにある場合はスキップします。

GitHub Actionsの画面から個別に公開することもできます。
Release workflowを手動実行し、`package`に`editor`、`core`、`abstractions`、`plugin`のいずれか、`version`に公開する版を指定します。
`editor`を選ぶと3 OS向けのアプリをビルドし、`editor-v<版>`タグでGitHub Releaseを作成します。
それ以外を選ぶと該当するNuGetパッケージだけを公開し、タグとGitHub Releaseは作りません。

プレビュー版エディタとプレビュー版プラグインSDKは同じ版の組で公開します。
`MetasiaPluginVersion`のminorが変わったプレビュー版エディタは、前のminor向けに作られた安定版プラグインを読み込みません。

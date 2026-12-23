# プロジェクトファイル形式

## 概要

Metasiaのプロジェクトファイルの拡張子は `.mtpj` です。中身はZIPアーカイブで、プロジェクト全体の設定を書いた `project.json` と、タイムラインごとのXMLファイルを含みます。

保存は一時ファイルへ書いてから置き換える方式です。通常の保存はこのZIP全体を書き直します。

## アーカイブの構成

| エントリ | 内容 |
| --- | --- |
| `project.json` | UTF-8のJSON。プロジェクトのフレームレート、解像度、音声設定、形式バージョンを持つ |
| `timelines/<TimelineObject.Id>.xml` | タイムライン1つ分のXML。レイヤーとその中のクリップ、エフェクトを保存する |

タイムラインのファイル名は `TimelineObject.Id` から作ります。Idが空のタイムラインを保存するときはホストがGUIDを割り当てます。

## project.json

`MetasiaProjectFile` をSystem.Text.Jsonで保存します。主なメンバーは次のとおりです。

| メンバー | 型 | 既定値 | 内容 |
| --- | --- | --- | --- |
| `FormatVersion` | int | `1` | プロジェクトファイル形式の版 |
| `RootTimelineId` | string | `"RootTimeline"` | ルートとして扱うタイムラインのId |
| `Framerate` | int | 60 | フレームレート |
| `Resolution` | `VideoResolution` | 1920x1080 | `Width` と `Height` を持つ動画解像度 |
| `AudioSamplingRate` | int | 44100 | 音声のサンプリングレート |
| `AudioChannels` | int | 2 | 音声のチャンネル数。1、2、6のいずれか |
| `AudioChannelLayout` | string? | null | `Mono`、`Stereo`、`Surround5_1` のいずれか。未設定なら `AudioChannels` から決める |

`AudioChannelLayout` が解釈できて `AudioChannels` と一致する場合は、そのレイアウト名を使います。解釈できない場合や食い違う場合は、`AudioChannels` が1、2、6のいずれかならチャンネル数から決めます。どちらも対応していない場合はステレオとして読み込みます。

形式バージョンは現在1です。未設定または0以下の旧ファイルは1として読み込みます。`FormatVersion` がホストの対応する版より新しい場合は `NotSupportedException` になり、読み込みません。

## タイムラインXML

`TimelineObject` を `Metasia.Core.Xml.MetasiaObjectXmlSerializer` でXMLにしたものです。レイヤー、クリップ、視覚エフェクト、音声エフェクトのインスタンスを、型の識別情報とプロパティの値として保持します。

XMLにはホストが `typeId` を付けます。クリップと視覚エフェクト、音声エフェクトには `typeKind` も付きます。`typeId` は組み込み型なら `metasia/core:Text` のような形式、プラグイン型なら `<プラグイン識別子>:<型識別子>` です。`typeKind` は `Clip`、`VisualEffect`、`AudioEffect` のいずれかです。クリップの要素は基底型の `ClipObject` で、派生型は `xsi:type` 属性にクラス名が入ります。読み込み時は登録済みの型と `xsi:type` から実体を決め、`typeId` が未登録なら未知の型として扱います。プラグインが登録する型は、`ClipTypeIdentifierAttribute` などの属性の `Identifier` とプラグイン識別子を組み合わせた型IDで対応付けます。

プラグインが入っていない環境で、未知のプラグイン型を含むプロジェクトを読み込むと、クリップやエフェクトは `UnknownClipObject`、`UnknownVisualEffect`、`UnknownAudioEffect` として保持されます。プラグインを入れて再度開くと元の型として読み込まれます。

### メディアのパス

メディアファイルを指す `MediaPath` は、`Directory` と `FileName`、`Types` を持ちます。`Directory` にはプロジェクトファイルのあるディレクトリからの相対パスか、絶対パスが入ります。相対パスは `/` 区切りで保存し、読み込み時にプロジェクトファイルのディレクトリを基準に解決します。

## プラグイン型の保存

プラグインが追加するクリップ型、視覚エフェクト型、音声エフェクト型も同じXML形式で保存されます。型が保存できる条件は [プラグインのクリップ型とXMLシリアライズ](plugin-clip-serialization.md) を確認してください。

## 画面の状態

タイムラインのスクロール位置、拡大率、最後にプレビューしたフレームなど、画面の状態はプロジェクトファイルには入りません。プロジェクトファイルのパスをキーに、アプリケーションデータディレクトリの `Metasia/ProjectViewStates` に別に保存します。

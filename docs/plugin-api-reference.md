# プラグインAPIリファレンス

この文書はMetasiaエディタのプラグイン向け公開APIをまとめたものです。現在のリポジトリはプラグインAPI版 `0.26.0-preview.1`、`Metasia.Core` と `Metasia.Editor.Abstractions` は `0.7.0-preview.1` です。版は `versions.props` で確認できます。公開シグネチャの網羅的な一覧は `Metasia.Editor.Plugin.Contract/PluginContract.snapshot.txt` にあり、テストで固定されています。

## バージョン互換性

ホストはプラグインのアセンブリが参照する `Metasia.Editor.Plugin` の版と、ホスト自身の `PluginApi.Current` を比較します。

| ホストの版 | プラグインの版 | 判定 |
| --- | --- | --- |
| 0.x | 0.y | major が0で、major と minor がホストと一致する場合だけ読み込む |
| 1.x 以降 | major が同じ | プラグインの minor がホストの minor 以下なら読み込む |
| major が異なる | 任意 | 読み込まない |

パッチ番号とプレリリース識別子は判定に使いません。`PluginApi.IsCompatible` で同じ判定を利用できます。

Avaloniaを参照するプラグインは、ホストと同じmajor版のAvaloniaを参照する必要があります。major版が異なる場合は読み込みません。`ToolPanelDefinition` の公開シグネチャが `Avalonia.Controls.Control` と `Avalonia.Media.Geometry` を含むため、Avaloniaのmajor版はプラグインAPIのmajor版ごとに1つだけ対応します。プラグインAPIのmajor版を上げるときにAvaloniaのmajor版を上げ、期間中はAvaloniaのmajor版を変えません。

## プラグインのエントリーポイント

`Metasia.Editor.Plugin` には、プラグインが実装するインターフェースと補助型があります。

| 型 | 内容 |
| --- | --- |
| `IEditorPlugin` | プラグインの基本インターフェース。`IAsyncDisposable` を継承する |
| `PluginIdentity` | プラグインの識別子、名前、版を持つ。識別子は `PluginIdentifierRules` の規約に従う |
| `PluginApi` | `Current`、`Major`、`Minor` と `IsCompatible` を提供する |
| `PluginIdentifierRules` | プラグイン識別子と型識別子の検証 |
| `ToolPanelDefinition` | ツールパネルの定義 |
| `IMediaOutputSettings` | 出力プラグインの設定の不透明なハンドル |
| `IMediaOutputSession` | 1回のエンコードに対応する出力セッション。`IAsyncDisposable` を継承する |

### IEditorPlugin

| メンバー | 内容 |
| --- | --- |
| `PluginIdentity Identity { get; }` | プラグインの識別情報。nullにできない |
| `IEnumerable<SupportEnvironment> SupportedEnvironments { get; }` | 動作を想定するOSとCPU。現在のホストはこの値で読み込み可否を判定しない |
| `ValueTask InitializeAsync(IEditorHostContext hostContext, CancellationToken cancellationToken)` | 初期化。UIスレッド以外の専用スレッドで呼ばれる。`cancellationToken` を観測する |
| `ValueTask DisposeAsync()` | 終了処理。既定実装は完了済みの `ValueTask` を返す |

`SupportEnvironment` は `Windows_x64`、`Windows_arm64`、`MacOS_x64`、`MacOS_arm64`、`Linux_x64`、`Linux_arm64` です。

ホストは読み込み時に `IEditorPlugin` の公開の非抽象クラスを公開の引数なしコンストラクターで生成します。`InitializeAsync` の既定のタイムアウトは30秒です。タイムアウトしたプラグインは呼び出し元から切り離され、初期化が返ったあとに `DisposeAsync` が呼ばれます。

### 機能を追加するインターフェース

| インターフェース | 実装するクラスに求めるもの | 利用する場面 |
| --- | --- | --- |
| `IClipTypeProvider` | `IEnumerable<Type> GetClipTypes()` | クリップ型の登録。`InitializeAsync` より前に呼ばれる |
| `IVisualEffectTypeProvider` | `IEnumerable<Type> GetVisualEffectTypes()` | 視覚エフェクト型の登録。`InitializeAsync` より前に呼ばれる |
| `IAudioEffectTypeProvider` | `IEnumerable<Type> GetAudioEffectTypes()` | 音声エフェクト型の登録。`InitializeAsync` より前に呼ばれる |
| `IMediaInputPlugin` | 画像、動画、音声ファイルのアクセサー | メディアの読み込み |
| `IMediaOutputPlugin` | 出力エンコーダーの設定とセッション | 動画などの書き出し |
| `IPluginSettingsProvider` | `SettingsDisplayName` と `CreateSettingsWindow()` | 設定ウィンドウを開くメニュー |
| `IToolPanelProvider` | `GetToolPanels()` | ツールパネルの一覧 |

`IClipTypeProvider`、`IVisualEffectTypeProvider`、`IAudioEffectTypeProvider` は `IEditorPlugin` を継承します。返す型は対応する基底型の派生型で、識別子属性を持ち、公開の引数なしコンストラクターが必要です。型一覧の取得は `InitializeAsync` より前に行われるため、初期化処理の結果に依存させないでください。

`IPluginSettingsProvider` と `IToolPanelProvider` は `IEditorPlugin` を継承しません。プラグインのクラスに追加で実装します。`CreateSettingsWindow` は呼ばれるたびに新しい `Window` を返し、UIスレッドから呼ばれる前提です。`GetToolPanels` が返す `ToolPanelDefinition` の `CreateView` は、タブを初めて開いたときにUIスレッドで最大1回呼ばれます。返した `Control` はタブの表示中に再利用されます。例外を投げた場合はホストがログへ記録し、タブ内にエラーを表示します。コントロールが `IDisposable` を実装している場合、ホストはアプリケーションの終了時にUIスレッドで `Dispose` を呼びます。プラグインはコントロールを自分で破棄しません。ホストサービスのイベントはコントロールの破棄時に解除します。パネルの一覧は起動時のプラグイン読み込みが終わった後に1回だけ取得します。起動後にプラグインを再読み込みする機能はありません。

### メディア入出力プラグイン

`IMediaInputPlugin` は `IImageFileAccessor`、`IVideoFileAccessor`、`IAudioFileAccessor` を継承します。画像取得、フレーム取得、音声取得、メディア情報取得を実装します。描画、プレビュー、エクスポートから呼ばれるため、複数のスレッドから同時に呼ばれても問題ないように実装します。

`IMediaOutputPlugin` のメンバーは次のとおりです。

| メンバー | 内容 |
| --- | --- |
| `string Name { get; }` | 出力画面に表示するエンコーダーの名前 |
| `string[] SupportedExtensions { get; }` | 対応拡張子。`*.mp4` などの形式 |
| `IMediaOutputSettings CreateSettings()` | 出力ウィンドウごとの設定オブジェクトを新しく生成する |
| `Control? CreateSettingsView(IMediaOutputSettings settings)` | 設定画面。不要ならnull。呼び出すたびに新しいビューを返す |
| `IMediaOutputSession CreateSession(IMediaOutputSettings settings)` | エンコード開始時にセッションを生成する。設定値はこの時点で複製する |

`CreateSettings`、`CreateSettingsView`、`CreateSession` は出力画面の操作から呼ばれます。`IMediaOutputSession.CreateEncoderInstance()` は `EncoderBase` を返し、エンコード完了、失敗、キャンセルの後にセッションは非同期に破棄されます。破棄はUIスレッドに依存させないでください。設定の保存形式はプラグイン側で決め、`PluginDataDirectory` などへ保存します。

### ホストコンテキスト

`IEditorHostContext` はプラグインへ渡すホストのサービス群です。サービスごとにスレッド要件が異なります。

| プロパティ | 型 | スレッド | 内容 |
| --- | --- | --- | --- |
| `SelectionState` | `ISelectionState` | UIスレッド推奨 | 選択中のクリップとレイヤー |
| `TimelineViewStateStore` | `ITimelineViewStateStore` | UIスレッド推奨 | タイムラインごとの表示状態の取得と削除 |
| `PlaybackState` | `IPlaybackState` | UIスレッド推奨 | 現在フレーム、再生状態、再生操作 |
| `NotificationService` | `INotificationService` | 任意のスレッド | 通知の表示。画面への反映はホストがUIスレッドで行う |
| `Logger` | `IPluginLogger` | 任意のスレッド | プラグインごとのロガー |
| `ProjectService` | `IProjectService` | UIスレッド推奨 | プロジェクト情報とタイムラインの読み取り |
| `ProjectLifecycleService` | `IProjectLifecycleService` | UIスレッド | プロジェクトの作成、読み込み、保存 |
| `EditingService` | `IEditingService` | UIスレッド | Undo履歴に載る編集とプレビュー |
| `TimelineService` | `ITimelineService` | UIスレッド | タイムライン内のクリップ検索 |
| `PropertyService` | `IPropertyService` | UIスレッド | 編集可能なプロパティの読み取り |
| `TypeCatalog` | `ITypeCatalog` | 任意のスレッド | 組み込み型とプラグイン型の一覧と生成 |
| `RenderService` | `IRenderService` | UIスレッド | タイムラインの1フレーム描画 |
| `PluginDataDirectory` | `string` | 任意のスレッド | プラグイン固有のデータディレクトリのフルパス |

`IProjectLifecycleService`、`IEditingService`、`ITimelineService`、`IPropertyService`、`IRenderService` はUIスレッド以外から呼ぶと `InvalidOperationException` を投げます。`IProjectService`、`ISelectionState`、`IPlaybackState`、`ITimelineViewState`、`ITimelineViewStateStore` はスレッド検査をしませんが、モデルはUIスレッドで更新されるためUIスレッドから扱います。スレッド要件の詳細は各インターフェースのXMLコメントにも記載しています。

### プロジェクト

`IProjectService` は現在のプロジェクトを読み取り専用で公開します。

| メンバー | 内容 |
| --- | --- |
| `ProjectInfo? ProjectInfo` | フレームレート、解像度、音声設定の複製。未オープンならnull |
| `string? ProjectDirectory` | プロジェクトファイルがあるディレクトリ。未オープンまたは未保存ならnull。読み取り専用の参照として扱う |
| `IReadOnlyList<TimelineObject> Timelines` | タイムライン一覧の複製。要素はプロジェクト本体への参照 |
| `TimelineObject? CurrentTimeline` | 現在表示しているタイムライン |
| `ProjectLoaded` / `ProjectClosed` | プロジェクトの読み込みと終了 |
| `ProjectSettingsChanged` | プロジェクト設定の変更 |
| `TimelineChanged` | タイムラインの変更 |
| `CurrentTimelineChanged` | 表示タイムラインの切り替え |

`IProjectLifecycleService` はプロジェクト操作を行います。すべてUIスレッドから呼びます。

| メンバー | 内容 |
| --- | --- |
| `string? CurrentProjectFilePath` | 現在のプロジェクトファイルパス。未保存ならnull |
| `bool IsDirty` | 未保存の変更があるか |
| `CreateNewProjectAsync(NewProjectOptions options, bool discardUnsavedChanges = false, CancellationToken cancellationToken = default)` | 新しいプロジェクトを作成して置き換える |
| `OpenProjectAsync(string filePath, bool discardUnsavedChanges = false, CancellationToken cancellationToken = default)` | 指定したファイルを読み込む。読み込めなかったタイムラインの警告を返す |
| `SaveProjectAsync(CancellationToken cancellationToken = default)` | 現在のパスへ保存する |
| `SaveProjectAsAsync(string filePath, bool overwrite = false, CancellationToken cancellationToken = default)` | 指定したパスへ保存し、保存先を変更する |

`NewProjectOptions` には `Width`、`Height`、`Framerate`、`AudioSamplingRate`、`AudioChannelLayout`、`FilePath` を指定します。`FilePath` がnullなら未保存の新規プロジェクトになります。未保存の変更があるプロジェクトを破棄する場合は `discardUnsavedChanges` をtrueにします。

### 編集

`IEditingService` はUndo履歴へ載る編集と、履歴に残さないプレビュー編集を提供します。編集は `Edit` または `PreviewEdit` のコールバック内で `IEditSession` の操作を呼びます。1回の `Edit` が1回のUndoに対応します。

| メンバー | 内容 |
| --- | --- |
| `Edit(string description, Action<IEditSession> edit)` | 編集を実行して履歴に1件として残す。失敗時は実行済みの変更を巻き戻す |
| `PreviewEdit(string description, Action<IEditSession> edit)` | 履歴に残さずにプレビューとして反映する |
| `CancelPreview()` | プレビュー中の変更を取り消す |
| `ClearHistory()` | UndoとRedoの履歴を消し、未保存状態を解除する |
| `CanUndo` / `CanRedo` | UndoとRedoができるか |
| `Undo()` / `Redo()` | 履歴を1つ戻す、やり直す。途中で失敗した場合は例外を投げ、履歴とモデルは変更前の状態のまま残す |
| `EditApplied` / `PreviewApplied` / `Undone` / `Redone` | 編集、プレビュー、Undo、Redoの通知。`EditEventArgs.Description` に説明が入る |

`Edit` のコールバック内から別の `Edit` を呼ぶと外側の編集にまとめられます。`PreviewEdit`、`CancelPreview`、`ClearHistory`、`Undo`、`Redo` は編集コールバック内で呼べません。`Edit` はUIスレッドから呼びます。

`IEditSession` は編集コールバック内で使います。主な操作は次のとおりです。

- クリップの追加、削除、移動、長さ変更、ロールエディット、分割、有効状態の変更
- タイムラインの追加と削除、レイヤーの追加と有効状態の変更、選択範囲の変更
- 文字列、真偽値、色、フォント、対象レイヤー、列挙型、メディアパス、数値パラメータ、座標点、補間ロジックの変更
- 視覚エフェクトと音声エフェクトの追加、削除、移動、有効状態の変更

型IDからクリップやエフェクトを生成する `AddClip`、`AddVisualEffect`、`AddAudioEffect` のオーバーロードもあります。操作は呼び出し時点で対象を検証して即時に反映します。コールバックが例外で終わると、記録済みの操作を逆順に巻き戻します。

クリップの追加、移動、長さ変更、ロールエディットでは、操作した時点のモデルに対して同じレイヤーの他のクリップと重なる変更を `ArgumentException` で拒否します。1フレームのクリップは許します。重なりの判定は履歴へ登録する前に行い、UndoとRedoのときには判定し直しません。そのため、別の経路でクリップが重なった後でも、履歴のUndoとRedoはそのまま実行されます。ルートタイムラインの削除は `InvalidOperationException` で拒否します。

### タイムライン検索とプロパティ

`ITimelineService.FindClips(TimelineObject timeline, int startFrame, int endFrame, Func<ClipObject, bool>? predicate = null)` は、指定した範囲に重なるクリップをレイヤー順、格納順で返します。範囲の両端を含み、無効なレイヤーやクリップも対象になります。結果は `ClipLocation` の一覧で、`Timeline`、`Layer`、`Clip` はプロジェクト本体への参照です。呼び出しはUIスレッドで行います。

`IPropertyService` は `EditablePropertyAttribute` の付いたプロパティを読み取ります。

| メンバー | 内容 |
| --- | --- |
| `GetEditableProperties(IMetasiaObject owner)` | 編集可能なプロパティの一覧を、取得時点の値の複製付きで返す |
| `FindEditableProperty(IMetasiaObject owner, string propertyIdentifier)` | 指定した識別子のプロパティ。見つからなければnull |

`EditablePropertySnapshot` は `Identifier`、`Kind`、`DisplayName`、`DisplayKey`、`FallbackText`、`Value`、`Min`、`Max`、`RecommendedMin`、`RecommendedMax` を持ちます。`PropertyValueKind` は `String`、`Bool`、`Color`、`Font`、`LayerTarget`、`DoubleParam`、`IntParam`、`EnumParam`、`BlendMode`、`MediaPath`、`NumberParam`、`Other` です。`Other` の値だけは複製できないため元のインスタンスを返します。呼び出しはUIスレッドで行います。

### 描画と型カタログ

`IRenderService.RenderFrameAsync(TimelineObject timeline, int frame, RenderFrameOptions? options = null, CancellationToken cancellationToken = default)` は、指定したタイムラインの指定フレームを `SKImage` として描画します。フレームはタイムラインの先頭を0とする絶対フレームです。返された画像は呼び出し側が `Dispose` します。`options` の `Width` と `Height` は両方指定するか、両方省略してプロジェクト解像度で描画します。呼び出しはUIスレッドで行います。同時に呼ばれた場合はホストが順番に実行します。描画中にタイムラインが編集されると、結果に編集前後の状態が混ざることがあります。

`ITypeCatalog` は組み込み型とプラグイン型を共通に扱います。型IDは `metasia/core:Text` や `<プラグイン識別子>:<型識別子>` の形式です。

| メンバー | 内容 |
| --- | --- |
| `GetTypes()` / `GetTypes(TypeKind kind)` | 登録済み型の `TypeCatalogEntry` 一覧を型IDの昇順で返す |
| `Find(string typeId)` | 型IDに一致する `TypeCatalogEntry`。見つからなければnull |
| `CreateClip(string typeId)` | 型IDからクリップを生成する。新しいIdが割り当てられる |
| `CreateVisualEffect(string typeId)` | 型IDから視覚エフェクトを生成する |
| `CreateAudioEffect(string typeId)` | 型IDから音声エフェクトを生成する |

`TypeKind` は `Clip`、`VisualEffect`、`AudioEffect` です。`TypeCatalogEntry` は `TypeId`、`Kind`、`DisplayName`、`PluginIdentifier` を持ちます。組み込み型の `PluginIdentifier` はnullです。`ITypeCatalog` は任意のスレッドから呼べます。

### 状態と通知

| インターフェース | 主なメンバー |
| --- | --- |
| `ISelectionState` | `SelectedClips`、`CurrentSelectedClip`、`SelectClip`、`UnselectClip`、`ClearSelectedClips`、`SelectedLayer`、`SelectLayer`、`ClearSelectedLayer`、`SelectionChanged`、`LayerSelectionChanged` |
| `IPlaybackState` | `CurrentFrame`、`IsPlaying`、`SamplingRate`、`AudioChannels`、`ImageCache`、`Play`、`Pause`、`Seek`、`RequestReRendering`、再生とフレーム変更のイベント |
| `ITimelineViewState` | `Frame_Per_DIP`、`HorizontalScrollPosition`、`LastPreviewFrame` とそれぞれの変更イベント |
| `ITimelineViewStateStore` | `GetViewState`、`Contains`、`Remove`、`Clear` |
| `INotificationService` | `Notifications`、`Show`、`ShowInfo`、`ShowSuccess`、`ShowWarning`、`ShowError`、`Remove`、`Clear`、`NewNotification`、`NotificationRemoved` |

`ISelectionState`、`IPlaybackState`、`ITimelineViewState`、`ITimelineViewStateStore` はUIスレッドを推奨します。実装はスレッドを検査しませんが、別スレッドから同時に変更すると状態が壊れるためUIスレッドから扱います。`INotificationService` は任意のスレッドから呼べます。通知の内容は `NotificationItem` で、`Title`、`Message`、`Severity`、`Timestamp`、`OnClick` を持ちます。`NotificationSeverity` は `Info`、`Success`、`Warning`、`Error` です。

`IPluginLogger` は `Debug(string message)`、`Info(string message)`、`Warn(string message, Exception? exception = null)`、`Error(string message, Exception? exception = null)` を持ちます。任意のスレッドから呼べます。ログはホストのログファイルとカテゴリ `Metasia.Plugin.<プラグイン識別子>` に出力されます。

## イベント

イベント引数は `Metasia.Editor.Abstractions.Events` にあります。

| イベント | 発生元 | イベント引数と内容 |
| --- | --- | --- |
| `ProjectLoaded` | `IProjectService` | `ProjectLoadedEventArgs`。`ProjectInfo` は読み込み直後の設定 |
| `ProjectClosed` | `IProjectService` | `ProjectClosedEventArgs` |
| `ProjectSettingsChanged` | `IProjectService` | `ProjectSettingsChangedEventArgs`。`ProjectInfo` |
| `TimelineChanged` | `IProjectService` | `TimelineChangedEventArgs`。`CurrentTimeline` |
| `CurrentTimelineChanged` | `IProjectService` | `CurrentTimelineChangedEventArgs`。`CurrentTimeline` |
| `EditApplied`、`PreviewApplied`、`Undone`、`Redone` | `IEditingService` | `EditEventArgs`。`Description` |
| `SelectionChanged` | `ISelectionState` | `SelectionChangedEventArgs`。`SelectedClips`、`CurrentSelectedClip` |
| `LayerSelectionChanged` | `ISelectionState` | `LayerSelectionChangedEventArgs`。`SelectedLayer` |
| `PlaybackStarted`、`PlaybackPaused`、`PlaybackSeeked`、`PlaybackFrameChanged`、`ReRenderingRequested` | `IPlaybackState` | `PlaybackEventArgs`。`CurrentFrame` |
| `Frame_Per_DIP_Changed` | `ITimelineViewState` | `FramePerDipChangedEventArgs`。`FramePerDip` |
| `HorizontalScrollPosition_Changed` | `ITimelineViewState` | `HorizontalScrollPositionChangedEventArgs`。`HorizontalScrollPosition` |
| `LastPreviewFrame_Changed` | `ITimelineViewState` | `LastPreviewFrameChangedEventArgs`。`LastPreviewFrame` |
| `TimelineDisplayTextChanged` | `ClipObject` | `EventArgs`。クリップの表示名が変わった通知。プラグインのクリップが `NotifyTimelineDisplayTextChanged()` を呼ぶと発生する |

## 音声サンプルの値の範囲

音声のミックスは線形に行い、途中のクリップ、レイヤー、タイムラインの音量適用やチャンネル変換ではサンプルを `[-1, 1]` に収めません。そのため `IAudible.GetAudioChunkAsync` や `TimelineObject.GetAudioChunkAsync` が返すサンプルは `[-1, 1]` を超えることがあります。`[-1, 1]` への切り詰めは、再生や書き出しの最終出力の直前でホストが `AudioChunkLimiter.Clip` を使って行います。プラグインが音声エフェクトやエンコーダーを実装する場合は、入力がこの範囲に収まっていると仮定せず、必要なら出力側で処理してください。

## 拡張の土台になるCoreの型

プラグインは `Metasia.Core` の型を継承してクリップやエフェクトを追加します。

| 型 | 役割 |
| --- | --- |
| `ClipObject` | タイムライン上のクリップの基底型。Id、開始フレーム、終了フレーム、有効状態を持つ |
| `VisualEffectBase` | 視覚エフェクトの基底型 |
| `AudioEffectBase` | 音声エフェクトの基底型 |
| `EncoderBase` | 書き出しエンコーダーの基底型。`IMediaOutputSession.CreateEncoderInstance()` が返す |
| `IMediaAccessor` と画像、動画、音声のアクセサー | メディア入力プラグインが実装する入出力 |
| `TimelineObject`、`LayerObject`、`IMetasiaObject` | タイムライン、レイヤー、オブジェクトのモデル |
| `ProjectInfo`、`MediaPath`、`AudioChannelLayout` | プロジェクトとメディアの補助型 |
| `MetaNumberParam<T>`、`MetaDoubleParam`、`MetaIntParam`、`MetaEnumParam`、`MetaFontParam`、`ColorRgb8` | 編集可能なパラメータ型 |
| `IInterpolationLogic`、`InterpolationLogicBase`、`CoordPoint` | 数値の補間ロジックと座標点 |

`ClipObject` は `GetTimelineDisplayText()` をオーバーライドすると、タイムライン上の表示名を返せます。nullまたは空白を返した場合は、ホストが `ClipTypeIdentifierAttribute` の `DisplayKey` のリソース、`FallbackText`、`Identifier` の順に解決した表示名を表示します。内部状態が変わって表示名が変わるときは `NotifyTimelineDisplayTextChanged()` をUIスレッドで呼びます。文字列は改行を空白へ置き換えて前後の空白を除いた形で表示されます。

クリップ、視覚エフェクト、音声エフェクトの型は、プロジェクトファイルへ保存できる必要があります。条件と例は [プラグインのクリップ型とXMLシリアライズ](plugin-clip-serialization.md) を参照してください。

## 公開シグネチャの確認

`Metasia.Editor.Plugin.Contract` の `ContractSnapshotBuilder` が、プラグインが参照する公開型とそのメンバーをリフレクションで集め、`PluginContract.snapshot.txt` と比較します。公開シグネチャを変更した場合はスナップショットを更新し、`versions.props` の版を上げます。プラグインAPIの破壊的変更と追加の扱いは [RELEASING.md](../RELEASING.md) と `versions.props` のコメントを確認してください。

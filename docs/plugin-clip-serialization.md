# プラグインのクリップ型とXMLシリアライズ

Metasiaのプロジェクトファイルは、タイムラインをXMLとして保存します。プラグインが追加するクリップ型、視覚エフェクト型、音声エフェクト型も、ホストが用意する `MetasiaObjectXmlSerializer` を通して書き出しと読み込みを行います。ここではプラグインの型をプロジェクトファイルへ保存できるようにする条件を説明します。

## 対象になる型

- クリップ型は `Metasia.Core.Objects.Clips.ClipObject` を継承します。
- 視覚エフェクト型は `Metasia.Core.Objects.VisualEffects.VisualEffectBase` を継承します。
- 音声エフェクト型は `Metasia.Core.Objects.AudioEffects.AudioEffectBase` を継承します。
- クリップ型とエフェクト型は公開のクラスにします。
- 公開の引数なしコンストラクターを用意します。`ClipObject` 側のコンストラクターを呼ぶ場合も、引数なしの公開コンストラクターが必要です。
- 型の識別子属性を付けます。クリップは `ClipTypeIdentifierAttribute`、視覚エフェクトは `VisualEffectIdentifierAttribute`、音声エフェクトは `AudioEffectIdentifierAttribute` です。
- 型識別子は英字で始まり、英字、数字、アンダースコア、ピリオド、ハイフンだけを64文字以内で使えます。末尾のピリオドとハイフン、連続するピリオドは使えません。
- プラグインのクラスは `IClipTypeProvider` などの型提供インターフェースを実装し、対象の型を返します。

例です。

```csharp
using Metasia.Core.Attributes;
using Metasia.Core.Objects.Clips;

[ClipTypeIdentifier("MyClip", FallbackText = "マイクリップ")]
public sealed class MyClip : ClipObject
{
    public MyClip()
    {
    }

    [EditableProperty("Label")]
    public string Label { get; set; } = string.Empty;
}
```

`DisplayKey` を指定すると、ホストの言語リソースに同じキーがある場合にその表示名を使います。FallbackText と Identifier は、リソースが見つからないときの表示名に使われます。

## 保存されるメンバー

`XmlSerializer` は、クラスの公開された読み書き可能なプロパティと公開フィールドをXMLにします。プラグインが追加したプロパティも、次の形なら保存されます。

- 公開の読み書き可能なプロパティ。getterとsetterの両方が必要です。
- 公開フィールド。
- 値は文字列、整数、小数、真偽値、列挙型、それらを要素に持つ配列や `List<T>` など、`XmlSerializer` が扱える型です。
- 入れ子にするクラスは公開クラスにし、公開の引数なしコンストラクターを用意します。

保存したくないプロパティには `[XmlIgnore]` を付けます。イベントとインデクサー、非公開フィールドは保存されません。たとえば `ClipObject.TimelineDisplayTextChanged` と `NotifyTimelineDisplayTextChanged` は保存対象になりません。

次の型やメンバーは、`XmlSerializer` で表現できないか、実行時に例外になります。

- 公開の引数なしコンストラクターがないクラス。
- インターフェース型や抽象型のプロパティ。ホストが登録するクリップやエフェクトの一覧は専用の型情報で扱いますが、プラグイン独自のプロパティにインターフェース型を使うと保存できません。
- `Dictionary<TKey, TValue>` や `HashSet<T>` など、`XmlSerializer` が要素の型を決められないコレクション。
- `object` 型、デリゲート、`IntPtr`、スレッドやファイルハンドルなどの実行時リソース。
- 多次元配列や、要素の型が公開されていないコレクション。

プロパティの型を迷う場合は、単純な公開クラスと `List<T>`、配列にしておくと安全です。

## 型IDと保存形式

プロジェクトファイルのタイムラインXMLには、オブジェクトの要素へホストが `typeId` と `typeKind` 属性を付けます。`typeId` は `<プラグイン識別子>:<型識別子>` の形式です。たとえば、プラグイン識別子が `com.example.sample`、クリップ型の識別子が `MyClip` なら `com.example.sample:MyClip` になります。

`typeKind` はクリップなら `Clip`、視覚エフェクトなら `VisualEffect`、音声エフェクトなら `AudioEffect` です。読み込み時はこの情報と登録済みの型の対応から実際の型を決めます。プラグインの型は、プラグインの読み込み時に型カタログへ登録されます。型カタログにない型を含むプロジェクトは、未知のクリップやエフェクトとして保持され、プラグインを有効にして開き直すと元の型として読み込まれます。

クリップは基底型の `ClipObject` 要素として保存され、派生型のクラス名が `xsi:type` 属性に入ります。例として `Text` は `<ClipObject xsi:type="Text" typeId="metasia/core:Text" typeKind="Clip">` になります。視覚エフェクトと音声エフェクトも同じ形式で、基底型の要素に `xsi:type` が付きます。読み込み時は登録済みの型と `xsi:type` のクラス名から実体を決めます。`typeId` は未知の型を検出するためのメタデータで、プラグインの型識別子と対応します。クラス名を変更すると既存のプロジェクトファイルを読み込めなくなるため、クラス名は変えないでください。

## 複製と保存の確認

`ClipObject.CreateCopy()` は、`XmlSerializer` で自身をシリアライズしてからデシリアライズし、Idを変更して複製を作ります。複製が正しくできることは、保存可能性の確認にも使えます。プラグインの型では、次の点を確認してください。

- プロジェクトに追加し、保存してエディタを再起動し、読み込める。
- クリップの分割やテンプレート保存で複製しても、追加したプロパティの値が保持される。
- 既定値を持つプロパティを追加したとき、古いプロジェクトファイルにその要素がなくても、コンストラクターの既定値で読み込める。
- プロパティのsetterで例外的な副作用を起こさない。読み込み時にもsetterが呼ばれる。
- 入れ子の独自クラスにも公開の引数なしコンストラクターがある。

## よくある失敗

- 引数なしコンストラクターを `private` にしている。ホストの型検証と `XmlSerializer` の両方で失敗します。
- プロパティを読み取り専用にしている。読み込み時に値が復元されません。
- コンストラクターで作ったコレクションをgetterだけのプロパティで公開している。読み込み結果を保持できないことがあります。
- 型識別子にスラッシュや空白、`..`、末尾のピリオドやハイフンを含めている。型の登録で弾かれます。
- プロパティにインターフェース型を使っている。実行時に `InvalidOperationException` や保存時の例外になります。
- 独自の型をコレクション要素にしているのに、要素の型が公開されていない。`XmlSerializer` が型を解決できません。

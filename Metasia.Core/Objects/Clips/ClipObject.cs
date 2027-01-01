using Metasia.Core.Attributes;
using Metasia.Core.Render;
using Metasia.Core.Xml;

namespace Metasia.Core.Objects.Clips
{
    /// <summary>
    /// タイムラインに置くクリップの基底クラス。プラグインのクリップ型はこの型を継承する。
    /// プロジェクトファイルへ保存できるようにするには、公開クラスにし、公開の引数なしコンストラクターを用意し、
    /// <see cref="Metasia.Core.Attributes.ClipTypeIdentifierAttribute"/>を付け、プラグインではIClipTypeProviderから型を返して登録されるようにする。
    /// 保存されるのは公開の読み書き可能なプロパティと公開フィールドで、
    /// 単純な値はgetterとsetterの両方が必要。コレクションはgetterだけを公開してコンストラクターで初期化し、要素を追加して復元できる。
    /// </summary>
    [Serializable]
    public class ClipObject : IMetasiaObject
    {
        /// <summary>
        /// オブジェクト固有のID
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// オブジェクトの先頭フレーム
        /// </summary>
        public int StartFrame = 0;

        /// <summary>
        /// オブジェクトの終端フレーム
        /// </summary>
        public int EndFrame = 100;

        /// <summary>
        /// オブジェクトを有効にするか
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// オブジェクトの初期化
        /// </summary>
        /// <param name="id">オブジェクト固有のID</param>

        public ClipObject(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("ID cannot be null or whitespace", nameof(id));
            }
            Id = id;
        }

        public ClipObject()
        {
        }

        /// <summary>
        /// このクリップが占めるフレーム区間。開始フレームが終了フレームより大きい場合は例外になる。
        /// </summary>
        internal FrameRange Range => new FrameRange(StartFrame, EndFrame);

        /// <summary>
        /// 指定したフレームにオブジェクトが存在するか否か
        /// </summary>
        /// <param name="frame">気になるフレーム</param>
        /// <returns>存在すればtrue</returns>
        public bool IsExistFromFrame(int frame)
        {
            if (StartFrame > EndFrame) return false;
            return Range.Contains(frame);
        }

        /// <summary>
        /// 指定したフレームでクリップを分割する
        /// </summary>
        /// <param name="splitFrame">分割フレーム</param>
        /// <param name="context">分割コンテキスト（フレームレート等）。nullの場合はメディア開始位置調整なし</param>
        /// <returns>分割後の2つのクリップ（前半と後半）</returns>
        public virtual (ClipObject firstClip, ClipObject secondClip) SplitAtFrame(int splitFrame, SplitContext? context = null)
        {
            if (splitFrame <= StartFrame || splitFrame >= EndFrame)
            {
                throw new ArgumentException("分割フレームはクリップの開始フレームより大きく、終了フレームより小さい必要があります。", nameof(splitFrame));
            }

            var (firstRange, secondRange) = new FrameRange(StartFrame, EndFrame).Split(splitFrame);

            var firstClip = CreateCopy();
            firstClip.Id = Guid.NewGuid().ToString();
            firstClip.StartFrame = firstRange.Start;
            firstClip.EndFrame = firstRange.End;

            var secondClip = CreateCopy();
            secondClip.Id = Guid.NewGuid().ToString();
            secondClip.StartFrame = secondRange.Start;
            secondClip.EndFrame = secondRange.End;

            return (firstClip, secondClip);
        }

        /// <summary>
        /// タイムライン上のクリップに表示する文字列を返す。
        /// nullまたは空白を返すと、エディタは種類名を表示する。
        /// UIスレッドから頻繁に呼ばれるため、重い処理や待機を伴う処理を行わないこと。
        /// 戻り値が変わる内部状態の変更の後は<see cref="NotifyTimelineDisplayTextChanged"/>を呼ぶこと。
        /// </summary>
        public virtual string? GetTimelineDisplayText()
        {
            return null;
        }

        /// <summary>
        /// タイムラインに表示する文字列が変わったときに発生する。
        /// クリップの内部状態が変わり<see cref="GetTimelineDisplayText"/>の結果が変わったとき、UIスレッドで発生させる。
        /// ホストはこのイベントを受けてタイムラインの表示名を更新する。
        /// </summary>
        public event EventHandler? TimelineDisplayTextChanged;

        /// <summary>
        /// タイムラインに表示する文字列が変わったことをホストへ通知する。
        /// 状態を変更した後にUIスレッドで呼ぶこと。イベントとして<see cref="TimelineDisplayTextChanged"/>が発生する。
        /// </summary>
        protected void NotifyTimelineDisplayTextChanged()
        {
            TimelineDisplayTextChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// クリップのコピーを作成する
        /// </summary>
        /// <returns>コピーされたクリップ</returns>
        protected virtual ClipObject CreateCopy()
        {
            var xml = MetasiaObjectXmlSerializer.Serialize(this);
            var copy = (ClipObject)MetasiaObjectXmlSerializer.Deserialize(GetType(), xml);
            copy.Id = Id + "_copy";
            return copy;
        }
    }
}

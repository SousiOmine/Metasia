using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Project;

namespace Metasia.Core.Encode;

/// <summary>
/// プロジェクトをエンコードするオブジェクトの抽象化インターフェース
/// </summary>
public interface IEncoder
{
    /// <summary>
    /// エンコード過程の進捗率を0~100で表す
    /// </summary>
    double ProgressRate { get; }

    /// <summary>
    /// エンコーダの現在の状態
    /// </summary>
    EncoderState Status { get; }

    /// <summary>
    /// エンコードの進捗に変化があった時に呼び出される
    /// </summary>
    event EventHandler<EventArgs> StatusChanged;

    /// <summary>
    /// エンコードが開始された時に呼び出される
    /// </summary>
    event EventHandler<EventArgs> EncodeStarted;

    /// <summary>
    /// エンコードが正常に終了した時に呼び出される
    /// </summary>
    event EventHandler<EventArgs> EncodeCompleted;

    /// <summary>
    /// エンコードが異常終了した時に呼び出される
    /// </summary>
    event EventHandler<EventArgs> EncodeFailed;

    void Initialize(EncodeRequest request);

    /// <summary>
    /// エンコードを開始する
    /// </summary>
    void Start();

    /// <summary>
    /// エンコードを中止する。
    /// Canceled状態は、エンコード処理が実際に停止した後に設定すること。
    /// 停止前に設定すると、呼び出し側がリソースを破棄して実行中の処理と競合する。
    /// </summary>
    void CancelRequest();

    enum EncoderState
    {
        Waiting,
        Encoding,
        Completed,
        Failed,
        Canceled
    }
}

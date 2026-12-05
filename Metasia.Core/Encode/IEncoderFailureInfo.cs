namespace Metasia.Core.Encode;

/// <summary>
/// エンコーダーが最後に失敗したときの例外を公開する。
/// </summary>
public interface IEncoderFailureInfo
{
    Exception? LastError { get; }
}

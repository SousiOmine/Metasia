namespace Metasia.Core.Sounds
{
    /// <summary>
    /// 音声チャンクを定義するインターフェース
    /// </summary>
    public interface IAudioChunk
    {
        /// <summary>
        /// 音声サンプル配列。ミックスの途中では [-1, 1] を超えることがある。
        /// [-1, 1] への切り詰めは再生や書き出しの最終出力の直前で行う。
        /// </summary>
        double[] Samples { get; }

        /// <summary>
        /// 音声フォーマット
        /// </summary>
        IAudioFormat Format { get; }

        /// <summary>
        /// 音声の長さ（サンプル数）
        /// </summary>
        long Length { get; }
    }
}

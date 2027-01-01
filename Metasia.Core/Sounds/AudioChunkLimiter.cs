namespace Metasia.Core.Sounds;

/// <summary>
/// 最終出力の直前に音声サンプルを [-1, 1] へ収めるリミッター。
/// ミックスの途中では範囲を制限せず、エンコードや再生の出力境界でだけ呼び出す。
/// 範囲を超えた値はそのまま切り詰める。
/// </summary>
public static class AudioChunkLimiter
{
    public const double MinValue = -1.0;

    public const double MaxValue = 1.0;

    /// <summary>
    /// 全サンプルを [-1, 1] へ切り詰めた新しいチャンクを返す。元のチャンクは変更しない。
    /// </summary>
    public static IAudioChunk Clip(IAudioChunk chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        var samples = new double[chunk.Samples.Length];
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = Math.Clamp(chunk.Samples[i], MinValue, MaxValue);
        }

        return new AudioChunk(chunk.Format, samples);
    }
}

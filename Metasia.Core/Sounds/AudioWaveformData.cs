namespace Metasia.Core.Sounds;

/// <summary>
/// 音声クリップ表示用の軽量なピークデータ。
/// Peaksは0から255の振幅で、1秒あたりPeaksPerSecond個の値を持つ。
/// </summary>
public sealed class AudioWaveformData
{
    public byte[] Peaks { get; init; } = [];

    public double PeaksPerSecond { get; init; }

    public double DurationSeconds { get; init; }
}

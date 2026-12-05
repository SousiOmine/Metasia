using Metasia.Core.Media;

namespace Metasia.Core.Sounds;

/// <summary>
/// 音声ファイルからクリップ表示用のピークデータを生成する。
/// 低いサンプリングレートで読み出し、1秒あたり100個程度の振幅に圧縮する。
/// </summary>
public static class AudioWaveformGenerator
{
    public const int DefaultPeaksPerSecond = 100;
    public const int DefaultTargetSampleRate = 1000;
    public const int DefaultChunkSeconds = 60;

    public static async Task<AudioWaveformData?> GenerateAsync(
        IAudioFileAccessor accessor,
        string path,
        double durationSeconds,
        int peaksPerSecond = DefaultPeaksPerSecond,
        int targetSampleRate = DefaultTargetSampleRate,
        int chunkSeconds = DefaultChunkSeconds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(accessor);

        if (string.IsNullOrWhiteSpace(path) || durationSeconds <= 0)
        {
            return null;
        }
        if (peaksPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(peaksPerSecond));
        }
        if (targetSampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSampleRate));
        }
        if (chunkSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSeconds));
        }

        if (targetSampleRate < peaksPerSecond)
        {
            targetSampleRate = peaksPerSecond;
        }

        long totalPeaks = (long)Math.Ceiling(durationSeconds * peaksPerSecond);
        if (totalPeaks <= 0)
        {
            return null;
        }

        var peaks = new byte[totalPeaks];
        long totalSamples = (long)Math.Ceiling(durationSeconds * targetSampleRate);
        long chunkSamples = Math.Max(1L, (long)chunkSeconds * targetSampleRate);

        long position = 0;
        while (position < totalSamples)
        {
            cancellationToken.ThrowIfCancellationRequested();

            long requestSamples = Math.Min(chunkSamples, totalSamples - position);
            AudioSampleResult result = await accessor
                .GetAudioBySampleAsync(path, position, requestSamples, targetSampleRate)
                .ConfigureAwait(false);

            if (!result.IsSuccessful || result.Chunk is null)
            {
                return null;
            }

            IAudioChunk chunk = result.Chunk;
            if (chunk.Length <= 0)
            {
                break;
            }

            if (chunk.Format.SampleRate != targetSampleRate)
            {
                chunk = AudioChunkConverter.ConvertToFormat(
                    chunk,
                    new AudioFormat(targetSampleRate, chunk.Format.ChannelCount),
                    requestSamples);
            }

            int channelCount = chunk.Format.ChannelCount;
            if (channelCount <= 0)
            {
                return null;
            }

            for (long frame = 0; frame < chunk.Length; frame++)
            {
                double peak = 0;
                long sampleIndex = frame * channelCount;

                for (var channel = 0; channel < channelCount; channel++)
                {
                    double value = Math.Abs(chunk.Samples[sampleIndex + channel]);
                    if (value > peak)
                    {
                        peak = value;
                    }
                }

                long peakIndex = (position + frame) * peaksPerSecond / targetSampleRate;
                if (peakIndex >= peaks.Length)
                {
                    break;
                }

                var byteValue = (byte)Math.Clamp((int)Math.Round(peak * 255.0), 0, 255);
                if (byteValue > peaks[peakIndex])
                {
                    peaks[peakIndex] = byteValue;
                }
            }

            position += chunk.Length;

            if (chunk.Length < requestSamples)
            {
                break;
            }
        }

        return new AudioWaveformData
        {
            Peaks = peaks,
            PeaksPerSecond = peaksPerSecond,
            DurationSeconds = durationSeconds
        };
    }
}

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Metasia.Core.Media;
using Metasia.Core.Sounds;
using NUnit.Framework;

namespace Metasia.Core.Tests.Sounds;

[TestFixture]
public class AudioWaveformGeneratorTests
{
    [Test]
    public async Task GenerateAsync_CreatesOnePeakPerHundredthSecond()
    {
        var accessor = new SineAccessor(amplitude: 0.5);

        AudioWaveformData? data = await AudioWaveformGenerator.GenerateAsync(
            accessor,
            "dummy.wav",
            durationSeconds: 10,
            peaksPerSecond: 100,
            targetSampleRate: 1000,
            chunkSeconds: 3);

        Assert.That(data, Is.Not.Null);
        Assert.That(data!.Peaks, Has.Length.EqualTo(1000));
        Assert.That(data.PeaksPerSecond, Is.EqualTo(100));
        Assert.That(data.DurationSeconds, Is.EqualTo(10));
        Assert.That(accessor.CallCount, Is.GreaterThan(1));
        Assert.That(data.Peaks, Has.Some.GreaterThan((byte)100));
    }

    [Test]
    public async Task GenerateAsync_SilenceProducesZeroPeaks()
    {
        var accessor = new SineAccessor(amplitude: 0.0);

        AudioWaveformData? data = await AudioWaveformGenerator.GenerateAsync(
            accessor,
            "dummy.wav",
            durationSeconds: 1,
            peaksPerSecond: 100,
            targetSampleRate: 1000,
            chunkSeconds: 1);

        Assert.That(data, Is.Not.Null);
        Assert.That(data!.Peaks, Has.All.EqualTo((byte)0));
    }

    [Test]
    public async Task GenerateAsync_ReturnsNullWhenAccessorFails()
    {
        var accessor = new FailingAccessor();

        AudioWaveformData? data = await AudioWaveformGenerator.GenerateAsync(
            accessor,
            "dummy.wav",
            durationSeconds: 1);

        Assert.That(data, Is.Null);
    }

    [Test]
    public async Task GenerateAsync_ReturnsNullForInvalidDuration()
    {
        var accessor = new SineAccessor(amplitude: 0.5);

        AudioWaveformData? data = await AudioWaveformGenerator.GenerateAsync(
            accessor,
            "dummy.wav",
            durationSeconds: 0);

        Assert.That(data, Is.Null);
    }

    [Test]
    [Explicit("負荷計測用")]
    public async Task Benchmark_TenMinutes()
    {
        var accessor = new SineAccessor(amplitude: 0.8);
        var stopwatch = Stopwatch.StartNew();

        AudioWaveformData? data = await AudioWaveformGenerator.GenerateAsync(
            accessor,
            "dummy.wav",
            durationSeconds: 600,
            peaksPerSecond: 100,
            targetSampleRate: 1000,
            chunkSeconds: 60);

        stopwatch.Stop();
        TestContext.WriteLine($"10分の波形生成: {stopwatch.ElapsedMilliseconds}ms, ピーク数={data?.Peaks.Length}, 呼び出し={accessor.CallCount}");
    }

    private sealed class SineAccessor : IAudioFileAccessor
    {
        private readonly double _amplitude;

        public SineAccessor(double amplitude)
        {
            _amplitude = amplitude;
        }

        public int CallCount { get; private set; }

        public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
        {
            return Task.FromResult(new AudioFileAccessorResult { IsSuccessful = false });
        }

        public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
        {
            CallCount++;
            var count = (int)sampleCount;
            const int channels = 2;
            var samples = new double[count * channels];

            for (var frame = 0; frame < count; frame++)
            {
                double value = _amplitude * Math.Sin(2 * Math.PI * 440 * (startSample + frame) / sampleRate);
                samples[frame * channels] = value;
                samples[frame * channels + 1] = value;
            }

            return Task.FromResult(new AudioSampleResult
            {
                IsSuccessful = true,
                Chunk = new AudioChunk(new AudioFormat(sampleRate, channels), samples),
                ActualStartSample = startSample,
                ActualSampleCount = count
            });
        }

        public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path)
        {
            return Task.FromResult<AudioMediaInfoResult?>(new AudioMediaInfoResult
            {
                IsSuccessful = true,
                Duration = TimeSpan.FromSeconds(600),
                SampleRate = 48000,
                Channels = 2
            });
        }
    }

    private sealed class FailingAccessor : IAudioFileAccessor
    {
        public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
        {
            return Task.FromResult(new AudioFileAccessorResult { IsSuccessful = false });
        }

        public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
        {
            return Task.FromResult(new AudioSampleResult { IsSuccessful = false, ErrorMessage = "test" });
        }

        public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path)
        {
            return Task.FromResult<AudioMediaInfoResult?>(null);
        }
    }
}

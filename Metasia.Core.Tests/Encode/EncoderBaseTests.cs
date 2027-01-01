using Metasia.Core.Encode;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Core.Sounds;
using SkiaSharp;

namespace Metasia.Core.Tests.Encode;

[TestFixture]
public class EncoderBaseTests
{
    [Test]
    public void Initialize_WhenSelectionIsDefault_UsesTimelineLastFrame()
    {
        var encoder = new TestEncoder();
        var timeline = CreateTimelineWithLastFrame(120);
        var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));

        var accessor = new FakeMediaAccessor();
        encoder.Initialize(new EncodeRequest(
            project.Info,
            timeline,
            project.Timelines,
            accessor,
            accessor,
            accessor,
            ".",
            "out.mp4"));

        Assert.That(encoder.ExposedFrameCount, Is.EqualTo(121));
    }

    [Test]
    public void Initialize_WhenSelectionRangeIsReversed_NormalizesRange()
    {
        var encoder = new TestEncoder();
        var timeline = CreateTimelineWithLastFrame(120);
        var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));
        timeline.SelectionStart = 80;
        timeline.SelectionEnd = 20;

        var accessor = new FakeMediaAccessor();
        encoder.Initialize(new EncodeRequest(
            project.Info,
            timeline,
            project.Timelines,
            accessor,
            accessor,
            accessor,
            ".",
            "out.mp4"));

        Assert.That(encoder.ExposedFrameCount, Is.EqualTo(61));
    }

    [Test]
    public void Dispose_DoesNotDisposeRequestAccessors()
    {
        var encoder = new TestEncoder();
        var timeline = CreateTimelineWithLastFrame(120);
        var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));

        var accessor = new DisposableFakeMediaAccessor();
        encoder.Initialize(new EncodeRequest(
            project.Info,
            timeline,
            project.Timelines,
            accessor,
            accessor,
            accessor,
            ".",
            "out.mp4"));

        encoder.Dispose();

        Assert.That(accessor.IsDisposed, Is.False);
    }

    [Test]
    public async Task GetAudioChunkAsync_SingleFrameSelection_ProducesOneFrameOfAudio()
    {
        var encoder = new TestEncoder();
        var timeline = new TimelineObject("timeline");
        var layer = new LayerObject("layer", "layer");
        layer.Objects.Add(new AudioObject("clip")
        {
            StartFrame = 10,
            EndFrame = 10,
            AudioPath = MediaPath.CreateFromPath(".", "audio.wav"),
            Volume = 100,
        });
        timeline.Layers.Add(layer);
        timeline.SelectionStart = 10;
        timeline.SelectionEnd = 10;
        var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 44100, 2));
        var accessor = new FakeMediaAccessorWithTone();
        encoder.Initialize(new EncodeRequest(
            project.Info,
            timeline,
            project.Timelines,
            accessor,
            accessor,
            accessor,
            ".",
            "out.mp4"));

        int sampleRate = 44100;
        int frameSamples = sampleRate / 60;
        var chunk = await encoder.GetAudioChunkAsyncForTest(0, frameSamples * 2L, sampleRate, 2);

        Assert.That(encoder.ExposedFrameCount, Is.EqualTo(1));
        Assert.That(chunk.Samples.Take(frameSamples * 2).All(s => Math.Abs(s - 1.0) < 0.0001), Is.True);
        Assert.That(chunk.Samples.Skip(frameSamples * 2).All(s => Math.Abs(s) < 0.0001), Is.True);
    }

    [Test]
    public async Task GetAudioChunkAsync_LoudMix_IsLimitedToFullScale()
    {
        var encoder = new TestEncoder();
        var timeline = new TimelineObject("timeline");
        for (int i = 0; i < 2; i++)
        {
            var layer = new LayerObject($"layer-{i}", $"layer-{i}");
            layer.Objects.Add(new AudioObject($"clip-{i}")
            {
                StartFrame = 0,
                EndFrame = 119,
                AudioPath = MediaPath.CreateFromPath(".", "audio.wav"),
                Volume = 100,
            });
            timeline.Layers.Add(layer);
        }
        timeline.SelectionStart = 0;
        timeline.SelectionEnd = 119;
        var project = new MetasiaProject(new ProjectInfo(60, new SKSize(1920, 1080), 44100, 2));
        var accessor = new FakeMediaAccessorWithTone();
        encoder.Initialize(new EncodeRequest(
            project.Info,
            timeline,
            project.Timelines,
            accessor,
            accessor,
            accessor,
            ".",
            "out.mp4"));

        var chunk = await encoder.GetAudioChunkAsyncForTest(0, 441, 44100, 2);

        Assert.That(chunk.Samples.All(s => s >= -1.0 && s <= 1.0), Is.True);
        Assert.That(chunk.Samples.All(s => Math.Abs(s - 1.0) < 0.0001), Is.True);
    }

    private static TimelineObject CreateTimelineWithLastFrame(int lastFrame)
    {
        var timeline = new TimelineObject("timeline");
        var layer = new LayerObject();
        var clip = new ImageObject
        {
            StartFrame = 0,
            EndFrame = lastFrame,
            ImagePath = MediaPath.CreateFromPath(".", "image.png")
        };

        layer.Objects.Add(clip);
        timeline.Layers.Add(layer);
        return timeline;
    }

    private sealed class TestEncoder : EncoderBase
    {
        public int ExposedFrameCount => FrameCount;

        public Task<IAudioChunk> GetAudioChunkAsyncForTest(long startSample, long sampleCount, int sampleRate, int channelCount)
            => GetAudioChunkAsync(startSample, sampleCount, sampleRate, channelCount, CancellationToken.None);

        public override double ProgressRate { get; protected set; }
        public override event EventHandler<EventArgs> StatusChanged = delegate { };
        public override event EventHandler<EventArgs> EncodeStarted = delegate { };
        public override event EventHandler<EventArgs> EncodeCompleted = delegate { };
        public override event EventHandler<EventArgs> EncodeFailed = delegate { };

        public override void CancelRequest()
        {
        }

        public override void Start()
        {
        }
    }

    private sealed class DisposableFakeMediaAccessor : FakeMediaAccessor, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    private sealed class FakeMediaAccessorWithTone : FakeMediaAccessor, IAudioFileAccessor
    {
        public new Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
        {
            var samples = new double[sampleCount * 2];
            Array.Fill(samples, 1.0);
            return Task.FromResult(new AudioSampleResult
            {
                IsSuccessful = true,
                Chunk = new AudioChunk(new AudioFormat(sampleRate, 2), samples),
            });
        }
    }

    private class FakeMediaAccessor : IImageFileAccessor, IVideoFileAccessor, IAudioFileAccessor
    {
        public Task<ImageFileAccessorResult> GetImageAsync(string path)
            => Task.FromResult(new ImageFileAccessorResult { IsSuccessful = false, Image = null });

        public Task<VideoFileAccessorResult> GetImageAsync(string path, TimeSpan time)
            => Task.FromResult(new VideoFileAccessorResult { IsSuccessful = false, Image = null });

        public Task<VideoFileAccessorResult> GetImageAsync(string path, int frame)
            => Task.FromResult(new VideoFileAccessorResult { IsSuccessful = false, Image = null });

        public Task<AudioFileAccessorResult> GetAudioAsync(string path, TimeSpan? startTime = null, TimeSpan? duration = null)
            => Task.FromResult(new AudioFileAccessorResult { IsSuccessful = false, Chunk = null });

        public Task<AudioSampleResult> GetAudioBySampleAsync(string path, long startSample, long sampleCount, int sampleRate)
            => Task.FromResult(new AudioSampleResult { IsSuccessful = false, Chunk = null });

        public Task<VideoMediaInfoResult?> GetVideoMediaInfoAsync(string path)
            => Task.FromResult<VideoMediaInfoResult?>(null);

        public Task<AudioMediaInfoResult?> GetAudioMediaInfoAsync(string path)
            => Task.FromResult<AudioMediaInfoResult?>(null);
    }
}

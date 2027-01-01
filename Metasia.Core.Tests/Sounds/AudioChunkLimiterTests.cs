using Metasia.Core.Sounds;

namespace Metasia.Core.Tests.Sounds;

[TestFixture]
public class AudioChunkLimiterTests
{
    [Test]
    public void Clip_ClampsSamplesOutsideFullScale()
    {
        var source = new AudioChunk(new AudioFormat(44100, 2), new[] { 0.5, -0.5, 1.5, -1.5, 1.0, -1.0 });

        var result = AudioChunkLimiter.Clip(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Format, Is.EqualTo(source.Format));
            Assert.That(result.Samples, Is.EqualTo(new[] { 0.5, -0.5, 1.0, -1.0, 1.0, -1.0 }));
        });
    }

    [Test]
    public void Clip_EmptyChunk_ReturnsEmptyChunk()
    {
        var source = new AudioChunk(new AudioFormat(44100, 2), 0);

        var result = AudioChunkLimiter.Clip(source);

        Assert.That(result.Length, Is.Zero);
    }

    [Test]
    public void Clip_DoesNotChangeSourceChunk()
    {
        var source = new AudioChunk(new AudioFormat(44100, 2), new[] { 2.0, -2.0 });

        _ = AudioChunkLimiter.Clip(source);

        Assert.That(source.Samples, Is.EqualTo(new[] { 2.0, -2.0 }));
    }
}

using Metasia.Core.Sounds;
using Metasia.Editor.Services;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services.Audio;

[TestFixture]
public class NullAudioServiceTests
{
    [Test]
    public void EnsureFormat_UpdatesFormatAndClearsQueue()
    {
        using var service = new NullAudioService();
        service.InsertQueue(new AudioChunk(new AudioFormat(44100, 2), 100));

        var result = service.EnsureFormat(48000, 6);

        Assert.That(result, Is.True);
        Assert.That(service.Format.SampleRate, Is.EqualTo(48000));
        Assert.That(service.Format.ChannelCount, Is.EqualTo(6));
        Assert.That(service.GetQueuedSamplesCount(), Is.EqualTo(0));
    }

    [Test]
    public void EnsureFormat_WithInvalidValues_ReturnsFalseAndKeepsFormat()
    {
        using var service = new NullAudioService();

        Assert.That(service.EnsureFormat(0, 2), Is.False);
        Assert.That(service.EnsureFormat(44100, 0), Is.False);
        Assert.That(service.Format.SampleRate, Is.EqualTo(44100));
        Assert.That(service.Format.ChannelCount, Is.EqualTo(2));
    }

    [Test]
    public void InsertQueue_CountsFramesPerChannel()
    {
        using var service = new NullAudioService();
        var format = new AudioFormat(44100, 2);

        service.InsertQueue(new AudioChunk(format, 100));
        service.InsertQueue(new AudioChunk(format, 50));

        Assert.That(service.GetQueuedSamplesCount(), Is.EqualTo(150));
    }

    [Test]
    public void ClearQueue_ResetsCount()
    {
        using var service = new NullAudioService();
        service.InsertQueue(new AudioChunk(new AudioFormat(44100, 2), 100));

        service.ClearQueue();

        Assert.That(service.GetQueuedSamplesCount(), Is.EqualTo(0));
    }

    [Test]
    public void InsertQueue_AfterDispose_Throws()
    {
        var service = new NullAudioService();
        service.Dispose();

        Assert.Throws<System.ObjectDisposedException>(() =>
            service.InsertQueue(new AudioChunk(new AudioFormat(44100, 2), 100)));
    }
}

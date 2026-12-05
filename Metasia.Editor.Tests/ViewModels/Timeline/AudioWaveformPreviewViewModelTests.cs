using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Audio;
using Metasia.Editor.ViewModels.Timeline;
using Moq;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Timeline;

[TestFixture]
public class AudioWaveformPreviewViewModelTests
{
    [Test]
    public void GetGain_WithoutFade_ReturnsClipVolume()
    {
        var clip = CreateClip(volume: 50);
        var viewModel = CreateViewModel(clip);

        Assert.That(viewModel.GetGain(0.0), Is.EqualTo(0.5).Within(0.001));
        Assert.That(viewModel.GetGain(0.5), Is.EqualTo(0.5).Within(0.001));
        Assert.That(viewModel.GetGain(1.0), Is.EqualTo(0.5).Within(0.001));
    }

    [Test]
    public void GetGain_WithFadeInAndOut_TapersBothEnds()
    {
        var clip = CreateClip(volume: 100);
        clip.AudioEffects.Add(new VolumeFadeEffect
        {
            In = new MetaDoubleParam(0.25),
            Out = new MetaDoubleParam(0.25)
        });
        var viewModel = CreateViewModel(clip);

        Assert.That(viewModel.GetGain(0.0), Is.EqualTo(0.0).Within(0.001));
        Assert.That(viewModel.GetGain(0.5), Is.EqualTo(1.0).Within(0.001));
        Assert.That(viewModel.GetGain(1.0), Is.EqualTo(0.0).Within(0.001));
    }

    [Test]
    public void OnClipChanged_RaisesGainVersionOnlyWhenGainChanges()
    {
        var clip = CreateClip(volume: 100);
        var viewModel = CreateViewModel(clip);

        viewModel.OnClipChanged();
        int initialVersion = viewModel.GainVersion;

        viewModel.OnClipChanged();
        Assert.That(viewModel.GainVersion, Is.EqualTo(initialVersion));

        clip.Volume = new MetaDoubleParam(50);
        viewModel.OnClipChanged();
        Assert.That(viewModel.GainVersion, Is.GreaterThan(initialVersion));
    }

    private static AudioObject CreateClip(double volume)
    {
        return new AudioObject("clip")
        {
            StartFrame = 0,
            EndFrame = 59,
            Volume = new MetaDoubleParam(volume)
        };
    }

    private static AudioWaveformPreviewViewModel CreateViewModel(AudioObject clip)
    {
        var projectState = new Mock<IProjectState>();
        var waveformService = new Mock<IAudioWaveformService>();

        return new AudioWaveformPreviewViewModel(clip, waveformService.Object, projectState.Object);
    }
}

using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Audio;
using Moq;
using NUnit.Framework;
using SkiaSharp;

namespace Metasia.Editor.Tests.Models.States;

[TestFixture]
public class PlaybackStateTests
{
    private static PlaybackState CreatePlaybackState(ProjectInfo? projectInfo)
    {
        var projectState = new Mock<IProjectState>();
        projectState.Setup(x => x.CurrentProjectInfo).Returns(projectInfo);

        var settingsService = new Mock<ISettingsService>();
        settingsService.Setup(x => x.CurrentSettings).Returns(new EditorSettings());

        return new PlaybackState(projectState.Object, new FakeAudioPlaybackService(), new MediaAccessorRouter(settingsService.Object));
    }

    [Test]
    public void SamplingRate_FollowsProjectSetting()
    {
        var state = CreatePlaybackState(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));

        Assert.That(state.SamplingRate, Is.EqualTo(48000));
    }

    [Test]
    public void AudioChannels_FollowsProjectSetting()
    {
        var state = CreatePlaybackState(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 6));

        Assert.That(state.AudioChannels, Is.EqualTo(6));
    }

    [Test]
    public void AudioChannels_ReturnsDefaultWhenProjectInfoIsMissing()
    {
        var state = CreatePlaybackState(null);

        Assert.That(state.SamplingRate, Is.EqualTo(PlaybackState.DefaultSamplingRate));
        Assert.That(state.AudioChannels, Is.EqualTo(PlaybackState.DefaultAudioChannels));
    }

    [Test]
    public void AudioChannels_ReturnsDefaultWhenSamplingRateIsNotPositive()
    {
        var state = CreatePlaybackState(new ProjectInfo(60, new SKSize(1920, 1080), 0, 2));

        Assert.That(state.SamplingRate, Is.EqualTo(PlaybackState.DefaultSamplingRate));
    }

    [Test]
    public void Pause_RaisesPlaybackPausedWithCurrentFrame()
    {
        using var state = CreatePlaybackState(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));
        PlaybackEventArgs? pausedArgs = null;
        state.PlaybackPaused += (_, e) => pausedArgs = e;

        state.Seek(12);
        state.Pause();

        Assert.That(pausedArgs, Is.Not.Null);
        Assert.That(pausedArgs!.CurrentFrame, Is.EqualTo(12));
    }

    [Test]
    public void SeekAndReRender_RaiseEventsWithCurrentFrame()
    {
        using var state = CreatePlaybackState(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));
        PlaybackEventArgs? seekedArgs = null;
        PlaybackEventArgs? frameArgs = null;
        PlaybackEventArgs? reRenderArgs = null;
        state.PlaybackSeeked += (_, e) => seekedArgs = e;
        state.PlaybackFrameChanged += (_, e) => frameArgs = e;
        state.ReRenderingRequested += (_, e) => reRenderArgs = e;

        state.Seek(30);
        state.RequestReRendering();

        Assert.That(seekedArgs, Is.Not.Null);
        Assert.That(seekedArgs!.CurrentFrame, Is.EqualTo(30));
        Assert.That(frameArgs, Is.Not.Null);
        Assert.That(frameArgs!.CurrentFrame, Is.EqualTo(30));
        Assert.That(reRenderArgs, Is.Not.Null);
        Assert.That(reRenderArgs!.CurrentFrame, Is.EqualTo(30));
    }

    private sealed class FakeAudioPlaybackService : IAudioPlaybackService
    {
        public bool IsPlaying { get; private set; }

        public long CurrentSample { get; private set; }

        public void Play(TimelineObject timeline, ProjectInfo projectInfo, long startSample, double speed, int samplingRate, int audioChannels, Metasia.Core.Media.IAudioFileAccessor audioFileAccessor, string projectPath, IReadOnlyDictionary<string, TimelineObject> availableTimelines)
        {
            IsPlaying = true;
            CurrentSample = startSample;
        }

        public void Pause()
        {
            IsPlaying = false;
        }
    }
}

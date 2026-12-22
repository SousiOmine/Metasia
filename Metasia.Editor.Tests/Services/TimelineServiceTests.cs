using System;
using System.IO;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Timelines;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class TimelineServiceTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_tempDirectory, true);
    }

    private static ClipObject CreateClip(string id, int startFrame, int endFrame)
    {
        return new ClipObject(id)
        {
            StartFrame = startFrame,
            EndFrame = endFrame
        };
    }

    private (ProjectState State, TimelineService Service, TimelineObject Timeline, LayerObject Layer1, LayerObject Layer2, ClipObject ClipA, ClipObject ClipB, ClipObject ClipC, ClipObject ClipD) CreateFixture()
    {
        var state = new ProjectState();
        var service = new TimelineService(state);
        var timeline = new TimelineObject("Timeline1");
        var layer1 = new LayerObject("Layer1", "Layer 1");
        var layer2 = new LayerObject("Layer2", "Layer 2");
        ClipObject clipA = CreateClip("A", 0, 10);
        ClipObject clipB = CreateClip("B", 20, 30);
        ClipObject clipC = CreateClip("C", 100, 110);
        ClipObject clipD = CreateClip("D", 5, 25);
        layer1.Objects.Add(clipA);
        layer1.Objects.Add(clipB);
        layer1.Objects.Add(clipC);
        layer2.Objects.Add(clipD);
        timeline.Layers.Add(layer1);
        timeline.Layers.Add(layer2);

        MetasiaEditorProject project = CreateProject(timeline.Id);
        project.Timelines.Add(timeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        return (state, service, timeline, layer1, layer2, clipA, clipB, clipC, clipD);
    }

    private MetasiaEditorProject CreateProject(string rootTimelineId)
    {
        return new MetasiaEditorProject(
            new DirectoryEntity(_tempDirectory),
            new MetasiaProjectFile
            {
                RootTimelineId = rootTimelineId,
                Framerate = 24,
                Resolution = new VideoResolution { Width = 1280, Height = 720 },
                AudioSamplingRate = 48000,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
    }

    [Test]
    public void FindClips_ReturnsOverlappingClipsInLayerAndClipOrder()
    {
        var fixture = CreateFixture();

        var results = fixture.Service.FindClips(fixture.Timeline, 10, 20);

        Assert.That(results.Select(r => r.Clip), Is.EqualTo(new[] { fixture.ClipA, fixture.ClipB, fixture.ClipD }));
        Assert.That(results[0].Timeline, Is.SameAs(fixture.Timeline));
        Assert.That(results[0].Layer, Is.SameAs(fixture.Layer1));
        Assert.That(results[2].Layer, Is.SameAs(fixture.Layer2));
    }

    [Test]
    public void FindClips_DoesNotRebaseFramesToSearchRange()
    {
        var fixture = CreateFixture();

        var results = fixture.Service.FindClips(fixture.Timeline, 10, 20);

        Assert.That(results[0].Clip.StartFrame, Is.EqualTo(0));
        Assert.That(results[0].Clip.EndFrame, Is.EqualTo(10));
        Assert.That(results[1].Clip.StartFrame, Is.EqualTo(20));
        Assert.That(results[1].Clip.EndFrame, Is.EqualTo(30));
    }

    [Test]
    public void FindClips_IncludesInactiveLayersAndClips()
    {
        var fixture = CreateFixture();
        fixture.Layer1.IsActive = false;
        fixture.ClipA.IsActive = false;

        var results = fixture.Service.FindClips(fixture.Timeline, 0, 10);

        Assert.That(results.Select(r => r.Clip), Is.EqualTo(new[] { fixture.ClipA, fixture.ClipD }));
    }

    [Test]
    public void FindClips_WithPredicate_FiltersResults()
    {
        var fixture = CreateFixture();

        var results = fixture.Service.FindClips(fixture.Timeline, 0, 200, clip => clip.Id == "B");

        Assert.That(results.Select(r => r.Clip), Is.EqualTo(new[] { fixture.ClipB }));
    }

    [Test]
    public void FindClips_SearchesOnlySpecifiedTimeline()
    {
        var fixture = CreateFixture();
        var otherTimeline = new TimelineObject("Timeline2");
        var otherLayer = new LayerObject("Layer3", "Layer 3");
        ClipObject otherClip = CreateClip("Other", 0, 50);
        otherLayer.Objects.Add(otherClip);
        otherTimeline.Layers.Add(otherLayer);
        fixture.State.CurrentProject!.Timelines.Add(otherTimeline);

        var results = fixture.Service.FindClips(fixture.Timeline, 0, 200);

        Assert.That(results.Select(r => r.Clip), Does.Not.Contain(otherClip));
    }

    [Test]
    public void FindClips_BoundariesAreInclusiveAndAdjacentClipsAreExcluded()
    {
        var fixture = CreateFixture();

        var inner = fixture.Service.FindClips(fixture.Timeline, 11, 19);
        Assert.That(inner.Select(r => r.Clip), Is.EqualTo(new[] { fixture.ClipD }));

        var empty = fixture.Service.FindClips(fixture.Timeline, 40, 50);
        Assert.That(empty, Is.Empty);
    }

    [Test]
    public void FindClips_ValidatesArgumentsAndProjectState()
    {
        var fixture = CreateFixture();

        Assert.Throws<ArgumentNullException>(() => fixture.Service.FindClips(null!, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Service.FindClips(fixture.Timeline, -1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Service.FindClips(fixture.Timeline, 20, 10));

        var foreignTimeline = new TimelineObject("Foreign");
        Assert.Throws<ArgumentException>(() => fixture.Service.FindClips(foreignTimeline, 0, 10));

        var closedState = new ProjectState();
        var closedService = new TimelineService(closedState);
        Assert.Throws<InvalidOperationException>(() => closedService.FindClips(foreignTimeline, 0, 10));

        var nonUiThreadService = new TimelineService(fixture.State, () => false);
        Assert.Throws<InvalidOperationException>(() => nonUiThreadService.FindClips(fixture.Timeline, 0, 10));
    }
}

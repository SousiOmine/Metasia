using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.Rendering;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Rendering;
using NUnit.Framework;
using SkiaSharp;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class RenderServiceTests
{
    private string _tempDirectory = null!;
    private readonly List<ProjectState> _states = [];

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (ProjectState state in _states)
        {
            state.Dispose();
        }
        _states.Clear();
        Directory.Delete(_tempDirectory, true);
    }

    [Test]
    public async Task RenderFrame_DefaultOptions_RendersProjectResolutionWithContent()
    {
        var fixture = CreateFixture();

        using SKImage image = await fixture.Service.RenderFrameAsync(fixture.Timeline, 0);

        Assert.That(image.Width, Is.EqualTo(320));
        Assert.That(image.Height, Is.EqualTo(240));
        using SKBitmap bitmap = SKBitmap.FromImage(image);
        Assert.That(bitmap.GetPixel(160, 120), Is.EqualTo(new SKColor(255, 0, 0, 255)));
    }

    [Test]
    public async Task RenderFrame_EmptyOptions_UsesProjectResolution()
    {
        var fixture = CreateFixture();

        using SKImage image = await fixture.Service.RenderFrameAsync(fixture.Timeline, 0, new RenderFrameOptions());

        Assert.That(image.Width, Is.EqualTo(320));
        Assert.That(image.Height, Is.EqualTo(240));
    }

    [Test]
    public async Task RenderFrame_SpecifiedResolution_RendersScaledImage()
    {
        var fixture = CreateFixture();

        using SKImage image = await fixture.Service.RenderFrameAsync(
            fixture.Timeline,
            0,
            new RenderFrameOptions { Width = 160, Height = 120 });

        Assert.That(image.Width, Is.EqualTo(160));
        Assert.That(image.Height, Is.EqualTo(120));
        using SKBitmap bitmap = SKBitmap.FromImage(image);
        Assert.That(bitmap.GetPixel(80, 60), Is.EqualTo(new SKColor(255, 0, 0, 255)));
    }

    [Test]
    public async Task RenderFrame_EmptyTimeline_ReturnsBlackImage()
    {
        var fixture = CreateFixture(includeShape: false);

        using SKImage image = await fixture.Service.RenderFrameAsync(fixture.Timeline, 0);

        using SKBitmap bitmap = SKBitmap.FromImage(image);
        Assert.That(bitmap.GetPixel(160, 120), Is.EqualTo(new SKColor(0, 0, 0, 255)));
    }

    [Test]
    public async Task RenderFrame_PartialResolution_ThrowsArgumentException()
    {
        var fixture = CreateFixture();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Service.RenderFrameAsync(fixture.Timeline, 0, new RenderFrameOptions { Width = 160 }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Service.RenderFrameAsync(fixture.Timeline, 0, new RenderFrameOptions { Height = 120 }));
    }

    [TestCase(0, 120)]
    [TestCase(160, 0)]
    [TestCase(-1, 120)]
    [TestCase(160, -1)]
    [TestCase(321, 120)]
    [TestCase(160, 241)]
    public async Task RenderFrame_InvalidResolution_ThrowsArgumentOutOfRangeException(int width, int height)
    {
        var fixture = CreateFixture();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            fixture.Service.RenderFrameAsync(
                fixture.Timeline,
                0,
                new RenderFrameOptions { Width = width, Height = height }));
    }

    [Test]
    public async Task RenderFrame_ValidatesFrameTimelineAndProject()
    {
        var fixture = CreateFixture();
        var foreignTimeline = new TimelineObject("Foreign");

        await Assert.ThrowsAsync<ArgumentNullException>(() => fixture.Service.RenderFrameAsync(null!, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => fixture.Service.RenderFrameAsync(fixture.Timeline, -1));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.RenderFrameAsync(foreignTimeline, 0));

        var closedState = Track(new ProjectState());
        var closedService = CreateService(closedState);
        await Assert.ThrowsAsync<InvalidOperationException>(() => closedService.RenderFrameAsync(fixture.Timeline, 0));
    }

    [Test]
    public async Task RenderFrame_OutsideUiThread_ThrowsInvalidOperationException()
    {
        var fixture = CreateFixture();
        var service = new RenderService(
            fixture.State,
            new EmptyImageFileAccessor(),
            new EmptyVideoFileAccessor(),
            new NullRenderSurfaceFactory(),
            () => false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RenderFrameAsync(fixture.Timeline, 0));
    }

    [Test]
    public async Task RenderFrame_WithCanceledToken_ThrowsOperationCanceledException()
    {
        var fixture = CreateFixture();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            fixture.Service.RenderFrameAsync(fixture.Timeline, 0, cancellationToken: cts.Token));
    }

    [Test]
    public async Task RenderFrame_ReturnsIndependentImages()
    {
        var fixture = CreateFixture();
        var shape = (ShapeObject)fixture.Timeline.Layers[0].Objects[0];

        using SKImage first = await fixture.Service.RenderFrameAsync(fixture.Timeline, 0);
        shape.Color = new ColorRgb8(0, 255, 0);
        using SKImage second = await fixture.Service.RenderFrameAsync(fixture.Timeline, 0);

        Assert.That(second, Is.Not.SameAs(first));
        using SKBitmap firstBitmap = SKBitmap.FromImage(first);
        using SKBitmap secondBitmap = SKBitmap.FromImage(second);
        Assert.That(firstBitmap.GetPixel(160, 120), Is.EqualTo(new SKColor(255, 0, 0, 255)));
        Assert.That(secondBitmap.GetPixel(160, 120), Is.EqualTo(new SKColor(0, 255, 0, 255)));
    }

    [Test]
    public async Task RenderFrame_RendersReferencedTimeline()
    {
        var state = Track(new ProjectState());
        var rootTimeline = new TimelineObject("Root");
        var childTimeline = new TimelineObject("Child");
        var rootLayer = new LayerObject("RootLayer", "Root Layer");
        var childLayer = new LayerObject("ChildLayer", "Child Layer");
        var reference = new TimelineReferenceObject("Reference")
        {
            StartFrame = 0,
            EndFrame = 30,
            TargetTimelineId = "Child",
            SourceStartFrame = new MetaDoubleParam(0)
        };
        var shape = CreateRedShape();
        rootLayer.Objects.Add(reference);
        rootTimeline.Layers.Add(rootLayer);
        childLayer.Objects.Add(shape);
        childTimeline.Layers.Add(childLayer);
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.Timelines.Add(rootTimeline);
        project.Timelines.Add(childTimeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();
        var service = CreateService(state);

        using SKImage image = await service.RenderFrameAsync(rootTimeline, 0);

        using SKBitmap bitmap = SKBitmap.FromImage(image);
        Assert.That(bitmap.GetPixel(160, 120), Is.EqualTo(new SKColor(255, 0, 0, 255)));
    }

    private (ProjectState State, RenderService Service, TimelineObject Timeline) CreateFixture(bool includeShape = true)
    {
        var state = Track(new ProjectState());
        var timeline = new TimelineObject("Timeline1");
        var layer = new LayerObject("Layer1", "Layer 1");
        if (includeShape)
        {
            layer.Objects.Add(CreateRedShape());
        }
        timeline.Layers.Add(layer);
        MetasiaEditorProject project = CreateProject(timeline.Id);
        project.Timelines.Add(timeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();
        return (state, CreateService(state), timeline);
    }

    private static ShapeObject CreateRedShape()
    {
        return new ShapeObject("Shape1")
        {
            StartFrame = 0,
            EndFrame = 30,
            Color = new ColorRgb8(255, 0, 0),
            Size = new MetaNumberParam<double>(100),
            Alpha = new MetaNumberParam<double>(0)
        };
    }

    private MetasiaEditorProject CreateProject(string rootTimelineId)
    {
        return new MetasiaEditorProject(
            new DirectoryEntity(_tempDirectory),
            new MetasiaProjectFile
            {
                RootTimelineId = rootTimelineId,
                Framerate = 30,
                Resolution = new VideoResolution { Width = 320, Height = 240 },
                AudioSamplingRate = 48000,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
    }

    private RenderService CreateService(IProjectState state)
    {
        return new RenderService(
            state,
            new EmptyImageFileAccessor(),
            new EmptyVideoFileAccessor(),
            new NullRenderSurfaceFactory());
    }

    private ProjectState Track(ProjectState state)
    {
        _states.Add(state);
        return state;
    }

    private sealed class EmptyImageFileAccessor : IImageFileAccessor
    {
        public Task<ImageFileAccessorResult> GetImageAsync(string path)
        {
            return Task.FromResult(new ImageFileAccessorResult { IsSuccessful = false });
        }
    }

    private sealed class EmptyVideoFileAccessor : IVideoFileAccessor
    {
        public Task<VideoFileAccessorResult> GetImageAsync(string path, TimeSpan time)
        {
            return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = false });
        }

        public Task<VideoFileAccessorResult> GetImageAsync(string path, int frame)
        {
            return Task.FromResult(new VideoFileAccessorResult { IsSuccessful = false });
        }

        public Task<VideoMediaInfoResult?> GetVideoMediaInfoAsync(string path)
        {
            return Task.FromResult<VideoMediaInfoResult?>(null);
        }
    }
}

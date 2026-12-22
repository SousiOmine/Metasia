using System;
using System.IO;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Xml;
using Metasia.Core.Render.Cache;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.ViewModels;
using Metasia.Editor.ViewModels.Timeline;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels;

[TestFixture]
public class TimelineViewModelTests
{
    [Test]
    public void HorizontalScrollPosition_WritesBackToTimelineViewState()
    {
        var timeline = new TimelineObject("RootTimeline");
        var projectState = new ProjectState();
        projectState.LoadProjectAsync(CreateProject(timeline)).GetAwaiter().GetResult();

        var viewState = new TimelineViewState();
        var editCommandManager = new EditCommandManager(projectState);
        using var viewModel = new TimelineViewModel(
            timeline,
            new DummyLayerButtonViewModelFactory(),
            new DummyLayerCanvasViewModelFactory(),
            new SelectionState(),
            new FakePlaybackState(),
            projectState,
            new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()),
            viewState,
            new FakeClipboardService());

        viewModel.HorizontalScrollPosition = 24;

        Assert.That(viewState.HorizontalScrollPosition, Is.EqualTo(24));
    }

    [Test]
    public void FramePerDip_ClampsToZoomRange()
    {
        var timeline = new TimelineObject("RootTimeline");
        var projectState = new ProjectState();
        projectState.LoadProjectAsync(CreateProject(timeline)).GetAwaiter().GetResult();
        var viewState = new TimelineViewState();
        var editCommandManager = new EditCommandManager(projectState);
        using var viewModel = new TimelineViewModel(
            timeline,
            new DummyLayerButtonViewModelFactory(),
            new DummyLayerCanvasViewModelFactory(),
            new SelectionState(),
            new FakePlaybackState(),
            projectState,
            new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()),
            viewState,
            new FakeClipboardService());

        viewModel.Frame_Per_DIP = 0.00001;
        Assert.That(viewModel.Frame_Per_DIP, Is.EqualTo(TimelineViewModel.MinFramePerDip));
        Assert.That(viewState.Frame_Per_DIP, Is.EqualTo(TimelineViewModel.MinFramePerDip));

        viewModel.Frame_Per_DIP = 1000.0;
        Assert.That(viewModel.Frame_Per_DIP, Is.EqualTo(TimelineViewModel.MaxFramePerDip));
        Assert.That(viewState.Frame_Per_DIP, Is.EqualTo(TimelineViewModel.MaxFramePerDip));
    }

    [Test]
    public void Constructor_RestoresFrameFromPlaybackState()
    {
        var timeline = new TimelineObject("RootTimeline");
        var projectState = new ProjectState();
        projectState.LoadProjectAsync(CreateProject(timeline)).GetAwaiter().GetResult();

        var viewState = new TimelineViewState
        {
            Frame_Per_DIP = 3.5
        };

        var playbackState = new FakePlaybackState();
        playbackState.Seek(42);

        var editCommandManager = new EditCommandManager(projectState);
        using var viewModel = new TimelineViewModel(
            timeline,
            new DummyLayerButtonViewModelFactory(),
            new DummyLayerCanvasViewModelFactory(),
            new SelectionState(),
            playbackState,
            projectState,
            new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()),
            viewState,
            new FakeClipboardService());

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Frame, Is.EqualTo(42));
            Assert.That(viewModel.CursorLeft, Is.EqualTo(147.0));
        });
    }

    [Test]
    public void PasteClips_PlacesClipsCreatesLayerAndUndoRestores()
    {
        var sourceTimeline = new TimelineObject("source");
        var sourceLayer = new LayerObject("source-layer", "Source");
        sourceTimeline.Layers.Add(sourceLayer);
        var sourceClip = new Text { Id = "clip-source", StartFrame = 10, EndFrame = 20 };
        sourceLayer.Objects.Add(sourceClip);
        var template = ClipTemplateSerializer.CreateFromClips([sourceClip], sourceTimeline);
        var xml = ClipTemplateSerializer.Serialize(template);

        var timeline = new TimelineObject("RootTimeline");
        var projectState = new ProjectState();
        projectState.LoadProjectAsync(CreateProject(timeline)).GetAwaiter().GetResult();
        var selectionState = new SelectionState();
        var editCommandManager = new EditCommandManager(projectState);
        var editingService = new EditingService(editCommandManager, projectState, new TypeRegistry());
        using var viewModel = new TimelineViewModel(
            timeline,
            new DummyLayerButtonViewModelFactory(),
            new DummyLayerCanvasViewModelFactory(),
            selectionState,
            new FakePlaybackState(),
            projectState,
            editingService,
            new TimelineViewState(),
            new FakeClipboardService(xml));

        viewModel.SeekFrame(50);
        viewModel.PasteClips();

        Assert.That(timeline.Layers, Has.Count.EqualTo(1));
        Assert.That(timeline.Layers[0].Objects, Has.Count.EqualTo(1));
        var pasted = timeline.Layers[0].Objects[0];
        Assert.That(pasted.StartFrame, Is.EqualTo(50));
        Assert.That(pasted.EndFrame, Is.EqualTo(60));
        Assert.That(selectionState.SelectedClips, Is.EqualTo(new[] { pasted }));

        editingService.Undo();

        Assert.That(timeline.Layers, Is.Empty);
    }

    private static MetasiaEditorProject CreateProject(params TimelineObject[] timelines)
    {
        var project = new MetasiaEditorProject(
            new DirectoryEntity(Path.GetTempPath()),
            new MetasiaProjectFile
            {
                Framerate = 60,
                Resolution = new VideoResolution { Width = 1920, Height = 1080 }
            });

        foreach (var timeline in timelines)
        {
            project.Timelines.Add(timeline);
        }

        return project;
    }

    private sealed class DummyLayerButtonViewModelFactory : ILayerButtonViewModelFactory
    {
        public LayerButtonViewModel Create(LayerObject targetLayerObject)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class DummyLayerCanvasViewModelFactory : ILayerCanvasViewModelFactory
    {
        public LayerCanvasViewModel Create(TimelineViewModel parentTimelineViewModel, LayerObject targetLayerObject)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        private string? _clips;

        public FakeClipboardService(string? clips = null)
        {
            _clips = clips;
        }

        public bool HasClips => !string.IsNullOrEmpty(_clips);

        public void StoreClips(string clipTemplateXml)
        {
            _clips = clipTemplateXml;
        }

        public string? GetStoredClips()
        {
            return _clips;
        }

        public void Clear()
        {
            _clips = null;
        }
    }

    private sealed class FakePlaybackState : IPlaybackState
    {
        public int CurrentFrame { get; private set; }
        public bool IsPlaying { get; private set; }
        public int SamplingRate => 44100;
        public int AudioChannels => 2;
        public IRenderImageCache? ImageCache => null;

        public event EventHandler<PlaybackEventArgs>? PlaybackStarted;
        public event EventHandler<PlaybackEventArgs>? PlaybackPaused;
        public event EventHandler<PlaybackEventArgs>? PlaybackSeeked;
        public event EventHandler<PlaybackEventArgs>? PlaybackFrameChanged;
        public event EventHandler<PlaybackEventArgs>? ReRenderingRequested;

        public void Play()
        {
            IsPlaying = true;
            PlaybackStarted?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Pause()
        {
            IsPlaying = false;
            PlaybackPaused?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Seek(int frame)
        {
            CurrentFrame = frame;
            PlaybackSeeked?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
            PlaybackFrameChanged?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void RequestReRendering()
        {
            ReRenderingRequested?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Dispose()
        {
        }
    }
}

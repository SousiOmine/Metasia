using System.IO;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Sounds;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class ProjectServiceTests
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

    [Test]
    public void RetrievalBeforeProjectLoad_ReturnsNullAndEmpty()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);

        Assert.That(service.ProjectInfo, Is.Null);
        Assert.That(service.Timelines, Is.Empty);
        Assert.That(service.CurrentTimeline, Is.Null);
    }

    [Test]
    public void RetrievalAfterProjectLoad_ReturnsProjectInfoTimelinesAndCurrentTimeline()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        TimelineObject secondTimeline = new("Timeline2");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.Timelines.Add(rootTimeline);
        project.Timelines.Add(secondTimeline);

        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        Assert.That(service.ProjectInfo, Is.Not.Null);
        Assert.That(service.ProjectInfo!.Framerate, Is.EqualTo(24));
        Assert.That(service.ProjectInfo.Size.Width, Is.EqualTo(1280));
        Assert.That(service.ProjectInfo.Size.Height, Is.EqualTo(720));
        Assert.That(service.ProjectInfo.AudioSamplingRate, Is.EqualTo(48000));
        Assert.That(service.ProjectInfo.AudioChannels, Is.EqualTo(2));
        Assert.That(service.ProjectInfo.AudioChannelLayout, Is.EqualTo(AudioChannelLayout.Stereo));
        Assert.That(service.Timelines, Is.EqualTo(new[] { rootTimeline, secondTimeline }));
        Assert.That(service.CurrentTimeline, Is.SameAs(rootTimeline));
    }

    [Test]
    public void ProjectInfo_ReturnsSnapshotCopy()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.Timelines.Add(rootTimeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        ProjectInfo? firstRead = service.ProjectInfo;
        firstRead!.Framerate = 60;
        firstRead.Size = new SkiaSharp.SKSize(640, 360);

        Assert.That(state.CurrentProjectInfo!.Framerate, Is.EqualTo(24));
        Assert.That(state.CurrentProjectInfo.Size.Width, Is.EqualTo(1280));
        Assert.That(service.ProjectInfo!.Framerate, Is.EqualTo(24));
        Assert.That(service.ProjectInfo.Size.Width, Is.EqualTo(1280));
    }

    [Test]
    public void Timelines_ReturnsSnapshotOfCurrentProject()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        TimelineObject addedLater = new("AddedLater");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.Timelines.Add(rootTimeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        IReadOnlyList<TimelineObject> beforeAdd = service.Timelines;
        project.Timelines.Add(addedLater);

        Assert.That(beforeAdd, Is.EqualTo(new[] { rootTimeline }));
        Assert.That(service.Timelines, Is.EqualTo(new[] { rootTimeline, addedLater }));
        Assert.That(service.Timelines, Is.Not.SameAs(project.Timelines));
    }

    [Test]
    public void ProjectAndTimelineEvents_AreForwarded()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        int projectLoaded = 0;
        int projectClosed = 0;
        int settingsChanged = 0;
        int timelineChanged = 0;
        int currentTimelineChanged = 0;
        ProjectLoadedEventArgs? loadedArgs = null;
        ProjectClosedEventArgs? closedArgs = null;
        ProjectSettingsChangedEventArgs? settingsArgs = null;
        TimelineChangedEventArgs? timelineArgs = null;
        CurrentTimelineChangedEventArgs? currentTimelineArgs = null;
        service.ProjectLoaded += (_, e) => { projectLoaded++; loadedArgs = e; };
        service.ProjectClosed += (_, e) => { projectClosed++; closedArgs = e; };
        service.ProjectSettingsChanged += (_, e) => { settingsChanged++; settingsArgs = e; };
        service.TimelineChanged += (_, e) => { timelineChanged++; timelineArgs = e; };
        service.CurrentTimelineChanged += (_, e) => { currentTimelineChanged++; currentTimelineArgs = e; };

        TimelineObject rootTimeline = new("RootTimeline");
        TimelineObject secondTimeline = new("Timeline2");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.Timelines.Add(rootTimeline);
        project.Timelines.Add(secondTimeline);

        state.LoadProjectAsync(project).GetAwaiter().GetResult();
        state.ApplyProjectSettings(new ProjectSettings(
            1920,
            1080,
            30,
            48000,
            AudioChannelLayout.Surround5_1));
        state.SetCurrentTimeline(secondTimeline);
        state.NotifyTimelineChanged();
        state.CloseProject();

        Assert.That(projectLoaded, Is.EqualTo(1));
        Assert.That(projectClosed, Is.EqualTo(1));
        Assert.That(settingsChanged, Is.EqualTo(1));
        Assert.That(timelineChanged, Is.EqualTo(1));
        Assert.That(currentTimelineChanged, Is.EqualTo(1));
        Assert.That(loadedArgs, Is.Not.Null);
        Assert.That(loadedArgs!.ProjectInfo, Is.Not.Null);
        Assert.That(loadedArgs.ProjectInfo!.Framerate, Is.EqualTo(24));
        Assert.That(loadedArgs.ProjectInfo.Size.Width, Is.EqualTo(1280));
        Assert.That(closedArgs, Is.Not.Null);
        Assert.That(settingsArgs, Is.Not.Null);
        Assert.That(settingsArgs!.ProjectInfo, Is.Not.Null);
        Assert.That(settingsArgs.ProjectInfo!.Framerate, Is.EqualTo(30));
        Assert.That(settingsArgs.ProjectInfo.Size.Width, Is.EqualTo(1920));
        Assert.That(settingsArgs.ProjectInfo.AudioChannels, Is.EqualTo(6));
        Assert.That(timelineArgs, Is.Not.Null);
        Assert.That(timelineArgs!.CurrentTimeline, Is.SameAs(secondTimeline));
        Assert.That(currentTimelineArgs, Is.Not.Null);
        Assert.That(currentTimelineArgs!.CurrentTimeline, Is.SameAs(secondTimeline));
    }

    [Test]
    public void ProjectDirectory_BeforeProjectLoad_ReturnsNull()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);

        Assert.That(service.ProjectDirectory, Is.Null);
    }

    [Test]
    public void ProjectDirectory_AfterProjectLoad_ReturnsProjectFileDirectory()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.ProjectFilePath = Path.Combine(_tempDirectory, "sample.mtpj");
        project.Timelines.Add(rootTimeline);

        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        Assert.That(service.ProjectDirectory, Is.EqualTo(_tempDirectory));
    }

    [Test]
    public void ProjectDirectory_WhenProjectFileIsUnsaved_ReturnsNull()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.ProjectFilePath = null;
        project.Timelines.Add(rootTimeline);

        state.LoadProjectAsync(project).GetAwaiter().GetResult();

        Assert.That(service.ProjectDirectory, Is.Null);
    }

    [Test]
    public void ProjectDirectory_AfterSaveAs_ReturnsNewDirectory()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.ProjectFilePath = Path.Combine(_tempDirectory, "first.mtpj");
        project.Timelines.Add(rootTimeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();
        string newDirectory = Path.Combine(_tempDirectory, "nested");
        Directory.CreateDirectory(newDirectory);
        project.ProjectFilePath = Path.Combine(newDirectory, "second.mtpj");

        Assert.That(service.ProjectDirectory, Is.EqualTo(newDirectory));
    }

    [Test]
    public void ProjectDirectory_AfterProjectClosed_ReturnsNull()
    {
        var state = new ProjectState();
        var service = new ProjectService(state);
        TimelineObject rootTimeline = new("RootTimeline");
        MetasiaEditorProject project = CreateProject(rootTimeline.Id);
        project.ProjectFilePath = Path.Combine(_tempDirectory, "sample.mtpj");
        project.Timelines.Add(rootTimeline);
        state.LoadProjectAsync(project).GetAwaiter().GetResult();
        Assert.That(service.ProjectDirectory, Is.Not.Null);

        state.CloseProject();

        Assert.That(service.ProjectDirectory, Is.Null);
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
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Render.Cache;
using Metasia.Core.Sounds;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Projects;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class ProjectLifecycleServiceTests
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
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, true);
        }
    }

    [Test]
    public async Task CreateNewProjectAsync_WithoutFilePath_CreatesUnsavedProjectWithSpecifiedSettings()
    {
        var harness = CreateHarness();
        int loadedCount = 0;
        harness.State.ProjectLoaded += () => loadedCount++;

        await harness.Service.CreateNewProjectAsync(new NewProjectOptions
        {
            Width = 640,
            Height = 360,
            Framerate = 24,
            AudioSamplingRate = 48000,
            AudioChannelLayout = AudioChannelLayout.Surround5_1
        });

        Assert.That(harness.State.CurrentProject, Is.Not.Null);
        Assert.That(harness.State.CurrentProject!.ProjectFilePath, Is.Null);
        Assert.That(harness.Service.CurrentProjectFilePath, Is.Null);
        Assert.That(harness.Service.IsDirty, Is.False);
        Assert.That(harness.State.CurrentProjectInfo!.Size.Width, Is.EqualTo(640));
        Assert.That(harness.State.CurrentProjectInfo.Size.Height, Is.EqualTo(360));
        Assert.That(harness.State.CurrentProjectInfo.Framerate, Is.EqualTo(24));
        Assert.That(harness.State.CurrentProjectInfo.AudioSamplingRate, Is.EqualTo(48000));
        Assert.That(harness.State.CurrentProjectInfo.AudioChannels, Is.EqualTo(6));
        Assert.That(harness.State.CurrentProjectInfo.AudioChannelLayout, Is.EqualTo(AudioChannelLayout.Surround5_1));
        Assert.That(harness.State.CurrentTimeline, Is.Not.Null);
        Assert.That(harness.State.CurrentTimeline!.Id, Is.EqualTo("RootTimeline"));
        Assert.That(loadedCount, Is.EqualTo(1));
    }

    [Test]
    public async Task CreateNewProjectAsync_WithFilePath_CreatesAndSavesProject()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "new-project.mtpj");

        await harness.Service.CreateNewProjectAsync(new NewProjectOptions
        {
            Width = 320,
            Height = 240,
            FilePath = filePath
        });

        string fullPath = Path.GetFullPath(filePath);
        Assert.That(File.Exists(fullPath), Is.True);
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(fullPath));
        Assert.That(harness.Service.IsDirty, Is.False);
        MetasiaEditorProject loaded = ProjectSaveLoadManager.Load(fullPath);
        Assert.That(loaded.ProjectFile.Resolution.Width, Is.EqualTo(320));
        Assert.That(loaded.ProjectFile.Resolution.Height, Is.EqualTo(240));
        Assert.That(loaded.Timelines, Is.Not.Empty);
    }

    [Test]
    public async Task CreateNewProjectAsync_WithExistingFile_ThrowsWithoutChangingState()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "existing.mtpj");
        File.WriteAllText(filePath, "existing");

        await Assert.ThrowsAsync<IOException>(() =>
            harness.Service.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath }));

        Assert.That(harness.State.CurrentProject, Is.Null);
        Assert.That(File.ReadAllText(filePath), Is.EqualTo("existing"));
    }

    [Test]
    public async Task CreateNewProjectAsync_WithMissingDirectory_ThrowsDirectoryNotFound()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "missing", "new.mtpj");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            harness.Service.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath }));

        Assert.That(harness.State.CurrentProject, Is.Null);
    }

    [Test]
    public async Task CreateNewProjectAsync_WithInvalidOptions_ThrowsArgumentException()
    {
        var harness = CreateHarness();
        NewProjectOptions[] invalidOptions =
        [
            new NewProjectOptions { Width = 0 },
            new NewProjectOptions { Height = 16385 },
            new NewProjectOptions { Framerate = 0 },
            new NewProjectOptions { AudioSamplingRate = 7999 },
            new NewProjectOptions { AudioChannelLayout = (AudioChannelLayout)3 },
            new NewProjectOptions { FilePath = " " }
        ];

        foreach (NewProjectOptions options in invalidOptions)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => harness.Service.CreateNewProjectAsync(options));
        }
        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Service.CreateNewProjectAsync(null!));
        Assert.That(harness.State.CurrentProject, Is.Null);
    }

    [Test]
    public async Task OpenProjectAsync_LoadsProjectAndReturnsTimelineWarnings()
    {
        string filePath = SaveBasicProjectToFile("open-warning.mtpj", "RootTimeline");
        using (ZipArchive archive = ZipFile.Open(filePath, ZipArchiveMode.Update))
        {
            ZipArchiveEntry entry = archive.CreateEntry("timelines/broken.xml");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("<not-valid-xml");
        }
        var harness = CreateHarness();
        int loadedCount = 0;
        harness.State.ProjectLoaded += () => loadedCount++;

        IReadOnlyList<string> warnings = await harness.Service.OpenProjectAsync(filePath);

        Assert.That(warnings, Has.Count.EqualTo(1));
        Assert.That(warnings[0], Does.Contain("broken.xml"));
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(Path.GetFullPath(filePath)));
        Assert.That(harness.Service.IsDirty, Is.False);
        Assert.That(harness.State.CurrentProject, Is.Not.Null);
        Assert.That(harness.State.CurrentProject!.ProjectPath.Path, Is.EqualTo(_tempDirectory));
        Assert.That(harness.State.CurrentTimeline, Is.Not.Null);
        Assert.That(harness.State.CurrentTimeline!.Id, Is.EqualTo("RootTimeline"));
        Assert.That(harness.State.CurrentProject.Timelines, Has.Count.EqualTo(1));
        Assert.That(loadedCount, Is.EqualTo(1));
    }

    [Test]
    public async Task OpenProjectAsync_FailuresKeepCurrentProject()
    {
        var harness = CreateHarness();
        MetasiaEditorProject original = CreateBasicProject("RootTimeline");
        harness.State.LoadProjectAsync(original).GetAwaiter().GetResult();

        string missingPath = Path.Combine(_tempDirectory, "missing.mtpj");
        await Assert.ThrowsAsync<FileNotFoundException>(() => harness.Service.OpenProjectAsync(missingPath));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));

        string invalidPath = Path.Combine(_tempDirectory, "invalid.mtpj");
        File.WriteAllText(invalidPath, "not a zip");
        await Assert.ThrowsAsync<InvalidDataException>(() => harness.Service.OpenProjectAsync(invalidPath));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));

        string missingProjectJsonPath = Path.Combine(_tempDirectory, "no-project-json.mtpj");
        using (ZipArchive archive = ZipFile.Open(missingProjectJsonPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("timelines/empty.xml");
        }
        await Assert.ThrowsAsync<InvalidDataException>(() => harness.Service.OpenProjectAsync(missingProjectJsonPath));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Service.OpenProjectAsync(" "));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));
    }

    [Test]
    public async Task CreateNewAndOpen_WhenDirty_RequireDiscardFlag()
    {
        var harness = CreateHarness();
        await harness.Service.CreateNewProjectAsync(new NewProjectOptions());
        MetasiaEditorProject original = harness.State.CurrentProject!;
        harness.State.IsDirty = true;
        string otherPath = SaveBasicProjectToFile("other.mtpj", "OtherRoot");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.CreateNewProjectAsync(new NewProjectOptions()));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.OpenProjectAsync(otherPath));
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));

        await harness.Service.OpenProjectAsync(otherPath, discardUnsavedChanges: true);
        Assert.That(harness.State.CurrentProject, Is.Not.SameAs(original));
        Assert.That(harness.State.CurrentProject!.ProjectFile.RootTimelineId, Is.EqualTo("OtherRoot"));
        Assert.That(harness.Service.IsDirty, Is.False);
    }

    [Test]
    public async Task SaveProjectAsync_WritesCurrentPathAndClearsDirty()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "save.mtpj");
        await harness.Service.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("ExtraLayer", "Extra Layer"));
        harness.State.IsDirty = true;

        await harness.Service.SaveProjectAsync();

        Assert.That(harness.Service.IsDirty, Is.False);
        MetasiaEditorProject loaded = ProjectSaveLoadManager.Load(Path.GetFullPath(filePath));
        Assert.That(loaded.Timelines[0].Layers.Any(layer => layer.Id == "ExtraLayer"), Is.True);
    }

    [Test]
    public async Task SaveProjectAsync_WithoutProjectOrPath_ThrowsInvalidOperationException()
    {
        var emptyHarness = CreateHarness();
        await Assert.ThrowsAsync<InvalidOperationException>(() => emptyHarness.Service.SaveProjectAsync());

        var unsavedHarness = CreateHarness();
        await unsavedHarness.Service.CreateNewProjectAsync(new NewProjectOptions());
        await Assert.ThrowsAsync<InvalidOperationException>(() => unsavedHarness.Service.SaveProjectAsync());
    }

    [Test]
    public async Task SaveProjectAsAsync_UpdatesPathAndChecksOverwrite()
    {
        var harness = CreateHarness();
        await harness.Service.CreateNewProjectAsync(new NewProjectOptions());
        string firstPath = Path.Combine(_tempDirectory, "first.mtpj");

        await harness.Service.SaveProjectAsAsync(firstPath);

        string firstFullPath = Path.GetFullPath(firstPath);
        Assert.That(File.Exists(firstFullPath), Is.True);
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(firstFullPath));
        Assert.That(harness.State.CurrentProject!.ProjectPath.Path, Is.EqualTo(_tempDirectory));
        Assert.That(harness.Service.IsDirty, Is.False);

        string secondPath = Path.Combine(_tempDirectory, "second.mtpj");
        File.WriteAllText(secondPath, "existing");
        harness.State.IsDirty = true;

        await Assert.ThrowsAsync<IOException>(() => harness.Service.SaveProjectAsAsync(secondPath));
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(firstFullPath));
        Assert.That(harness.Service.IsDirty, Is.True);
        Assert.That(File.ReadAllText(secondPath), Is.EqualTo("existing"));

        string missingDirectoryPath = Path.Combine(_tempDirectory, "missing", "third.mtpj");
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => harness.Service.SaveProjectAsAsync(missingDirectoryPath));
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(firstFullPath));
        Assert.That(harness.Service.IsDirty, Is.True);

        await harness.Service.SaveProjectAsAsync(secondPath, overwrite: true);
        Assert.That(harness.Service.CurrentProjectFilePath, Is.EqualTo(Path.GetFullPath(secondPath)));
        Assert.That(harness.Service.IsDirty, Is.False);
        Assert.That(ProjectSaveLoadManager.Load(secondPath).Timelines, Is.Not.Empty);
    }

    [Test]
    public async Task SaveProjectAsAsync_WithoutProject_ThrowsInvalidOperationException()
    {
        var harness = CreateHarness();
        string path = Path.Combine(_tempDirectory, "none.mtpj");

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Service.SaveProjectAsAsync(path));
        Assert.That(File.Exists(path), Is.False);
    }

    [Test]
    public async Task LifecycleOperations_OutsideUiThread_ThrowInvalidOperationException()
    {
        var harness = CreateHarness(isOnUiThread: () => false);
        string path = Path.Combine(_tempDirectory, "outside.mtpj");

        Assert.Throws<InvalidOperationException>(() => { _ = harness.Service.CurrentProjectFilePath; });
        Assert.Throws<InvalidOperationException>(() => { _ = harness.Service.IsDirty; });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.CreateNewProjectAsync(new NewProjectOptions()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Service.OpenProjectAsync(path));
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Service.SaveProjectAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Service.SaveProjectAsAsync(path));
    }

    [Test]
    public async Task CreateNewProjectAsync_ClearsHistoryPlaybackAndSelection()
    {
        var harness = CreateHarness();
        MetasiaEditorProject project = CreateBasicProject("RootTimeline");
        harness.State.LoadProjectAsync(project).GetAwaiter().GetResult();
        TimelineObject timeline = harness.State.CurrentTimeline!;
        LayerObject layer = timeline.Layers[0];
        ClipObject existingClip = (ClipObject)layer.Objects[0];
        harness.Editing.Edit("クリップ追加", session =>
            session.AddClip(layer, new ClipObject("newClip") { StartFrame = 10, EndFrame = 20 }));
        harness.Selection.SelectLayer(layer);
        harness.Selection.SelectClip(existingClip);
        harness.Playback.Play();
        Assert.That(harness.Editing.CanUndo, Is.True);
        Assert.That(harness.Playback.IsPlaying, Is.True);

        await harness.Service.CreateNewProjectAsync(new NewProjectOptions(), discardUnsavedChanges: true);

        Assert.That(harness.Editing.CanUndo, Is.False);
        Assert.That(harness.Editing.CanRedo, Is.False);
        Assert.That(harness.Playback.IsPlaying, Is.False);
        Assert.That(harness.Playback.PauseCallCount, Is.GreaterThan(0));
        Assert.That(harness.Selection.SelectedLayer, Is.Null);
        Assert.That(harness.Selection.SelectedClips, Is.Empty);
    }

    [Test]
    public async Task CreateNewProjectAsync_DuringEditCallback_FailsWithoutChangingProject()
    {
        var harness = CreateHarness();
        MetasiaEditorProject original = CreateBasicProject("RootTimeline");
        harness.State.LoadProjectAsync(original).GetAwaiter().GetResult();
        Task? operation = null;

        harness.Editing.Edit("編集", _ =>
        {
            operation = harness.Service.CreateNewProjectAsync(new NewProjectOptions(), discardUnsavedChanges: true);
        });

        Assert.That(operation, Is.Not.Null);
        Assert.That(operation!.IsFaulted, Is.True);
        Assert.That(operation.Exception!.InnerException, Is.InstanceOf<InvalidOperationException>());
        Assert.That(harness.State.CurrentProject, Is.SameAs(original));
    }

    [Test]
    public async Task LifecycleOperations_WithCanceledToken_ThrowOperationCanceledException()
    {
        var harness = CreateHarness();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        string path = Path.Combine(_tempDirectory, "canceled.mtpj");

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            harness.Service.CreateNewProjectAsync(new NewProjectOptions { FilePath = path }, cancellationToken: cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            harness.Service.OpenProjectAsync(path, cancellationToken: cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            harness.Service.SaveProjectAsync(cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            harness.Service.SaveProjectAsAsync(path, cancellationToken: cts.Token));
        Assert.That(File.Exists(path), Is.False);
    }

    private (ProjectState State, EditingService Editing, SelectionState Selection, FakePlaybackState Playback, ProjectLifecycleService Service) CreateHarness(
        Func<bool>? isOnUiThread = null)
    {
        var state = new ProjectState();
        _states.Add(state);
        var registry = new TypeRegistry();
        var commandManager = new EditCommandManager(state);
        var editing = new EditingService(commandManager, state, registry, () => true);
        var selection = new SelectionState();
        var playback = new FakePlaybackState();
        var service = new ProjectLifecycleService(state, editing, playback, selection, isOnUiThread);
        return (state, editing, selection, playback, service);
    }

    private MetasiaEditorProject CreateBasicProject(string rootTimelineId)
    {
        var timeline = new TimelineObject(rootTimelineId);
        var layer = new LayerObject("Layer1", "Layer 1");
        layer.Objects.Add(new ClipObject("Clip1") { StartFrame = 0, EndFrame = 30 });
        timeline.Layers.Add(layer);
        var project = new MetasiaEditorProject(
            new DirectoryEntity(_tempDirectory),
            new MetasiaProjectFile
            {
                RootTimelineId = rootTimelineId,
                Framerate = 30,
                Resolution = new VideoResolution { Width = 640, Height = 360 },
                AudioSamplingRate = 44100,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
        project.Timelines.Add(timeline);
        return project;
    }

    private string SaveBasicProjectToFile(string fileName, string rootTimelineId)
    {
        string path = Path.Combine(_tempDirectory, fileName);
        ProjectSaveLoadManager.Save(CreateBasicProject(rootTimelineId), path);
        return path;
    }

    private sealed class FakePlaybackState : IPlaybackState
    {
        public int CurrentFrame { get; private set; }
        public bool IsPlaying { get; private set; }
        public int SamplingRate => 44100;
        public int AudioChannels => 2;
        public IRenderImageCache? ImageCache => null;
        public int PauseCallCount { get; private set; }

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
            PauseCallCount++;
            IsPlaying = false;
            PlaybackPaused?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Seek(int frame)
        {
            CurrentFrame = frame;
            PlaybackSeeked?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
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

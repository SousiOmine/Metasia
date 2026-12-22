using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Metasia.Core.Objects;
using Metasia.Core.Render.Cache;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.ViewModels.Dialogs;
using Moq;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class ProjectUiWorkflowTests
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
    public async Task ConfirmReplaceCurrentProjectAsync_WhenNotDirty_ProceedsWithoutConfirm()
    {
        var harness = CreateHarness();

        var (proceed, discard) = await harness.Workflow.ConfirmReplaceCurrentProjectAsync(
            _ => throw new InvalidOperationException("確認ダイアログは呼ばれない"));

        Assert.That(proceed, Is.True);
        Assert.That(discard, Is.False);
    }

    [Test]
    public async Task ConfirmReplaceCurrentProjectAsync_WhenDirty_PrimarySavesAndProceeds()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "dirty-save.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("UnsavedLayer", "Unsaved Layer"));
        harness.State.IsDirty = true;
        int confirmCount = 0;

        var (proceed, discard) = await harness.Workflow.ConfirmReplaceCurrentProjectAsync(request =>
        {
            confirmCount++;
            Assert.That(request.PrimaryButtonText, Is.EqualTo("保存"));
            Assert.That(request.SecondaryButtonText, Is.EqualTo("保存しない"));
            return Task.FromResult(ConfirmDialogResult.Primary);
        });

        Assert.That(proceed, Is.True);
        Assert.That(discard, Is.False);
        Assert.That(confirmCount, Is.EqualTo(1));
        Assert.That(harness.State.IsDirty, Is.False);
        Assert.That(ProjectSaveLoadManager.Load(filePath).Timelines[0].Layers.Any(layer => layer.Id == "UnsavedLayer"), Is.True);
    }

    [Test]
    public async Task ConfirmReplaceCurrentProjectAsync_WhenDirty_SecondaryAllowsDiscard()
    {
        var harness = CreateHarness();
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions());
        harness.State.IsDirty = true;

        var (proceed, discard) = await harness.Workflow.ConfirmReplaceCurrentProjectAsync(
            _ => Task.FromResult(ConfirmDialogResult.Secondary));

        Assert.That(proceed, Is.True);
        Assert.That(discard, Is.True);
        Assert.That(harness.State.IsDirty, Is.True);
    }

    [Test]
    public async Task ConfirmReplaceCurrentProjectAsync_WhenDirty_CancelStops()
    {
        var harness = CreateHarness();
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions());
        harness.State.IsDirty = true;

        var (proceed, discard) = await harness.Workflow.ConfirmReplaceCurrentProjectAsync(
            _ => Task.FromResult(ConfirmDialogResult.Cancel));

        Assert.That(proceed, Is.False);
        Assert.That(discard, Is.False);
        Assert.That(harness.State.IsDirty, Is.True);
    }

    [Test]
    public async Task SaveCurrentProjectAsync_WithoutPath_AsksPathAndSavesAs()
    {
        var harness = CreateHarness();
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions());
        harness.State.IsDirty = true;
        string targetPath = Path.Combine(_tempDirectory, "chosen.mtpj");
        harness.FileDialogService.SaveFilePath = targetPath;

        bool saved = await harness.Workflow.SaveCurrentProjectAsync();

        Assert.That(saved, Is.True);
        Assert.That(harness.LifecycleService.CurrentProjectFilePath, Is.EqualTo(Path.GetFullPath(targetPath)));
        Assert.That(harness.State.IsDirty, Is.False);
        Assert.That(File.Exists(targetPath), Is.True);
    }

    [Test]
    public async Task SaveCurrentProjectAsync_WhenSaveDialogCanceled_ReturnsFalse()
    {
        var harness = CreateHarness();
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions());
        harness.State.IsDirty = true;
        harness.FileDialogService.SaveFilePath = null;

        bool saved = await harness.Workflow.SaveCurrentProjectAsync();

        Assert.That(saved, Is.False);
        Assert.That(harness.LifecycleService.CurrentProjectFilePath, Is.Null);
        Assert.That(harness.State.IsDirty, Is.True);
    }

    [Test]
    public async Task OpenProjectAsync_WithAutoSaveData_PrimaryRestoresAsUnsaved()
    {
        var harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "recover-open.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("RecoveredLayer", "Recovered Layer"));
        harness.State.IsDirty = true;
        string autoSavePath = harness.LifecycleService.GetAutoSaveFilePath(filePath);
        Assert.That(await harness.LifecycleService.SaveSnapshotAsync(autoSavePath), Is.True);
        harness.State.CloseProject();

        var requests = new List<ConfirmRequest>();
        IReadOnlyList<string>? warnings = await harness.Workflow.OpenProjectAsync(filePath, request =>
        {
            requests.Add(request);
            return Task.FromResult(ConfirmDialogResult.Primary);
        });

        Assert.That(warnings, Is.Not.Null);
        Assert.That(warnings, Is.Empty);
        Assert.That(requests, Has.Count.EqualTo(1));
        Assert.That(requests[0].PrimaryButtonText, Is.EqualTo("復元"));
        Assert.That(harness.LifecycleService.CurrentProjectFilePath, Is.EqualTo(Path.GetFullPath(filePath)));
        Assert.That(harness.State.IsDirty, Is.True);
        Assert.That(harness.State.CurrentTimeline!.Layers.Any(layer => layer.Id == "RecoveredLayer"), Is.True);
    }

    [Test]
    public async Task OpenProjectAsync_WithAutoSaveData_SecondaryDiscardsAutoSaveAndOpensFile()
    {
        string filePath = SaveProjectWithRecovery(out var harness);
        harness.State.CloseProject();

        IReadOnlyList<string>? warnings = await harness.Workflow.OpenProjectAsync(
            filePath, _ => Task.FromResult(ConfirmDialogResult.Secondary));

        Assert.That(warnings, Is.Not.Null);
        Assert.That(File.Exists(harness.LifecycleService.GetAutoSaveFilePath(filePath)), Is.False);
        Assert.That(harness.State.IsDirty, Is.False);
        Assert.That(harness.State.CurrentTimeline!.Layers.Any(layer => layer.Id == "RecoveredLayer"), Is.False);
    }

    [Test]
    public async Task OpenProjectAsync_WithAutoSaveData_CancelKeepsCurrentProject()
    {
        string filePath = SaveProjectWithRecovery(out var harness);
        MetasiaEditorProject currentBefore = harness.State.CurrentProject!;

        IReadOnlyList<string>? warnings = await harness.Workflow.OpenProjectAsync(
            filePath, _ => Task.FromResult(ConfirmDialogResult.Cancel));

        Assert.That(warnings, Is.Null);
        Assert.That(harness.State.CurrentProject, Is.SameAs(currentBefore));
        Assert.That(File.Exists(harness.LifecycleService.GetAutoSaveFilePath(filePath)), Is.True);
    }

    [Test]
    public async Task DiscardUnsavedChanges_DeletesAutoSaveData()
    {
        string filePath = SaveProjectWithRecovery(out var harness);
        string autoSavePath = harness.LifecycleService.GetAutoSaveFilePath(filePath);

        harness.Workflow.DiscardUnsavedChanges();

        Assert.That(File.Exists(autoSavePath), Is.False);
    }

    /// <summary>
    /// 本体には保存済みの内容を置き、自動保存ファイルだけ別の内容を持つ状態を作る。
    /// </summary>
    private string SaveProjectWithRecovery(out Harness harness)
    {
        harness = CreateHarness();
        string filePath = Path.Combine(_tempDirectory, "has-recovery.mtpj");
        harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = filePath }).GetAwaiter().GetResult();
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("RecoveredLayer", "Recovered Layer"));
        harness.State.IsDirty = true;
        string autoSavePath = harness.LifecycleService.GetAutoSaveFilePath(filePath);
        Assert.That(harness.LifecycleService.SaveSnapshotAsync(autoSavePath).GetAwaiter().GetResult(), Is.True);

        // 本体のファイルとメモリ上のプロジェクトを、自動保存より前の保存済みの状態に戻す
        harness.State.CurrentTimeline.Layers.RemoveAll(layer => layer.Id == "RecoveredLayer");
        harness.State.MarkProjectSaved();
        Assert.That(harness.State.IsDirty, Is.False);
        Assert.That(File.Exists(autoSavePath), Is.True);
        return filePath;
    }

    private Harness CreateHarness()
    {
        var state = new ProjectState();
        _states.Add(state);
        var editing = new EditingService(new EditCommandManager(state), state, new TypeRegistry(), () => true);
        var playback = new FakePlaybackState();
        var selection = new SelectionState();
        var lifecycle = new ProjectLifecycleService(state, editing, playback, selection, () => true);
        var fileDialogService = new FakeFileDialogService();
        var workflow = new ProjectUiWorkflow(lifecycle, lifecycle, fileDialogService);
        return new Harness(state, lifecycle, workflow, fileDialogService);
    }

    private sealed record Harness(
        ProjectState State,
        ProjectLifecycleService LifecycleService,
        ProjectUiWorkflow Workflow,
        FakeFileDialogService FileDialogService);

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? SaveFilePath { get; set; }

        public Task<IStorageFile?> OpenFileDialogAsync() => Task.FromResult<IStorageFile?>(null);

        public Task<IStorageFile?> OpenFileDialogAsync(string title, string[] patterns) => Task.FromResult<IStorageFile?>(null);

        public Task<IStorageFile?> SaveFileDialogAsync(string title, string[] extensions, string defaultExtension = "")
            => Task.FromResult(CreateStorageFile(SaveFilePath));

        public Task<IStorageFolder?> OpenFolderDialogAsync() => Task.FromResult<IStorageFolder?>(null);

        private static IStorageFile? CreateStorageFile(string? path)
        {
            if (path is null)
            {
                return null;
            }

            var file = new Mock<IStorageFile>();
            file.SetupGet(f => f.Path).Returns(new Uri(Path.GetFullPath(path)));
            return file.Object;
        }
    }

    private sealed class FakePlaybackState : IPlaybackState
    {
        public int CurrentFrame => 0;
        public bool IsPlaying => false;
        public int SamplingRate => 44100;
        public int AudioChannels => 2;
        public IRenderImageCache? ImageCache => null;

        public event EventHandler<PlaybackEventArgs>? PlaybackStarted;
        public event EventHandler<PlaybackEventArgs>? PlaybackPaused;
        public event EventHandler<PlaybackEventArgs>? PlaybackSeeked;
        public event EventHandler<PlaybackEventArgs>? PlaybackFrameChanged;
        public event EventHandler<PlaybackEventArgs>? ReRenderingRequested;

        public void Play() { }
        public void Pause() { }
        public void Seek(int frame) { }
        public void RequestReRendering() { }
        public void Dispose() { }
    }
}

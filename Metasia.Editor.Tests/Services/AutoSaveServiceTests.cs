using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Render.Cache;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Services.Projects;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class AutoSaveServiceTests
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
    public async Task AutoSaveNowAsync_WritesRecoveryFileInsteadOfMainProjectFile()
    {
        var harness = CreateHarness();
        string projectPath = Path.Combine(_tempDirectory, "main.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("UnsavedLayer", "Unsaved Layer"));
        harness.State.IsDirty = true;

        await harness.AutoSaveService.AutoSaveNowAsync();

        string autoSavePath = harness.LifecycleService.GetAutoSaveFilePath(projectPath);
        Assert.That(File.Exists(autoSavePath), Is.True);
        Assert.That(harness.State.IsDirty, Is.True);
        Assert.That(harness.LifecycleService.CurrentProjectFilePath, Is.EqualTo(Path.GetFullPath(projectPath)));
        Assert.That(ProjectSaveLoadManager.Load(autoSavePath).Timelines[0].Layers.Any(layer => layer.Id == "UnsavedLayer"), Is.True);
        Assert.That(ProjectSaveLoadManager.Load(projectPath).Timelines[0].Layers.Any(layer => layer.Id == "UnsavedLayer"), Is.False);
        Assert.That(harness.Notifications.Notifications, Is.Empty);
    }

    [Test]
    public async Task AutoSaveNowAsync_SkipsWhenCleanOrWithoutProject()
    {
        var harness = CreateHarness();
        await harness.AutoSaveService.AutoSaveNowAsync();
        Assert.That(harness.State.CurrentProject, Is.Null);

        string projectPath = Path.Combine(_tempDirectory, "clean.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        Assert.That(harness.State.IsDirty, Is.False);

        await harness.AutoSaveService.AutoSaveNowAsync();

        Assert.That(File.Exists(harness.LifecycleService.GetAutoSaveFilePath(projectPath)), Is.False);
    }

    [Test]
    public async Task AutoSaveNowAsync_SkipsWhilePreviewActive()
    {
        var harness = CreateHarness();
        string projectPath = Path.Combine(_tempDirectory, "preview.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        var text = new Metasia.Core.Objects.Clips.Text { Contents = "before" };
        harness.State.CurrentTimeline!.Layers[0].Objects.Add(text);
        harness.EditingService.PreviewEdit("プレビュー", session => session.SetString(text, "TextContents", "preview"));
        harness.State.IsDirty = true;

        await harness.AutoSaveService.AutoSaveNowAsync();

        Assert.That(File.Exists(harness.LifecycleService.GetAutoSaveFilePath(projectPath)), Is.False);
    }

    [Test]
    public async Task AutoSaveNowAsync_WhenWriteFails_ShowsErrorNotification()
    {
        var harness = CreateHarness();
        string projectPath = Path.Combine(_tempDirectory, "fail.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        harness.State.IsDirty = true;
        Directory.Delete(_tempDirectory, true);

        await harness.AutoSaveService.AutoSaveNowAsync();

        Assert.That(harness.Notifications.Notifications, Has.Count.EqualTo(1));
        Assert.That(harness.Notifications.Notifications[0].Title, Is.EqualTo("自動保存失敗"));
    }

    [Test]
    public async Task BackupNowAsync_WritesBackupAndRemovesOldOnesBeyondLimit()
    {
        var harness = CreateHarness();
        harness.Settings.CurrentSettings.General.AutoBackupPath = Path.Combine(_tempDirectory, "backup");
        harness.Settings.CurrentSettings.General.AutoBackupMaxCount = 2;
        string projectPath = Path.Combine(_tempDirectory, "backup-target.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("BackupLayer", "Backup Layer"));
        harness.State.IsDirty = true;

        string backupDirectory = harness.Settings.CurrentSettings.General.AutoBackupPath;
        Directory.CreateDirectory(backupDirectory);
        string oldest = Path.Combine(backupDirectory, "backup-target_2000-01-01_000000.mtpj");
        string older = Path.Combine(backupDirectory, "backup-target_2001-01-01_000000.mtpj");
        File.WriteAllText(oldest, "oldest");
        File.WriteAllText(older, "older");

        await harness.AutoSaveService.BackupNowAsync();

        string[] backups = Directory.GetFiles(backupDirectory, "backup-target_*.mtpj").OrderBy(path => path).ToArray();
        Assert.That(backups, Has.Length.EqualTo(2));
        Assert.That(File.Exists(oldest), Is.False);
        Assert.That(backups[0], Is.EqualTo(older));
        Assert.That(ProjectSaveLoadManager.Load(backups[1]).Timelines[0].Layers.Any(layer => layer.Id == "BackupLayer"), Is.True);
        Assert.That(harness.State.IsDirty, Is.True);
    }

    [Test]
    public async Task AutoSaveNowAsync_WhenProjectIsSavedWhileWaiting_DoesNotWriteAutoSaveFile()
    {
        var writerStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var harness = CreateHarness(async (snapshot, path) =>
        {
            writerStarted.TrySetResult();
            await allowWrite.Task;
            ProjectSaveLoadManager.WriteSnapshot(snapshot, path);
        });
        string projectPath = Path.Combine(_tempDirectory, "race.mtpj");
        await harness.LifecycleService.CreateNewProjectAsync(new NewProjectOptions { FilePath = projectPath });
        harness.State.CurrentTimeline!.Layers.Add(new LayerObject("UnsavedLayer", "Unsaved Layer"));
        harness.State.IsDirty = true;

        Task saveTask = harness.LifecycleService.SaveProjectAsync();
        await writerStarted.Task;

        // 保存が排他を握っている間に自動保存の処理が始まる
        Task autoSaveTask = harness.AutoSaveService.AutoSaveNowAsync();
        allowWrite.SetResult();
        await saveTask;
        await autoSaveTask;

        Assert.That(harness.State.IsDirty, Is.False);
        Assert.That(File.Exists(harness.LifecycleService.GetAutoSaveFilePath(projectPath)), Is.False);
        Assert.That(ProjectSaveLoadManager.Load(projectPath).Timelines[0].Layers.Any(layer => layer.Id == "UnsavedLayer"), Is.True);
    }

    private Harness CreateHarness(Func<ProjectSaveSnapshot, string, Task>? writeSnapshotAsync = null)
    {
        var state = new ProjectState();
        _states.Add(state);
        var editing = new EditingService(new EditCommandManager(state), state, new TypeRegistry(), () => true);
        var playback = new FakePlaybackState();
        var selection = new SelectionState();
        var lifecycle = new ProjectLifecycleService(state, editing, playback, selection, () => true, writeSnapshotAsync: writeSnapshotAsync);
        var settings = new FakeSettingsService();
        var notifications = new FakeNotificationService();
        var autoSave = new AutoSaveService(settings, state, notifications, lifecycle);
        return new Harness(state, editing, lifecycle, settings, notifications, autoSave);
    }

    private sealed record Harness(
        ProjectState State,
        EditingService EditingService,
        ProjectLifecycleService LifecycleService,
        FakeSettingsService Settings,
        FakeNotificationService Notifications,
        AutoSaveService AutoSaveService);

    private sealed class FakeSettingsService : ISettingsService
    {
        public EditorSettings CurrentSettings { get; private set; } = new();
        public event Action? SettingsChanged;

        public Task LoadAsync() => Task.CompletedTask;
        public Task SaveAsync() => Task.CompletedTask;

        public void UpdateSettings(EditorSettings settings)
        {
            CurrentSettings = settings;
            SettingsChanged?.Invoke();
        }

        public Task UpdateSettingsAsync(EditorSettings settings)
        {
            UpdateSettings(settings);
            return Task.CompletedTask;
        }

        public void UpdateSettingsSilent(EditorSettings settings)
        {
            CurrentSettings = settings;
        }

        public void NotifySettingsChanged()
        {
            SettingsChanged?.Invoke();
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<NotificationItem> Notifications { get; } = [];
        IReadOnlyList<NotificationItem> INotificationService.Notifications => Notifications;

        public event EventHandler<NotificationItem>? NewNotification;
        public event EventHandler<NotificationItem>? NotificationRemoved;

        public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, Action? onClick = null)
        {
            var item = new NotificationItem(title, message, severity, onClick);
            Notifications.Add(item);
            NewNotification?.Invoke(this, item);
        }

        public void ShowInfo(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Info, onClick);
        public void ShowSuccess(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Success, onClick);
        public void ShowWarning(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Warning, onClick);
        public void ShowError(string title, string message, Action? onClick = null) => Show(title, message, NotificationSeverity.Error, onClick);

        public void Remove(NotificationItem notification)
        {
            if (Notifications.Remove(notification))
            {
                NotificationRemoved?.Invoke(this, notification);
            }
        }

        public void Clear()
        {
            foreach (var item in Notifications.ToArray())
            {
                NotificationRemoved?.Invoke(this, item);
            }

            Notifications.Clear();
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

        public void Play()
        {
        }

        public void Pause()
        {
        }

        public void Seek(int frame)
        {
        }

        public void RequestReRendering()
        {
        }

        public void Dispose()
        {
        }
    }
}

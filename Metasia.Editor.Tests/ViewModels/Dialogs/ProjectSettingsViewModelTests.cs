using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Metasia.Core.Objects;
using Metasia.Core.Render.Cache;
using Metasia.Core.Sounds;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.ViewModels.Dialogs;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Dialogs;

[TestFixture]
public class ProjectSettingsViewModelTests
{
    [Test]
    public void Constructor_LoadsCurrentProjectSettings()
    {
        var context = CreateContext();
        try
        {
            using var viewModel = context.CreateViewModel();

            Assert.That(viewModel.Width, Is.EqualTo(1920));
            Assert.That(viewModel.Height, Is.EqualTo(1080));
            Assert.That(viewModel.FrameRate, Is.EqualTo(30));
            Assert.That(viewModel.SelectedAudioSamplingRate?.Rate, Is.EqualTo(44100));
            Assert.That(viewModel.SelectedAudioChannelOption?.Layout, Is.EqualTo(AudioChannelLayout.Stereo));
            Assert.That(viewModel.HasChanges, Is.False);
            Assert.That(viewModel.CanApply, Is.False);
            Assert.That(viewModel.HasFrameRateChange, Is.False);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Test]
    public void ChangingFrameRate_ShowsWarningAndEnablesApply()
    {
        var context = CreateContext();
        try
        {
            using var viewModel = context.CreateViewModel();

            viewModel.FrameRate = 24;

            Assert.That(viewModel.HasFrameRateChange, Is.True);
            Assert.That(viewModel.HasChanges, Is.True);
            Assert.That(viewModel.CanApply, Is.True);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Test]
    public void SelectingPreset_UpdatesResolutionAndFrameRate()
    {
        var context = CreateContext();
        try
        {
            using var viewModel = context.CreateViewModel();

            viewModel.SelectedPreset = viewModel.Presets[0];

            Assert.That(viewModel.Width, Is.EqualTo(1280));
            Assert.That(viewModel.Height, Is.EqualTo(720));
            Assert.That(viewModel.FrameRate, Is.EqualTo(24));
            Assert.That(viewModel.CanApply, Is.True);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Test]
    public void OkCommand_AppliesSettingsToProject()
    {
        var context = CreateContext();
        try
        {
            using var viewModel = context.CreateViewModel();
            viewModel.Width = 1280;
            viewModel.Height = 720;
            viewModel.FrameRate = 24;
            viewModel.SelectedAudioSamplingRate =
                viewModel.AudioSamplingRateOptions.First(option => option.Rate == 48000);
            viewModel.SelectedAudioChannelOption =
                viewModel.AudioChannelOptions.First(option => option.Layout == AudioChannelLayout.Surround5_1);

            ((ICommand)viewModel.OkCommand).Execute(null);

            Assert.That(context.ProjectState.CurrentProjectInfo!.Framerate, Is.EqualTo(24));
            Assert.That(context.ProjectState.CurrentProjectInfo.Size.Width, Is.EqualTo(1280));
            Assert.That(context.ProjectState.CurrentProjectInfo.AudioSamplingRate, Is.EqualTo(48000));
            Assert.That(context.ProjectState.CurrentProjectInfo.AudioChannels, Is.EqualTo(6));
            Assert.That(context.Project.ProjectFile.Framerate, Is.EqualTo(24));
            Assert.That(context.Project.ProjectFile.AudioChannelLayout, Is.EqualTo("Surround5_1"));
            Assert.That(context.ProjectState.IsDirty, Is.True);
            Assert.That(context.PlaybackState.PauseCallCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(context.NotificationService.Notifications, Has.Count.EqualTo(1));
            Assert.That(context.NotificationService.Notifications[0].Severity, Is.EqualTo(NotificationSeverity.Success));
        }
        finally
        {
            context.Dispose();
        }
    }

    private static TestContext CreateContext()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDirectory);

        var projectState = new ProjectState();
        var project = new MetasiaEditorProject(
            new DirectoryEntity(tempDirectory),
            new MetasiaProjectFile
            {
                Framerate = 30,
                Resolution = new VideoResolution { Width = 1920, Height = 1080 },
                AudioSamplingRate = 44100,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
        project.Timelines.Add(new TimelineObject("RootTimeline"));
        projectState.LoadProjectAsync(project).GetAwaiter().GetResult();

        return new TestContext(tempDirectory, projectState, project);
    }

    private sealed class TestContext : IDisposable
    {
        private readonly string _tempDirectory;

        public ProjectState ProjectState { get; }
        public MetasiaEditorProject Project { get; }
        public FakePlaybackState PlaybackState { get; } = new();
        public FakeNotificationService NotificationService { get; } = new();

        public TestContext(string tempDirectory, ProjectState projectState, MetasiaEditorProject project)
        {
            _tempDirectory = tempDirectory;
            ProjectState = projectState;
            Project = project;
        }

        public ProjectSettingsViewModel CreateViewModel()
        {
            return new ProjectSettingsViewModel(ProjectState, PlaybackState, NotificationService);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }
    }

    private sealed class FakePlaybackState : IPlaybackState
    {
        public int CurrentFrame => 0;
        public bool IsPlaying => false;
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
            PlaybackStarted?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Pause()
        {
            PauseCallCount++;
            PlaybackPaused?.Invoke(this, new PlaybackEventArgs(CurrentFrame));
        }

        public void Seek(int frame)
        {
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
}

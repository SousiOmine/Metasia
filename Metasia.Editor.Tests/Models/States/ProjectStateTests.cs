using Metasia.Core.Objects;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using NUnit.Framework;
using System.IO;

namespace Metasia.Editor.Tests.Models.States;

[TestFixture]
public class ProjectStateTests
{
    [Test]
    public void LoadProjectAsync_SelectsRootTimelineWhenPresent()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            var rootTimeline = new TimelineObject("RootTimeline");
            var secondTimeline = new TimelineObject("Timeline2");
            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile
                {
                    RootTimelineId = rootTimeline.Id
                });

            project.Timelines.Add(secondTimeline);
            project.Timelines.Add(rootTimeline);

            state.LoadProjectAsync(project).GetAwaiter().GetResult();

            Assert.That(state.CurrentTimeline, Is.SameAs(rootTimeline));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    [Test]
    public void LoadProjectAsync_FallsBackToFirstTimelineWhenRootTimelineIsMissing()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            var firstTimeline = new TimelineObject("Timeline1");
            var secondTimeline = new TimelineObject("Timeline2");
            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile
                {
                    RootTimelineId = "MissingTimeline"
                });

            project.Timelines.Add(firstTimeline);
            project.Timelines.Add(secondTimeline);

            state.LoadProjectAsync(project).GetAwaiter().GetResult();

            Assert.That(state.CurrentTimeline, Is.SameAs(firstTimeline));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    [Test]
    public void ApplyProjectSettings_UpdatesCurrentProjectInfoAndProjectFile()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile
                {
                    Framerate = 30,
                    AudioSamplingRate = 44100,
                    AudioChannels = 2,
                    AudioChannelLayout = "Stereo"
                });
            project.Timelines.Add(new TimelineObject("RootTimeline"));

            state.LoadProjectAsync(project).GetAwaiter().GetResult();
            var settingsChangedCount = 0;
            state.ProjectSettingsChanged += () => settingsChangedCount++;

            state.ApplyProjectSettings(new ProjectSettings(
                1280,
                720,
                24,
                48000,
                AudioChannelLayout.Surround5_1));

            Assert.That(state.CurrentProjectInfo, Is.Not.Null);
            Assert.That(state.CurrentProjectInfo!.Framerate, Is.EqualTo(24));
            Assert.That(state.CurrentProjectInfo.Size.Width, Is.EqualTo(1280));
            Assert.That(state.CurrentProjectInfo.Size.Height, Is.EqualTo(720));
            Assert.That(state.CurrentProjectInfo.AudioSamplingRate, Is.EqualTo(48000));
            Assert.That(state.CurrentProjectInfo.AudioChannels, Is.EqualTo(6));
            Assert.That(project.ProjectFile.Framerate, Is.EqualTo(24));
            Assert.That(project.ProjectFile.Resolution.Width, Is.EqualTo(1280));
            Assert.That(project.ProjectFile.Resolution.Height, Is.EqualTo(720));
            Assert.That(project.ProjectFile.AudioSamplingRate, Is.EqualTo(48000));
            Assert.That(project.ProjectFile.AudioChannels, Is.EqualTo(6));
            Assert.That(project.ProjectFile.AudioChannelLayout, Is.EqualTo("Surround5_1"));
            Assert.That(state.IsDirty, Is.True);
            Assert.That(settingsChangedCount, Is.EqualTo(1));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    [Test]
    public void ApplyProjectSettings_WithInvalidSettings_Throws()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile());
            project.Timelines.Add(new TimelineObject("RootTimeline"));
            state.LoadProjectAsync(project).GetAwaiter().GetResult();

            Assert.Throws<ArgumentException>(() => state.ApplyProjectSettings(new ProjectSettings(
                0,
                720,
                24,
                48000,
                AudioChannelLayout.Stereo)));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    [Test]
    public void ApplyProjectSettings_WhenProjectIsNotLoaded_Throws()
    {
        var state = new ProjectState();

        Assert.Throws<InvalidOperationException>(() => state.ApplyProjectSettings(new ProjectSettings(
            1280,
            720,
            24,
            48000,
            AudioChannelLayout.Stereo)));
    }

    [Test]
    public async Task ChangeVersion_IncreasesWhenUnsavedChangeIsRecorded()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            long initial = state.ChangeVersion;

            state.IsDirty = true;
            long afterFirstChange = state.ChangeVersion;
            Assert.That(afterFirstChange, Is.GreaterThan(initial));

            // 未保存の状態のまま別の変更が記録された場合も増える
            state.IsDirty = true;
            long afterSecondChange = state.ChangeVersion;
            Assert.That(afterSecondChange, Is.GreaterThan(afterFirstChange));

            state.IsDirty = false;
            state.MarkProjectSaved();
            Assert.That(state.ChangeVersion, Is.EqualTo(afterSecondChange));

            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile());
            project.Timelines.Add(new TimelineObject("RootTimeline"));
            await state.LoadProjectAsync(project);
            Assert.That(state.ChangeVersion, Is.EqualTo(afterSecondChange));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    [Test]
    public void LoadProjectAsync_SetsTimelineBeforeRaisingProjectLoadedWithoutWaiting()
    {
        var tempDirectory = CreateTempDirectory();
        try
        {
            var state = new ProjectState();
            var timeline = new TimelineObject("RootTimeline");
            var project = new MetasiaEditorProject(
                new DirectoryEntity(tempDirectory),
                new MetasiaProjectFile
                {
                    RootTimelineId = timeline.Id
                });
            project.Timelines.Add(timeline);

            bool? hasTimelineAtEvent = null;
            bool? isDirtyAtEvent = null;
            state.ProjectLoaded += () =>
            {
                hasTimelineAtEvent = state.CurrentTimeline is not null;
                isDirtyAtEvent = state.IsDirty;
            };

            var task = state.LoadProjectAsync(project);

            Assert.That(task.IsCompleted, Is.True);
            Assert.That(state.CurrentTimeline, Is.SameAs(timeline));
            Assert.That(hasTimelineAtEvent, Is.True);
            Assert.That(isDirtyAtEvent, Is.False);
            task.GetAwaiter().GetResult();
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(path);
        return path;
    }
}

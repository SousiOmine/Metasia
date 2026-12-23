using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services;

/// <summary>
/// プラグインへプロジェクト情報とタイムラインを読み取り専用で提供する。
/// 状態は<see cref="IProjectState"/>から都度取得し、IProjectStateのイベントをイベント引数付きで中継する。
/// </summary>
public sealed class ProjectService : IProjectService
{
    private readonly IProjectState _projectState;

    public ProjectService(IProjectState projectState)
    {
        _projectState = projectState;
        _projectState.ProjectLoaded += OnProjectLoaded;
        _projectState.ProjectClosed += OnProjectClosed;
        _projectState.ProjectSettingsChanged += OnProjectSettingsChanged;
        _projectState.TimelineChanged += OnTimelineChanged;
        _projectState.CurrentTimelineChanged += OnCurrentTimelineChanged;
    }

    public ProjectInfo? ProjectInfo
    {
        get
        {
            ProjectInfo? info = _projectState.CurrentProjectInfo;
            if (info is null)
            {
                return null;
            }

            return new ProjectInfo(info.Framerate, info.Size, info.AudioSamplingRate, info.AudioChannels);
        }
    }

    public string? ProjectDirectory
    {
        get
        {
            string? projectFilePath = _projectState.CurrentProject?.ProjectFilePath;
            if (string.IsNullOrWhiteSpace(projectFilePath))
            {
                return null;
            }

            string? directory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath));
            return string.IsNullOrWhiteSpace(directory) ? null : directory;
        }
    }

    public IReadOnlyList<TimelineObject> Timelines
    {
        get
        {
            List<TimelineObject>? timelines = _projectState.CurrentProject?.Timelines;
            return timelines is null ? Array.Empty<TimelineObject>() : timelines.ToArray();
        }
    }

    public TimelineObject? CurrentTimeline => _projectState.CurrentTimeline;

    public event EventHandler<ProjectLoadedEventArgs>? ProjectLoaded;

    public event EventHandler<ProjectClosedEventArgs>? ProjectClosed;

    public event EventHandler<ProjectSettingsChangedEventArgs>? ProjectSettingsChanged;

    public event EventHandler<TimelineChangedEventArgs>? TimelineChanged;

    public event EventHandler<CurrentTimelineChangedEventArgs>? CurrentTimelineChanged;

    private void OnProjectLoaded()
    {
        ProjectLoaded?.Invoke(this, new ProjectLoadedEventArgs(ProjectInfo));
    }

    private void OnProjectClosed()
    {
        ProjectClosed?.Invoke(this, new ProjectClosedEventArgs());
    }

    private void OnProjectSettingsChanged()
    {
        ProjectSettingsChanged?.Invoke(this, new ProjectSettingsChangedEventArgs(ProjectInfo));
    }

    private void OnTimelineChanged()
    {
        TimelineChanged?.Invoke(this, new TimelineChangedEventArgs(CurrentTimeline));
    }

    private void OnCurrentTimelineChanged()
    {
        CurrentTimelineChanged?.Invoke(this, new CurrentTimelineChangedEventArgs(CurrentTimeline));
    }
}

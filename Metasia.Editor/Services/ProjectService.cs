using System;
using System.Collections.Generic;
using System.Linq;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services;

/// <summary>
/// プラグインへプロジェクト情報とタイムラインを読み取り専用で提供する。
/// 状態は<see cref="IProjectState"/>から都度取得する。
/// </summary>
public sealed class ProjectService : IProjectService
{
    private readonly IProjectState _projectState;

    public ProjectService(IProjectState projectState)
    {
        _projectState = projectState;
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

    public IReadOnlyList<TimelineObject> Timelines
    {
        get
        {
            List<TimelineObject>? timelines = _projectState.CurrentProject?.Timelines;
            return timelines is null ? Array.Empty<TimelineObject>() : timelines.ToArray();
        }
    }

    public TimelineObject? CurrentTimeline => _projectState.CurrentTimeline;

    public event Action? ProjectLoaded
    {
        add => _projectState.ProjectLoaded += value;
        remove => _projectState.ProjectLoaded -= value;
    }

    public event Action? ProjectClosed
    {
        add => _projectState.ProjectClosed += value;
        remove => _projectState.ProjectClosed -= value;
    }

    public event Action? ProjectSettingsChanged
    {
        add => _projectState.ProjectSettingsChanged += value;
        remove => _projectState.ProjectSettingsChanged -= value;
    }

    public event Action? TimelineChanged
    {
        add => _projectState.TimelineChanged += value;
        remove => _projectState.TimelineChanged -= value;
    }

    public event Action? CurrentTimelineChanged
    {
        add => _projectState.CurrentTimelineChanged += value;
        remove => _projectState.CurrentTimelineChanged -= value;
    }
}

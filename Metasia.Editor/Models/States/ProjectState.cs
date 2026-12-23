using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.Projects;
using SkiaSharp;

namespace Metasia.Editor.Models.States;

/// <summary>
/// プロジェクトの状態を管理するクラス
/// </summary>
public class ProjectState : IProjectState
{

    private TimelineObject? _currentTimeline;

    /// <summary>
    /// 現在開いているプロジェクト
    /// </summary>
    public MetasiaEditorProject? CurrentProject => _currentProject;

    /// <summary>
    /// 現在開いているプロジェクトの情報
    /// </summary>
    public ProjectInfo? CurrentProjectInfo => _currentProjectInfo;

    /// <summary>
    /// 現在選択されているタイムライン
    /// </summary>
    public TimelineObject? CurrentTimeline => _currentTimeline;

    /// <summary>
    /// プロジェクトが読み込まれたときに発生するイベント
    /// </summary>
    public event Action? ProjectLoaded;

    /// <summary>
    /// プロジェクトが閉じられたときに発生するイベント
    /// </summary>
    public event Action? ProjectClosed;

    /// <summary>
    /// プロジェクト設定が変更されたときに発生するイベント
    /// </summary>
    public event Action? ProjectSettingsChanged;

    /// <summary>
    /// タイムラインが変更されたときに発生するイベント
    /// </summary>
    public event Action? TimelineChanged;

    /// <summary>
    /// 現在表示中のタイムラインが変更されたときに発生するイベント
    /// </summary>
    public event Action? CurrentTimelineChanged;

    private MetasiaEditorProject? _currentProject;
    private ProjectInfo? _currentProjectInfo;

    private bool _isDirty;
    private long _changeVersion;

    /// <summary>
    /// 最後の保存以降に変更が加えられたかどうか
    /// </summary>
    public bool IsDirty
    {
        get => _isDirty;
        set
        {
            if (value)
            {
                _changeVersion++;
            }

            if (_isDirty != value)
            {
                _isDirty = value;
                IsDirtyChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// 未保存の変更が記録されるたびに増える番号。
    /// 保存の実行中に別の変更が加わったかを判定するために使う。
    /// </summary>
    public long ChangeVersion => _changeVersion;

    /// <summary>
    /// IsDirtyが変更されたときに発生するイベント
    /// </summary>
    public event Action? IsDirtyChanged;

    /// <summary>
    /// プロジェクトを読み込む。呼び出し時に完了する。
    /// </summary>
    /// <param name="project">読み込むプロジェクト</param>
    /// <returns>読み込み完了を待つタスク</returns>
    public Task LoadProjectAsync(MetasiaEditorProject project)
    {
        var initialTimeline = ResolveInitialTimeline(project);

        _currentProject = project;
        _currentProjectInfo = project.CreateMetasiaProject().Info;
        _currentTimeline = initialTimeline;
        _isDirty = false;

        ProjectLoaded?.Invoke();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 現在開いているプロジェクトを閉じる
    /// </summary>
    public void CloseProject()
    {
        _currentProject = null;
        _currentTimeline = null;
        _currentProjectInfo = null;
        _isDirty = false;
        ProjectClosed?.Invoke();
    }

    /// <summary>
    /// 開いているプロジェクトの設定を変更する。
    /// プロジェクトファイルとCurrentProjectInfoを同時に更新し、未保存の変更として扱う。
    /// </summary>
    public void ApplyProjectSettings(ProjectSettings settings)
    {
        if (_currentProject is null || _currentProjectInfo is null)
        {
            throw new InvalidOperationException("プロジェクトが読み込まれていないため、設定を変更できません。");
        }

        string? validationError = settings.Validate();
        if (validationError is not null)
        {
            throw new ArgumentException(validationError, nameof(settings));
        }

        _currentProjectInfo.Framerate = settings.Framerate;
        _currentProjectInfo.Size = new SKSize(settings.Width, settings.Height);
        _currentProjectInfo.AudioSamplingRate = settings.AudioSamplingRate;
        _currentProjectInfo.AudioChannelLayout = settings.AudioChannelLayout;

        MetasiaProjectFile projectFile = _currentProject.ProjectFile;
        projectFile.Framerate = settings.Framerate;
        projectFile.Resolution = new VideoResolution
        {
            Width = settings.Width,
            Height = settings.Height
        };
        projectFile.AudioSamplingRate = settings.AudioSamplingRate;
        projectFile.AudioChannels = (int)settings.AudioChannelLayout;
        projectFile.AudioChannelLayout = AudioChannelLayouts.ToName(settings.AudioChannelLayout);

        IsDirty = true;
        ProjectSettingsChanged?.Invoke();
    }

    /// <summary>
    /// 開くタイムラインを設定
    /// </summary>
    /// <param name="timeline">設定するタイムライン</param>
    public void SetCurrentTimeline(TimelineObject timeline)
    {
        if (_currentProject == null)
        {
            throw new InvalidOperationException("プロジェクトが読み込まれていないため、タイムラインを設定できません。");
        }

        if (ReferenceEquals(_currentTimeline, timeline))
        {
            return;
        }

        _currentTimeline = timeline;
        CurrentTimelineChanged?.Invoke();
    }

    /// <summary>
    /// プロジェクトが保存されたことを通知します。
    /// IsDirtyが変化していなくても常にIsDirtyChangedを発火します。
    /// </summary>
    public void MarkProjectSaved()
    {
        _isDirty = false;
        IsDirtyChanged?.Invoke();
    }

    public void Dispose()
    {

    }

    public void NotifyTimelineChanged()
    {
        TimelineChanged?.Invoke();
    }

    private static TimelineObject? ResolveInitialTimeline(MetasiaEditorProject project)
    {
        if (project.Timelines.Count == 0)
        {
            return null;
        }

        var rootTimelineId = project.ProjectFile.RootTimelineId;
        return project.Timelines.Find(timeline => timeline.Id == rootTimelineId)
            ?? project.Timelines[0];
    }
}

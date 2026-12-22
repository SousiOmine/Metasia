using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Models.Projects;


namespace Metasia.Editor.Models.States;

public interface IProjectState : IDisposable
{
    /// <summary>
    /// 現在のプロジェクト
    /// </summary>
    MetasiaEditorProject? CurrentProject { get; }

    /// <summary>
    /// 現在のプロジェクト情報
    /// </summary>
    ProjectInfo? CurrentProjectInfo { get; }

    /// <summary>
    /// 現在のタイムライン
    /// </summary>
    TimelineObject? CurrentTimeline { get; }

    /// <summary>
    /// プロジェクトを読み込む
    /// </summary>
    Task LoadProjectAsync(MetasiaEditorProject project);

    /// <summary>
    /// プロジェクトを閉じる
    /// </summary>
    void CloseProject();

    /// <summary>
    /// 現在のタイムラインを設定する
    /// </summary>
    void SetCurrentTimeline(TimelineObject timeline);

    /// <summary>
    /// プロジェクトが読み込まれた時に発生するイベント
    /// </summary>
    event Action? ProjectLoaded;

    /// <summary>
    /// プロジェクト設定が変更された時に発生するイベント
    /// </summary>
    event Action? ProjectSettingsChanged;

    /// <summary>
    /// 開いているプロジェクトの設定を変更する
    /// </summary>
    /// <param name="settings">変更後の設定</param>
    /// <exception cref="InvalidOperationException">プロジェクトが開かれていない場合</exception>
    /// <exception cref="ArgumentException">設定値が不正な場合</exception>
    void ApplyProjectSettings(ProjectSettings settings);

    /// <summary>
    /// プロジェクトが閉じられた時に発生するイベント
    /// </summary>
    event Action? ProjectClosed;

    /// <summary>
    /// タイムラインが変更された時に発生するイベント
    /// </summary>
    event Action? TimelineChanged;

    /// <summary>
    /// 現在表示中のタイムラインが切り替わった時に発生するイベント
    /// </summary>
    event Action? CurrentTimelineChanged;

    /// <summary>
    /// タイムラインに変更が加えられたことを通知する
    /// </summary>
    void NotifyTimelineChanged();

    /// <summary>
    /// 最後の保存以降に変更が加えられたかどうか
    /// </summary>
    bool IsDirty { get; set; }

    /// <summary>
    /// 未保存の変更が記録されるたびに増える番号。
    /// 保存の実行中に別の変更が加わったかを判定するために使う。
    /// </summary>
    long ChangeVersion { get; }

    /// <summary>
    /// IsDirtyが変更された時に発生するイベント
    /// </summary>
    event Action? IsDirtyChanged;

    /// <summary>
    /// プロジェクトが保存されたことを通知します。
    /// IsDirtyが変化していなくても常にIsDirtyChangedを発火します。
    /// </summary>
    void MarkProjectSaved();
}

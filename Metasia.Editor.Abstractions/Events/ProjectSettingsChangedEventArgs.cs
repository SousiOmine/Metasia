using Metasia.Core.Project;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// プロジェクト設定が変更されたときに渡す情報。
/// </summary>
public sealed class ProjectSettingsChangedEventArgs : EventArgs
{
    public ProjectSettingsChangedEventArgs(ProjectInfo? projectInfo)
    {
        ProjectInfo = projectInfo;
    }

    /// <summary>
    /// 変更後のプロジェクトの情報。値の複製。取得できない場合はnull。
    /// </summary>
    public ProjectInfo? ProjectInfo { get; }
}

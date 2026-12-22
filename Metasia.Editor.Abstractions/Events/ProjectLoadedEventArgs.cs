using Metasia.Core.Project;

namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// プロジェクトが読み込まれたときに渡す情報。
/// </summary>
public sealed class ProjectLoadedEventArgs : EventArgs
{
    public ProjectLoadedEventArgs(ProjectInfo? projectInfo)
    {
        ProjectInfo = projectInfo;
    }

    /// <summary>
    /// 読み込まれたプロジェクトの情報。値の複製。取得できない場合はnull。
    /// </summary>
    public ProjectInfo? ProjectInfo { get; }
}

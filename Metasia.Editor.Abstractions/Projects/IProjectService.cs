using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.Events;

namespace Metasia.Editor.Abstractions.Projects;

/// <summary>
/// プラグインから現在開いているプロジェクトの情報とタイムラインを参照するためのインターフェース。
/// 状態はエディタのUIスレッドで更新されるため、取得とイベントの購読はUIスレッドで行う。
/// プロジェクト情報は値の複製を返すため、変更してもプロジェクトには反映されない。
/// タイムラインの一覧は呼び出し時点の並びの複製を返すが、要素はプロジェクト本体への参照である。
/// </summary>
public interface IProjectService
{
    /// <summary>
    /// 現在開いているプロジェクトの情報。プロジェクトが開かれていない場合はnull。
    /// </summary>
    ProjectInfo? ProjectInfo { get; }

    /// <summary>
    /// 現在開いているプロジェクトのプロジェクトファイルがあるディレクトリのフルパス。
    /// プロジェクトが開かれていない場合と、プロジェクトファイルが未保存で保存先が決まっていない場合はnull。
    /// このパスは読み取り専用として扱い、プラグインがファイルを作成・変更する目的に使わないこと。
    /// 保存先は操作で変わるため、取得した値は呼び出し時点のものとして扱う。
    /// </summary>
    string? ProjectDirectory { get; }

    /// <summary>
    /// 現在開いているプロジェクトに含まれるタイムラインの一覧。プロジェクトが開かれていない場合は空。
    /// </summary>
    IReadOnlyList<TimelineObject> Timelines { get; }

    /// <summary>
    /// 現在表示しているタイムライン。プロジェクトが開かれていないか、タイムラインがない場合はnull。
    /// </summary>
    TimelineObject? CurrentTimeline { get; }

    /// <summary>
    /// プロジェクトが読み込まれたときに発生する。
    /// </summary>
    event EventHandler<ProjectLoadedEventArgs>? ProjectLoaded;

    /// <summary>
    /// プロジェクトが閉じられたときに発生する。
    /// </summary>
    event EventHandler<ProjectClosedEventArgs>? ProjectClosed;

    /// <summary>
    /// プロジェクト設定が変更されたときに発生する。
    /// </summary>
    event EventHandler<ProjectSettingsChangedEventArgs>? ProjectSettingsChanged;

    /// <summary>
    /// タイムラインに変更が加えられたときに発生する。
    /// </summary>
    event EventHandler<TimelineChangedEventArgs>? TimelineChanged;

    /// <summary>
    /// 現在表示しているタイムラインが切り替わったときに発生する。
    /// </summary>
    event EventHandler<CurrentTimelineChangedEventArgs>? CurrentTimelineChanged;
}

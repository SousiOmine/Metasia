using System;
using System.Collections.Generic;

namespace Metasia.Editor.Models;

/// <summary>
/// プロジェクトのファイルを書き出すためのスナップショット。
/// プロジェクトのモデルを読み取らないため、メモリ上の内容をもとに別スレッドからファイルへ書き出せる。
/// </summary>
public sealed class ProjectSaveSnapshot
{
    public ProjectSaveSnapshot(string projectJson, IReadOnlyList<ProjectSaveSnapshotEntry> timelineFiles)
    {
        ArgumentNullException.ThrowIfNull(projectJson);
        ArgumentNullException.ThrowIfNull(timelineFiles);

        ProjectJson = projectJson;
        TimelineFiles = timelineFiles;
    }

    /// <summary>project.jsonへ書き出す内容。</summary>
    public string ProjectJson { get; }

    /// <summary>timelines/以下のXMLファイルへ書き出す内容。</summary>
    public IReadOnlyList<ProjectSaveSnapshotEntry> TimelineFiles { get; }
}

/// <summary>
/// スナップショットに含まれる1つのXMLファイルの内容。
/// </summary>
/// <param name="EntryName">ZIP内のエントリ名</param>
/// <param name="Content">XMLの文字列</param>
public sealed record ProjectSaveSnapshotEntry(string EntryName, string Content);

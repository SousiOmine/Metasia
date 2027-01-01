using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Logging;
using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using DynamicData;
using Metasia.Core.Xml;
using Metasia.Core.Objects;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using System.Collections.Generic;

namespace Metasia.Editor.Models;

public class ProjectSaveLoadManager
{
    private const string ProjectJsonEntryName = "project.json";
    private const string TimelinesFolderName = "timelines/";

    /// <summary>
    /// プロジェクトをファイルへ書き出せるスナップショットにする。
    /// プロジェクトのモデルを読み取るため、そのプロジェクトを操作するスレッドで呼ぶ。
    /// </summary>
    public static ProjectSaveSnapshot CaptureSnapshot(MetasiaEditorProject editorProject)
    {
        ArgumentNullException.ThrowIfNull(editorProject);

        // 1. project.jsonの内容
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            IncludeFields = true,
        };
        string jsonString = JsonSerializer.Serialize(editorProject.ProjectFile, options);

        // 2. タイムラインをtimelines/以下に保存する内容
        var timelineFiles = new List<ProjectSaveSnapshotEntry>();
        foreach (var timeline in editorProject.Timelines)
        {
            string timelineFileName = GetTimelineFileName(timeline);
            string timelineXmlString = MetasiaObjectXmlSerializer.Serialize(timeline);
            timelineFiles.Add(new ProjectSaveSnapshotEntry(TimelinesFolderName + timelineFileName, timelineXmlString));
        }

        return new ProjectSaveSnapshot(jsonString, timelineFiles);
    }

    /// <summary>
    /// スナップショットをプロジェクトファイルとして書き出す。
    /// 一時ファイルへ書いてから置き換えるため、途中で失敗しても既存のファイルは壊れない。
    /// </summary>
    public static void WriteSnapshot(ProjectSaveSnapshot snapshot, string projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        string tempProjectFilePath = projectFilePath + ".tmp";
        string backupProjectFilePath = projectFilePath + ".bak";

        if (File.Exists(tempProjectFilePath))
        {
            File.Delete(tempProjectFilePath);
        }

        try
        {
            // ZIPアーカイブを作成
            using (var archive = ZipFile.Open(tempProjectFilePath, ZipArchiveMode.Create))
            {
                var projectEntry = archive.CreateEntry(ProjectJsonEntryName);
                using (var entryStream = projectEntry.Open())
                using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
                {
                    writer.Write(snapshot.ProjectJson);
                }

                foreach (ProjectSaveSnapshotEntry timelineFile in snapshot.TimelineFiles)
                {
                    var timelineEntry = archive.CreateEntry(timelineFile.EntryName);
                    using (var entryStream = timelineEntry.Open())
                    using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
                    {
                        writer.Write(timelineFile.Content);
                    }
                }
            }

            if (File.Exists(projectFilePath))
            {
                File.Replace(tempProjectFilePath, projectFilePath, backupProjectFilePath, true);
                if (File.Exists(backupProjectFilePath))
                {
                    File.Delete(backupProjectFilePath);
                }
            }
            else
            {
                File.Move(tempProjectFilePath, projectFilePath);
            }
        }
        catch
        {
            if (File.Exists(tempProjectFilePath))
            {
                File.Delete(tempProjectFilePath);
            }

            throw;
        }
    }

    public static void Save(MetasiaEditorProject editorProject, string projectFilePath)
    {
        WriteSnapshot(CaptureSnapshot(editorProject), projectFilePath);
    }

    public static MetasiaEditorProject Load(string projectFilePath)
    {
        return Load(projectFilePath, null);
    }

    public static MetasiaEditorProject Load(string projectFilePath, ICollection<string>? warnings)
    {
        if (!File.Exists(projectFilePath))
        {
            throw new FileNotFoundException($"プロジェクトファイルが見つかりません: {projectFilePath}");
        }

        string? dirName = Path.GetDirectoryName(projectFilePath);
        if (string.IsNullOrEmpty(dirName))
        {
            throw new ArgumentException(
                $"プロジェクトファイルのディレクトリを特定できません: {projectFilePath}",
                nameof(projectFilePath)
            );
        }

        MetasiaProjectFile? projectFile;
        List<TimelineObject> timelines = [];

        using (var archive = ZipFile.OpenRead(projectFilePath))
        {
            // 1. project.jsonを読み込み
            var projectEntry = archive.GetEntry(ProjectJsonEntryName);
            if (projectEntry == null)
            {
                throw new Exception($"{ProjectJsonEntryName}が見つかりません。ファイルが破損している可能性があります。");
            }

            string jsonContent;
            using (var entryStream = projectEntry.Open())
            using (var reader = new StreamReader(entryStream, Encoding.UTF8))
            {
                jsonContent = reader.ReadToEnd();
            }

            projectFile = JsonSerializer.Deserialize<MetasiaProjectFile>(jsonContent);
            if (projectFile is null)
            {
                throw new Exception($"{ProjectJsonEntryName}のフォーマットが不正です。");
            }

            if (projectFile.FormatVersion > MetasiaProjectFile.CurrentFormatVersion)
            {
                throw new NotSupportedException(
                    $"プロジェクトファイルの形式バージョン {projectFile.FormatVersion} は対応しているバージョン {MetasiaProjectFile.CurrentFormatVersion} より新しいため読み込めません。");
            }

            if (projectFile.FormatVersion <= 0)
            {
                projectFile.FormatVersion = MetasiaProjectFile.CurrentFormatVersion;
            }

            // 2. timelines/以下のXMLファイルを読み込み
            var timelineEntries = archive.Entries
                .Where(e => e.FullName.StartsWith(TimelinesFolderName) &&
                           e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));

            foreach (var timelineEntry in timelineEntries)
            {
                try
                {
                    string xmlContent;
                    using (var entryStream = timelineEntry.Open())
                    using (var reader = new StreamReader(entryStream, Encoding.UTF8))
                    {
                        xmlContent = reader.ReadToEnd();
                    }

                    TimelineObject? timelineObject = MetasiaObjectXmlSerializer.Deserialize<TimelineObject>(xmlContent);
                    if (timelineObject == null)
                    {
                        throw new Exception("タイムラインファイルのフォーマットが不正です。");
                    }

                    EnsureIdsAssigned(timelineObject);
                    AddValidationWarnings(timelineObject, warnings);
                    timelines.Add(timelineObject);
                }
                catch (Exception e)
                {
                    var message = $"タイムライン '{timelineEntry.FullName}' の読み込みに失敗しました。";
                    AppLogging.For<ProjectSaveLoadManager>().LogError(e, "{Message}", message);
                    warnings?.Add($"{message} {e.Message}");
                }
            }
        }

        MetasiaEditorProject editorProject = new(
            new DirectoryEntity(dirName),
            projectFile
        );
        foreach (TimelineObject timeline in timelines)
        {
            editorProject.Timelines.Add(timeline);
        }

        return editorProject;
    }

    private static void AddValidationWarnings(TimelineObject timeline, ICollection<string>? warnings)
    {
        if (warnings is null)
        {
            return;
        }

        foreach (TimelineValidationIssue issue in TimelineValidator.Validate(timeline))
        {
            warnings.Add(DescribeIssue(timeline, issue));
        }
    }

    private static string DescribeIssue(TimelineObject timeline, TimelineValidationIssue issue)
    {
        string layerText = string.IsNullOrWhiteSpace(issue.LayerId)
            ? $"レイヤー{issue.LayerIndex + 1}"
            : $"レイヤー '{issue.LayerId}'";
        string clipText = string.IsNullOrWhiteSpace(issue.ClipId) ? "IDのないクリップ" : $"クリップ '{issue.ClipId}'";
        return issue.Kind switch
        {
            TimelineValidationIssueKind.Overlap => $"タイムライン '{timeline.Id}' の{layerText}で、{clipText}がクリップ '{issue.OtherClipId}' とフレーム範囲が重なっています。",
            TimelineValidationIssueKind.DuplicateId => $"タイムライン '{timeline.Id}' の{layerText}で、同じID '{issue.ClipId}' のクリップが複数あります。",
            TimelineValidationIssueKind.InvalidRange => $"タイムライン '{timeline.Id}' の{layerText}で、{clipText}のフレーム範囲が不正です。",
            _ => $"タイムライン '{timeline.Id}' の{layerText}で、{clipText}に問題があります。"
        };
    }

    private static string GetTimelineFileName(TimelineObject timeline)
    {
        // Timeline.Idをベースにファイル名を生成
        if (timeline is null)
        {
            throw new ArgumentNullException(nameof(timeline));
        }

        if (string.IsNullOrWhiteSpace(timeline.Id))
        {
            timeline.Id = Guid.NewGuid().ToString();
        }

        return $"{timeline.Id}.xml";
    }

    /// <summary>
    /// IDが振られていないオブジェクトがあればランダムにIDを付与
    /// </summary>
    /// <param name="timeline"></param>
    private static void EnsureIdsAssigned(TimelineObject timeline)
    {
        AssignIdIfMissing(timeline);

        foreach (var visualEffect in timeline.VisualEffects)
        {
            AssignIdIfMissing(visualEffect);
        }

        foreach (var audioEffect in timeline.AudioEffects)
        {
            AssignIdIfMissing(audioEffect);
        }

        foreach (var layer in timeline.Layers)
        {
            AssignIdIfMissing(layer);

            foreach (var visualEffect in layer.VisualEffects)
            {
                AssignIdIfMissing(visualEffect);
            }

            foreach (var audioEffect in layer.AudioEffects)
            {
                AssignIdIfMissing(audioEffect);
            }

            foreach (var clip in layer.Objects)
            {
                AssignIdIfMissing(clip);

                if (clip is IRenderable renderable)
                {
                    foreach (var visualEffect in renderable.VisualEffects)
                    {
                        AssignIdIfMissing(visualEffect);
                    }
                }

                if (clip is IAudible audible)
                {
                    foreach (var audioEffect in audible.AudioEffects)
                    {
                        AssignIdIfMissing(audioEffect);
                    }
                }
            }
        }
    }

    private static void AssignIdIfMissing(IMetasiaObject target)
    {
        if (string.IsNullOrWhiteSpace(target.Id))
        {
            target.Id = Guid.NewGuid().ToString();
        }
    }
}

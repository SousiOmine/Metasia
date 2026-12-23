using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using SkiaSharp;

namespace Metasia.Editor.Models.Projects;

/// <summary>
/// project.jsonの中身（単一ファイルアーカイブ内に格納）
/// </summary>
public class MetasiaProjectFile
{
    /// <summary>
    /// 現在のプロジェクトファイル形式のバージョン
    /// </summary>
    public const int CurrentFormatVersion = 1;

    /// <summary>
    /// プロジェクトファイル形式のバージョン。未設定の旧ファイルは1として扱う
    /// </summary>
    public int FormatVersion { get; set; } = CurrentFormatVersion;

    /// <summary>
    /// レンダリング対象となるタイムラインのID
    /// </summary>
    public string RootTimelineId { get; set; } = "RootTimeline";

    /// <summary>
    /// フレームレート
    /// </summary>
    public int Framerate { get; set; } = 60;

    /// <summary>
    /// 動画の解像度
    /// </summary>
    public VideoResolution Resolution { get; set; } = new VideoResolution { Width = 1920, Height = 1080 };

    /// <summary>
    /// 音声のサンプリングレート（Hz）
    /// </summary>
    public int AudioSamplingRate { get; set; } = 44100;

    /// <summary>
    /// 音声のチャンネル数
    /// </summary>
    public int AudioChannels { get; set; } = 2;

    /// <summary>
    /// 音声のチャンネルレイアウト名。未設定の場合はAudioChannelsから決定する
    /// </summary>
    public string? AudioChannelLayout { get; set; }
}

public class VideoResolution
{
    /// <summary>
    /// 幅
    /// </summary>
    public float Width { get; set; }

    /// <summary>
    /// 高さ
    /// </summary>
    public float Height { get; set; }
}

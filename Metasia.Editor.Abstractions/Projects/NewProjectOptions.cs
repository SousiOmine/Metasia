using Metasia.Core.Sounds;

namespace Metasia.Editor.Abstractions.Projects;

/// <summary>
/// <see cref="IProjectLifecycleService.CreateNewProjectAsync"/>で作成するプロジェクトの設定。
/// 入力範囲はエディタの新規プロジェクト作成と同じ。
/// </summary>
public sealed class NewProjectOptions
{
    /// <summary>幅と高さの最小値。</summary>
    public const int MinDimension = 1;
    /// <summary>幅と高さの最大値。</summary>
    public const int MaxDimension = 16384;
    /// <summary>フレームレートの最小値。</summary>
    public const int MinFramerate = 1;
    /// <summary>フレームレートの最大値。</summary>
    public const int MaxFramerate = 1000;
    /// <summary>音声のサンプリングレートの最小値。</summary>
    public const int MinAudioSamplingRate = 8000;
    /// <summary>音声のサンプリングレートの最大値。</summary>
    public const int MaxAudioSamplingRate = 192000;

    /// <summary>プロジェクトの幅。1から16384。既定値は1920。</summary>
    public int Width { get; init; } = 1920;

    /// <summary>プロジェクトの高さ。1から16384。既定値は1080。</summary>
    public int Height { get; init; } = 1080;

    /// <summary>フレームレート。1から1000。既定値は30。</summary>
    public int Framerate { get; init; } = 30;

    /// <summary>音声のサンプリングレート。8000から192000Hz。既定値は44100。</summary>
    public int AudioSamplingRate { get; init; } = 44100;

    /// <summary>音声のチャンネルレイアウト。Mono、Stereo、Surround5_1のいずれか。既定値はStereo。</summary>
    public AudioChannelLayout AudioChannelLayout { get; init; } = AudioChannelLayout.Stereo;

    /// <summary>
    /// 作成後に保存するファイルパス。nullの場合は未保存の新規プロジェクトになる。
    /// 指定したファイルがすでに存在する場合はIOExceptionになる。
    /// </summary>
    public string? FilePath { get; init; }
}

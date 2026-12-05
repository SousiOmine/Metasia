using System;
using Metasia.Core.Sounds;

namespace Metasia.Editor.Models.Projects;

/// <summary>
/// プロジェクト設定ダイアログで変更できる値
/// </summary>
public sealed record ProjectSettings(
    int Width,
    int Height,
    int Framerate,
    int AudioSamplingRate,
    AudioChannelLayout AudioChannelLayout)
{
    public const int MinDimension = 1;
    public const int MaxDimension = 16384;
    public const int MinFramerate = 1;
    public const int MaxFramerate = 1000;
    public const int MinAudioSamplingRate = 8000;
    public const int MaxAudioSamplingRate = 192000;

    /// <summary>
    /// 値が有効ならnull、無効ならエラーメッセージを返す
    /// </summary>
    public string? Validate()
    {
        if (Width < MinDimension || Width > MaxDimension)
        {
            return $"幅は{MinDimension}から{MaxDimension}の範囲で指定してください。";
        }

        if (Height < MinDimension || Height > MaxDimension)
        {
            return $"高さは{MinDimension}から{MaxDimension}の範囲で指定してください。";
        }

        if (Framerate < MinFramerate || Framerate > MaxFramerate)
        {
            return $"フレームレートは{MinFramerate}から{MaxFramerate}の範囲で指定してください。";
        }

        if (AudioSamplingRate < MinAudioSamplingRate || AudioSamplingRate > MaxAudioSamplingRate)
        {
            return $"サンプリングレートは{MinAudioSamplingRate}から{MaxAudioSamplingRate}Hzの範囲で指定してください。";
        }

        if (!Enum.IsDefined(AudioChannelLayout))
        {
            return "音声のチャンネルレイアウトが不正です。";
        }

        return null;
    }
}

using Metasia.Core.Sounds;

namespace Metasia.Core.Media;

public class AudioSampleResult
{
    public bool IsSuccessful { get; set; } = false;

    /// <summary>
    /// 読み込みに失敗した理由。取得できなかった場合はnull。
    /// </summary>
    public string? ErrorMessage { get; set; }

    public IAudioChunk? Chunk { get; set; } = null;
    public long ActualStartSample { get; set; } = 0;
    public int ActualSampleCount { get; set; } = 0;
}

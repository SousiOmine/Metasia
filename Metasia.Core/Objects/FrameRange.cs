namespace Metasia.Core.Objects;

/// <summary>
/// タイムライン上のフレーム区間。両端のフレームを含む閉区間で表す。
/// フレーム数とサンプル位置の計算はこの型に集める。
/// </summary>
internal readonly record struct FrameRange
{
    public FrameRange(int start, int end)
    {
        if (start > end)
        {
            throw new ArgumentOutOfRangeException(nameof(start), "開始フレームは終了フレーム以下である必要があります。");
        }

        Start = start;
        End = end;
    }

    public int Start { get; }

    public int End { get; }

    /// <summary>
    /// 区間に含まれるフレーム数。両端を含む。
    /// </summary>
    public int FrameCount => End - Start + 1;

    /// <summary>
    /// 区間の先頭フレームの開始サンプル位置。
    /// </summary>
    public long StartSamplePosition(int sampleRate, double frameRate)
    {
        return (long)(Start * (sampleRate / frameRate));
    }

    /// <summary>
    /// 区間の終端フレームの終わり、つまり区間の音声が占める範囲の次のサンプル位置。
    /// </summary>
    public long EndSamplePosition(int sampleRate, double frameRate)
    {
        return (long)(((long)End + 1) * (sampleRate / frameRate));
    }

    public bool Contains(int frame)
    {
        return frame >= Start && frame <= End;
    }

    public bool Overlaps(FrameRange other)
    {
        return Start <= other.End && End >= other.Start;
    }

    /// <summary>
    /// 指定したフレームで前半と後半の2つの区間に分ける。指定したフレームは後半の先頭になる。
    /// </summary>
    public (FrameRange First, FrameRange Second) Split(int frame)
    {
        if (frame <= Start || frame > End)
        {
            throw new ArgumentOutOfRangeException(nameof(frame), "分割フレームは開始フレームより大きく、終了フレーム以下である必要があります。");
        }

        return (new FrameRange(Start, frame - 1), new FrameRange(frame, End));
    }
}

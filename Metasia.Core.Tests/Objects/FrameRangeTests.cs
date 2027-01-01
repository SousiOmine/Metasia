using Metasia.Core.Objects;

namespace Metasia.Core.Tests.Objects;

/// <summary>
/// フレーム区間（両端を含む閉区間）の計算のテスト。
/// </summary>
[TestFixture]
public class FrameRangeTests
{
    [Test]
    public void FrameCount_IncludesBothEnds()
    {
        var range = new FrameRange(0, 10);

        Assert.That(range.FrameCount, Is.EqualTo(11));
    }

    [Test]
    public void FrameCount_SingleFrame_IsOne()
    {
        var range = new FrameRange(5, 5);

        Assert.That(range.FrameCount, Is.EqualTo(1));
    }

    [Test]
    public void Contains_ChecksBothEndsInclusive()
    {
        var range = new FrameRange(10, 20);

        Assert.Multiple(() =>
        {
            Assert.That(range.Contains(9), Is.False);
            Assert.That(range.Contains(10), Is.True);
            Assert.That(range.Contains(20), Is.True);
            Assert.That(range.Contains(21), Is.False);
        });
    }

    [Test]
    public void Overlaps_ReturnsTrueWhenRangesShareAFrame()
    {
        var range = new FrameRange(10, 20);

        Assert.Multiple(() =>
        {
            Assert.That(range.Overlaps(new FrameRange(20, 30)), Is.True);
            Assert.That(range.Overlaps(new FrameRange(10, 10)), Is.True);
            Assert.That(range.Overlaps(new FrameRange(21, 30)), Is.False);
            Assert.That(range.Overlaps(new FrameRange(0, 9)), Is.False);
        });
    }

    [Test]
    public void Split_PutsSplitFrameAtStartOfSecondRange()
    {
        var range = new FrameRange(10, 20);

        var (first, second) = range.Split(15);

        Assert.Multiple(() =>
        {
            Assert.That(first.Start, Is.EqualTo(10));
            Assert.That(first.End, Is.EqualTo(14));
            Assert.That(first.FrameCount, Is.EqualTo(5));
            Assert.That(second.Start, Is.EqualTo(15));
            Assert.That(second.End, Is.EqualTo(20));
            Assert.That(second.FrameCount, Is.EqualTo(6));
            Assert.That(first.FrameCount + second.FrameCount, Is.EqualTo(range.FrameCount));
        });
    }

    [Test]
    public void EndSamplePosition_IncludesTheLastFrame()
    {
        // 44100Hz, 60fps では 1 フレーム = 735 サンプル
        var range = new FrameRange(0, 10);

        Assert.Multiple(() =>
        {
            Assert.That(range.StartSamplePosition(44100, 60), Is.EqualTo(0));
            Assert.That(range.EndSamplePosition(44100, 60), Is.EqualTo(11 * 735));
        });
    }

    [Test]
    public void Constructor_StartAfterEnd_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRange(10, 9));
    }
}

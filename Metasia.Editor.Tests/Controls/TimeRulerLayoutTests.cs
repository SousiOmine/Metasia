using System;
using Metasia.Editor.Controls;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Controls;

[TestFixture]
public class TimeRulerLayoutTests
{
    private static double ApproximateWidth(TimeRulerFormat format, double seconds)
    {
        return TimeRulerLayout.FormatTime(seconds, format).Length * 7.0;
    }

    [Test]
    public void SelectTickInterval_ChoosesSmallestIntervalMeetingMinimumSpacing()
    {
        Assert.That(TimeRulerLayout.SelectTickInterval(6.0, 10.0), Is.EqualTo(2.5));
        Assert.That(TimeRulerLayout.SelectTickInterval(0.03, 10.0), Is.EqualTo(600.0));
    }

    [Test]
    public void SelectLabelInterval_LeavesEnoughSpaceForMeasuredTextAtMinimumZoom()
    {
        const double pixelsPerSecond = 0.03; // 30fps, 0.001 frame per DIP
        double tickInterval = TimeRulerLayout.SelectTickInterval(pixelsPerSecond, 10.0);
        double labelInterval = TimeRulerLayout.SelectLabelInterval(
            tickInterval,
            pixelsPerSecond,
            50.0,
            visibleSeconds: 5000.0 / pixelsPerSecond,
            ApproximateWidth);

        var format = TimeRulerLayout.GetTimeFormat(labelInterval);
        double textWidth = ApproximateWidth(format, 0);
        double spacing = labelInterval * pixelsPerSecond;

        Assert.That(spacing, Is.GreaterThanOrEqualTo(Math.Max(50.0, textWidth * 1.5 + TimeRulerLayout.LabelGap - 1e-9)));
        Assert.That(TimeRulerLayout.IsIntegerMultiple(labelInterval, tickInterval), Is.True);
    }

    [Test]
    public void SelectLabelInterval_AvoidsCrowdedLabelsAtOldMinimumZoom()
    {
        // 30fps、0.1 frame/DIPでは1秒が3DIPしかない
        const double pixelsPerSecond = 3.0;
        double tickInterval = TimeRulerLayout.SelectTickInterval(pixelsPerSecond, 10.0);
        double labelInterval = TimeRulerLayout.SelectLabelInterval(
            tickInterval,
            pixelsPerSecond,
            50.0,
            visibleSeconds: 5000.0 / pixelsPerSecond,
            ApproximateWidth);

        double textWidth = ApproximateWidth(TimeRulerLayout.GetTimeFormat(labelInterval), 0);
        Assert.That(labelInterval * pixelsPerSecond, Is.GreaterThanOrEqualTo(textWidth * 1.5 + TimeRulerLayout.LabelGap - 1e-9));
        Assert.That(labelInterval, Is.EqualTo(30.0));
    }

    [Test]
    public void GetTimeFormat_ShowsSubSecondsForFractionalInterval()
    {
        Assert.That(TimeRulerLayout.GetTimeFormat(0.5), Is.EqualTo(TimeRulerFormat.SubSeconds));
        Assert.That(TimeRulerLayout.GetTimeFormat(2.5), Is.EqualTo(TimeRulerFormat.SubSeconds));
        Assert.That(TimeRulerLayout.GetTimeFormat(5), Is.EqualTo(TimeRulerFormat.Seconds));
        Assert.That(TimeRulerLayout.GetTimeFormat(300), Is.EqualTo(TimeRulerFormat.Minutes));
        Assert.That(TimeRulerLayout.GetTimeFormat(3600), Is.EqualTo(TimeRulerFormat.Hours));
    }

    [TestCase(25 * 3600 + 61, TimeRulerFormat.Hours, "25h")]
    [TestCase(25 * 3600 + 61, TimeRulerFormat.Minutes, "25:01")]
    [TestCase(25 * 3600 + 61, TimeRulerFormat.Seconds, "25:01:01")]
    [TestCase(59.999, TimeRulerFormat.SubSeconds, "1:00.00")]
    [TestCase(2.5, TimeRulerFormat.SubSeconds, "2.50")]
    public void FormatTime_FormatsLongDurationsAndRounding(double seconds, TimeRulerFormat format, string expected)
    {
        Assert.That(TimeRulerLayout.FormatTime(seconds, format), Is.EqualTo(expected));
    }
}

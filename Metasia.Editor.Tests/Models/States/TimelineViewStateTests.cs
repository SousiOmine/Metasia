using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.States;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Models.States;

[TestFixture]
public class TimelineViewStateTests
{
    [Test]
    public void SameValueAndAfterDispose_DoNotRaise()
    {
        var state = new TimelineViewState();
        int changedCount = 0;
        state.Frame_Per_DIP_Changed += (_, _) => changedCount++;

        state.Frame_Per_DIP = 5.5;
        state.Frame_Per_DIP = 5.5;
        Assert.That(changedCount, Is.EqualTo(1));

        state.Dispose();
        state.Frame_Per_DIP = 6.0;
        Assert.That(changedCount, Is.EqualTo(1));
    }

    [Test]
    public void PropertyChanges_CarryNewValuesInEventArgs()
    {
        using var state = new TimelineViewState();
        FramePerDipChangedEventArgs? frameArgs = null;
        HorizontalScrollPositionChangedEventArgs? scrollArgs = null;
        LastPreviewFrameChangedEventArgs? previewArgs = null;
        state.Frame_Per_DIP_Changed += (_, e) => frameArgs = e;
        state.HorizontalScrollPosition_Changed += (_, e) => scrollArgs = e;
        state.LastPreviewFrame_Changed += (_, e) => previewArgs = e;

        state.Frame_Per_DIP = 5.5;
        state.HorizontalScrollPosition = 120;
        state.LastPreviewFrame = 240;

        Assert.That(frameArgs, Is.Not.Null);
        Assert.That(frameArgs!.FramePerDip, Is.EqualTo(5.5));
        Assert.That(scrollArgs, Is.Not.Null);
        Assert.That(scrollArgs!.HorizontalScrollPosition, Is.EqualTo(120));
        Assert.That(previewArgs, Is.Not.Null);
        Assert.That(previewArgs!.LastPreviewFrame, Is.EqualTo(240));
    }
}

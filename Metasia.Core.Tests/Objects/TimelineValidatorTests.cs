using System.Linq;
using NUnit.Framework;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;

namespace Metasia.Core.Tests.Objects;

[TestFixture]
public class TimelineValidatorTests
{
    private static ClipObject Clip(string id, int start, int end) => new(id) { StartFrame = start, EndFrame = end };

    [Test]
    public void CanPlace_OverlappingExistingClip_ReturnsFalse()
    {
        var existing = Clip("a", 50, 100);
        var candidate = Clip("b", 0, 0);

        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 100, 150), Is.False);
        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 0, 50), Is.False);
        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 51, 99), Is.False);
    }

    [Test]
    public void CanPlace_AdjacentClip_ReturnsTrue()
    {
        var existing = Clip("a", 50, 100);
        var candidate = Clip("b", 0, 0);

        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 0, 49), Is.True);
        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 101, 200), Is.True);
    }

    [Test]
    public void CanPlace_SingleFrameClipOnOccupiedFrame_ReturnsFalse()
    {
        var existing = Clip("a", 50, 100);
        var candidate = Clip("b", 0, 0);

        Assert.That(TimelineValidator.CanPlace(candidate, [existing], 75, 75), Is.False);
    }

    [Test]
    public void CanPlace_SameInstance_IsExcluded()
    {
        var existing = Clip("same", 50, 100);

        Assert.That(TimelineValidator.CanPlace(existing, [existing], 0, 200), Is.True);
    }

    [Test]
    public void CanPlace_DifferentInstanceWithSameId_IsNotExcluded()
    {
        var existing = Clip("same", 50, 100);
        var other = Clip("same", 0, 0);

        Assert.That(TimelineValidator.CanPlace(other, [existing], 50, 100), Is.False);
    }

    [Test]
    public void CanPlace_AlsoExcludedClips_AreIgnored()
    {
        var first = Clip("a", 50, 100);
        var second = Clip("b", 100, 150);

        Assert.That(TimelineValidator.CanPlace(first, [first, second], 0, 200, [second]), Is.True);
    }

    [Test]
    public void CanPlace_InvalidRange_ReturnsFalse()
    {
        var candidate = Clip("b", 0, 0);

        Assert.That(TimelineValidator.CanPlace(candidate, [], -1, 5), Is.False);
        Assert.That(TimelineValidator.CanPlace(candidate, [], 10, 5), Is.False);
    }

    [Test]
    public void CanSplit_OnlyInsideClip_ReturnsTrue()
    {
        var clip = Clip("a", 10, 20);

        Assert.That(TimelineValidator.CanSplit(clip, 15), Is.True);
        Assert.That(TimelineValidator.CanSplit(clip, 10), Is.False);
        Assert.That(TimelineValidator.CanSplit(clip, 20), Is.False);
    }

    [Test]
    public void Validate_OverlappingClips_ReportsOverlap()
    {
        var timeline = new TimelineObject("t");
        var layer = new LayerObject("l", "Layer");
        layer.AddClip(Clip("a", 0, 50));
        layer.AddClip(Clip("b", 50, 100));
        timeline.AddLayer(layer);

        var issues = TimelineValidator.Validate(timeline);

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0].Kind, Is.EqualTo(TimelineValidationIssueKind.Overlap));
        Assert.That(issues[0].LayerId, Is.EqualTo("l"));
        Assert.That(issues[0].LayerIndex, Is.EqualTo(0));
        Assert.That(issues[0].ClipId, Is.EqualTo("a"));
        Assert.That(issues[0].OtherClipId, Is.EqualTo("b"));
    }

    [Test]
    public void Validate_DuplicateIdInSameLayer_ReportsDuplicateId()
    {
        var timeline = new TimelineObject("t");
        var layer = new LayerObject("l", "Layer");
        layer.AddClip(Clip("dup", 0, 10));
        layer.AddClip(Clip("dup", 20, 30));
        timeline.AddLayer(layer);

        var issues = TimelineValidator.Validate(timeline);

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0].Kind, Is.EqualTo(TimelineValidationIssueKind.DuplicateId));
        Assert.That(issues[0].ClipId, Is.EqualTo("dup"));
    }

    [Test]
    public void Validate_DuplicateIdInDifferentLayers_IsReported()
    {
        var timeline = new TimelineObject("t");
        var first = new LayerObject("l1", "Layer 1");
        first.AddClip(Clip("same", 0, 10));
        var second = new LayerObject("l2", "Layer 2");
        second.AddClip(Clip("same", 0, 10));
        timeline.AddLayer(first);
        timeline.AddLayer(second);

        var issues = TimelineValidator.Validate(timeline);

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0].Kind, Is.EqualTo(TimelineValidationIssueKind.DuplicateId));
        Assert.That(issues[0].LayerId, Is.EqualTo("l2"));
    }

    [Test]
    public void Validate_InvalidRange_ReportsInvalidRangeAndSkipsOverlap()
    {
        var timeline = new TimelineObject("t");
        var layer = new LayerObject("l", "Layer");
        layer.AddClip(Clip("bad", 100, 50));
        layer.AddClip(Clip("ok", 0, 10));
        timeline.AddLayer(layer);

        var issues = TimelineValidator.Validate(timeline);

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0].Kind, Is.EqualTo(TimelineValidationIssueKind.InvalidRange));
        Assert.That(issues[0].ClipId, Is.EqualTo("bad"));
    }

    [Test]
    public void Validate_NonOverlappingClips_ReturnsEmpty()
    {
        var timeline = new TimelineObject("t");
        var layer = new LayerObject("l", "Layer");
        layer.AddClip(Clip("a", 0, 49));
        layer.AddClip(Clip("b", 50, 100));
        timeline.AddLayer(layer);

        Assert.That(TimelineValidator.Validate(timeline), Is.Empty);
    }

    [Test]
    public void Validate_OverlapCountForThreeClips_ReportsEachPair()
    {
        var timeline = new TimelineObject("t");
        var layer = new LayerObject("l", "Layer");
        layer.AddClip(Clip("a", 0, 100));
        layer.AddClip(Clip("b", 10, 20));
        layer.AddClip(Clip("c", 30, 40));
        timeline.AddLayer(layer);

        var issues = TimelineValidator.Validate(timeline);

        Assert.That(issues.Count(i => i.Kind == TimelineValidationIssueKind.Overlap), Is.EqualTo(2));
    }
}

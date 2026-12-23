using Avalonia;
using Metasia.Editor.Views.Behaviors;

namespace Metasia.Editor.Tests.Views.Behaviors;

[TestFixture]
public class ReorderLayoutTests
{
    private static readonly Rect[] VerticalBounds =
    [
        new(0, 0, 30, 30),
        new(0, 30, 30, 30),
        new(0, 60, 30, 30)
    ];

    private static readonly Rect[] HorizontalBounds =
    [
        new(0, 0, 30, 30),
        new(30, 0, 30, 30),
        new(60, 0, 30, 30)
    ];

    [TestCase(5, 0)]
    [TestCase(14, 0)]
    [TestCase(16, 1)]
    [TestCase(44, 1)]
    [TestCase(46, 2)]
    [TestCase(76, 3)]
    public void ComputeSlot_Vertical_CountsCentersAbovePointer(double y, int expected)
    {
        Assert.That(
            ReorderLayout.ComputeSlot(VerticalBounds, false, new Point(10, y)),
            Is.EqualTo(expected));
    }

    [TestCase(5, 0)]
    [TestCase(16, 1)]
    [TestCase(46, 2)]
    [TestCase(76, 3)]
    public void ComputeSlot_Horizontal_CountsCentersBeforePointer(double x, int expected)
    {
        Assert.That(
            ReorderLayout.ComputeSlot(HorizontalBounds, true, new Point(x, 10)),
            Is.EqualTo(expected));
    }

    [TestCase(0, 0, 0)]
    [TestCase(0, 1, 0)]
    [TestCase(0, 3, 2)]
    [TestCase(1, 2, 1)]
    [TestCase(2, 0, 0)]
    [TestCase(2, 3, 2)]
    public void ResolveDropIndex_AccountsForRemovedItem(int oldIndex, int slot, int expected)
    {
        Assert.That(ReorderLayout.ResolveDropIndex(oldIndex, slot), Is.EqualTo(expected));
    }

    [Test]
    public void IsHorizontal_UsesContainerLayoutDirection()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReorderLayout.IsHorizontal(HorizontalBounds), Is.True);
            Assert.That(ReorderLayout.IsHorizontal(VerticalBounds), Is.False);
        });
    }

    [Test]
    public void CreateIndicatorBounds_Vertical_PlacesLineBetweenItems()
    {
        var indicator = ReorderLayout.CreateIndicatorBounds(VerticalBounds, false, 1);

        Assert.That(indicator, Is.EqualTo(new Rect(0, 29, 30, 2)));
    }

    [Test]
    public void CreateIndicatorBounds_Horizontal_PlacesLineBetweenItems()
    {
        var indicator = ReorderLayout.CreateIndicatorBounds(HorizontalBounds, true, 1);

        Assert.That(indicator, Is.EqualTo(new Rect(29, 0, 2, 30)));
    }
}

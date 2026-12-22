using System.Collections.Generic;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using TextClip = Metasia.Core.Objects.Clips.Text;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.States;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Models.States;

[TestFixture]
public class SelectionStateTests
{
    [Test]
    public void SelectionChanged_CarriesSelectedClipsAndCurrentClip()
    {
        using var state = new SelectionState();
        var first = new TextClip { Contents = "a" };
        var second = new TextClip { Contents = "b" };
        SelectionChangedEventArgs? received = null;
        state.SelectionChanged += (_, e) => received = e;

        state.SelectClips(new List<ClipObject> { first, second });

        Assert.That(received, Is.Not.Null);
        Assert.That(received!.SelectedClips, Is.EqualTo(new ClipObject[] { first, second }));
        Assert.That(received.CurrentSelectedClip, Is.SameAs(first));
    }

    [Test]
    public void SelectionChanged_ArgsKeepStateAtEventTime()
    {
        using var state = new SelectionState();
        var first = new TextClip { Contents = "a" };
        var second = new TextClip { Contents = "b" };
        SelectionChangedEventArgs? received = null;
        state.SelectionChanged += (_, e) => received = e;

        state.SelectClip(first);
        state.SelectClip(second);
        state.UnselectClip(first);

        Assert.That(received, Is.Not.Null);
        Assert.That(received!.SelectedClips, Is.EqualTo(new ClipObject[] { second }));
        Assert.That(received.CurrentSelectedClip, Is.SameAs(second));
    }

    [Test]
    public void LayerSelectionChanged_CarriesSelectedLayer()
    {
        using var state = new SelectionState();
        var layer = new LayerObject("Layer", "Layer1");
        LayerSelectionChangedEventArgs? received = null;
        state.LayerSelectionChanged += (_, e) => received = e;

        state.SelectLayer(layer);

        Assert.That(received, Is.Not.Null);
        Assert.That(received!.SelectedLayer, Is.SameAs(layer));

        state.ClearSelectedLayer();

        Assert.That(received.SelectedLayer, Is.Null);
    }
}

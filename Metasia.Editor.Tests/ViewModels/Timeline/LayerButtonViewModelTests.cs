using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.ViewModels.Timeline;
using Metasia.Editor.Services.Editing;
using Moq;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Timeline;

[TestFixture]
public class LayerButtonViewModelTests
{
    [Test]
    public void ButtonClick_TogglesLayerActiveState_WithoutChangingSelection()
    {
        var layer = new LayerObject("layer-0", "Layer 0")
        {
            IsActive = true
        };
        var timeline = new TimelineObject("timeline");
        timeline.Layers.Add(layer);
        var projectStateMock = new Mock<IProjectState>();
        projectStateMock.SetupGet(x => x.CurrentTimeline).Returns(timeline);
        var editCommandManager = new EditCommandManager(projectStateMock.Object);
        var editingService = new EditingService(editCommandManager, projectStateMock.Object, new Metasia.Core.Xml.TypeRegistry());
        var selectionState = new SelectionState();

        using var viewModel = new LayerButtonViewModel(
            layer,
            editingService,
            projectStateMock.Object,
            selectionState);

        viewModel.ButtonClick.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(layer.IsActive, Is.False);
            Assert.That(selectionState.SelectedLayer, Is.Null);
        });
    }
}

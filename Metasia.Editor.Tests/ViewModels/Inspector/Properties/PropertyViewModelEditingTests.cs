using System.Linq;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Render;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.ViewModels.Inspector.Properties;
using Metasia.Editor.ViewModels.Inspector.Properties.Components;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Inspector.Properties;

[TestFixture]
public class PropertyViewModelEditingTests
{
    private ProjectState _projectState = null!;
    private EditCommandManager _editCommandManager = null!;
    private EditingService _editingService = null!;
    private SelectionState _selectionState = null!;

    [SetUp]
    public void SetUp()
    {
        _projectState = new ProjectState();
        _editCommandManager = new EditCommandManager(_projectState);
        _editingService = new EditingService(_editCommandManager, _projectState, new Metasia.Core.Xml.TypeRegistry(), () => true);
        _selectionState = new SelectionState();
    }

    [TearDown]
    public void TearDown()
    {
        _selectionState.Dispose();
        _projectState.Dispose();
    }

    [Test]
    public void BoolPropertyViewModel_ChangingValue_IsUndoable()
    {
        var effect = new FlipEffect();
        var vm = new BoolPropertyViewModel(
            _selectionState,
            "FlipHorizontal",
            _editingService,
            effect.FlipHorizontal,
            allowMultiClipApply: false,
            owner: effect);

        vm.PropertyValue = true;

        Assert.That(effect.FlipHorizontal, Is.True);
        _editingService.Undo();
        Assert.That(effect.FlipHorizontal, Is.False);
    }

    [Test]
    public void BoolPropertyViewModel_WithMultiClipApply_ChangesEffectOnEachSelectedClip()
    {
        var clip1 = new Text();
        var effect1 = new FlipEffect();
        clip1.VisualEffects.Add(effect1);
        var clip2 = new Text();
        var effect2 = new FlipEffect();
        clip2.VisualEffects.Add(effect2);
        _selectionState.SelectClips([clip1, clip2]);

        var vm = new BoolPropertyViewModel(
            _selectionState,
            "FlipHorizontal",
            _editingService,
            effect1.FlipHorizontal,
            allowMultiClipApply: true,
            owner: effect1);

        vm.PropertyValue = true;

        Assert.That(effect1.FlipHorizontal, Is.True);
        Assert.That(effect2.FlipHorizontal, Is.True);
        _editingService.Undo();
        Assert.That(effect1.FlipHorizontal, Is.False);
        Assert.That(effect2.FlipHorizontal, Is.False);
    }

    [Test]
    public void MetaEnumParamPropertyViewModel_ChangingIndex_IsUndoable()
    {
        var param = new MetaEnumParam("A", "B", "C");
        var vm = new MetaEnumParamPropertyViewModel(
            _selectionState,
            "TextAlign",
            _editingService,
            _projectState,
            param);

        vm.SelectedIndex = 2;

        Assert.That(param.SelectedIndex, Is.EqualTo(2));
        _editingService.Undo();
        Assert.That(param.SelectedIndex, Is.EqualTo(0));
    }

    [Test]
    public void BlendModeParamPropertyViewModel_ChangingIndex_IsUndoable()
    {
        var clip = new Text();
        var vm = new BlendModeParamPropertyViewModel(
            _selectionState,
            "BlendMode",
            _editingService,
            _projectState,
            clip.BlendMode,
            allowMultiClipApply: false,
            owner: clip);

        int multiplyIndex = BlendModeParam.AllOptions.ToList().IndexOf(BlendModeKind.Multiply);
        vm.SelectedIndex = multiplyIndex;

        Assert.That(clip.BlendMode.Value, Is.EqualTo(BlendModeKind.Multiply));
        _editingService.Undo();
        Assert.That(clip.BlendMode.Value, Is.EqualTo(BlendModeKind.SrcOver));
    }

    [Test]
    public void MetaDoubleParamPropertyViewModel_EndInteraction_IsUndoable()
    {
        var clip = new Metasia.Core.Objects.Clips.AudioObject();
        var vm = new MetaDoubleParamPropertyViewModel(
            _selectionState,
            "Speed",
            _editCommandManager,
            _editingService,
            _projectState,
            clip.Speed,
            allowMultiClipApply: false,
            owner: clip);

        vm.InteractionStartedCommand.Execute(null);
        vm.PropertyValue = 80;
        vm.InteractionCompletedCommand.Execute(null);

        Assert.That(clip.Speed.Value, Is.EqualTo(80));
        _editingService.Undo();
        Assert.That(clip.Speed.Value, Is.EqualTo(100));
    }

    [Test]
    public void MetaNumberParamPropertyViewModel_UpdatePointValue_IsUndoable()
    {
        var interpolationFactory = new InterpolationLogicMenuItemViewModelFactory(_projectState, _editingService);
        var coordPointFactory = new MetaNumberCoordPointViewModelFactory(interpolationFactory);
        var clip = new Text();
        var vm = new MetaNumberParamPropertyViewModel(
            coordPointFactory,
            _selectionState,
            "X",
            _editCommandManager,
            _editingService,
            _projectState,
            clip.X,
            allowMultiClipApply: false,
            owner: clip);

        vm.UpdatePointValue(clip.X.StartPoint, 0, 120);

        Assert.That(clip.X.StartPoint.Value, Is.EqualTo(120));
        _editingService.Undo();
        Assert.That(clip.X.StartPoint.Value, Is.EqualTo(0));
    }

    [Test]
    public void MetaNumberParamPropertyViewModel_UpdatePointFrame_IsUndoable()
    {
        var interpolationFactory = new InterpolationLogicMenuItemViewModelFactory(_projectState, _editingService);
        var coordPointFactory = new MetaNumberCoordPointViewModelFactory(interpolationFactory);
        var clip = new Text();
        clip.X.IsMovable = true;
        var middle = new Metasia.Core.Coordinate.CoordPoint { Frame = 10, Value = 50 };
        clip.X.AddPoint(middle);
        var vm = new MetaNumberParamPropertyViewModel(
            coordPointFactory,
            _selectionState,
            "X",
            _editCommandManager,
            _editingService,
            _projectState,
            clip.X,
            allowMultiClipApply: false,
            owner: clip);

        vm.UpdatePointFrame(middle, 10, 20);

        Assert.That(middle.Frame, Is.EqualTo(20));
        _editingService.Undo();
        Assert.That(middle.Frame, Is.EqualTo(10));
    }

    [Test]
    public void InterpolationLogicMenuItemViewModel_ChangingLogic_IsUndoable()
    {
        var interpolationFactory = new InterpolationLogicMenuItemViewModelFactory(_projectState, _editingService);
        var param = new MetaNumberParam<double>(0) { IsMovable = true };
        var point = new Metasia.Core.Coordinate.CoordPoint { Frame = 10, Value = 5 };
        param.AddPoint(point);
        var vm = interpolationFactory.Create(param, point, typeof(EaseInLogic));

        vm.Command.Execute(null);

        Assert.That(point.InterpolationLogic, Is.InstanceOf<EaseInLogic>());
        _editingService.Undo();
        Assert.That(point.InterpolationLogic, Is.InstanceOf<LinearLogic>());
    }
}

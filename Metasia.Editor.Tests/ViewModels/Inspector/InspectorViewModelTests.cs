using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Media;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Project;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.ViewModels;
using Metasia.Editor.ViewModels.Inspector;
using Metasia.Editor.ViewModels.Inspector.Properties;
using Metasia.Editor.ViewModels.Inspector.Properties.Components;
using Moq;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Inspector;

[TestFixture]
public class InspectorViewModelTests
{
    private string _tempDirectory = null!;
    private ProjectState _projectState = null!;
    private SelectionState _selectionState = null!;
    private EditCommandManager _editCommandManager = null!;
    private EditingService _editingService = null!;
    private TimelineObject _timeline = null!;
    private LayerObject _layer = null!;
    private Text _clipA = null!;
    private Text _clipB = null!;
    private InspectorViewModel _inspector = null!;
    private IClipSettingPaneViewModelFactory _paneFactory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "metasia-inspector-" + System.IO.Path.GetRandomFileName());
        System.IO.Directory.CreateDirectory(_tempDirectory);
        _projectState = new ProjectState();
        _timeline = new TimelineObject("Timeline1");
        _layer = new LayerObject("Layer1", "Layer1");
        _timeline.AddLayer(_layer);
        var project = new MetasiaEditorProject(
            new DirectoryEntity(_tempDirectory),
            new MetasiaProjectFile
            {
                RootTimelineId = _timeline.Id,
                Framerate = 24,
                Resolution = new VideoResolution { Width = 1280, Height = 720 },
                AudioSamplingRate = 48000,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
        project.Timelines.Add(_timeline);
        _projectState.LoadProjectAsync(project).GetAwaiter().GetResult();

        _selectionState = new SelectionState();
        var typeRegistry = new TypeRegistry();
        _editCommandManager = new EditCommandManager(_projectState);
        _editingService = new EditingService(_editCommandManager, _projectState, typeRegistry);
        // 本番のPlayerViewModelと同じく、Editの確定でTimelineChangedを通知する。
        _editingService.EditApplied += (_, _) => _projectState.NotifyTimelineChanged();

        _clipA = new Text("clipA") { StartFrame = 0, EndFrame = 30, Contents = "A0" };
        _clipB = new Text("clipB") { StartFrame = 40, EndFrame = 70, Contents = "B0" };
        _layer.AddClip(_clipA);
        _layer.AddClip(_clipB);

        _paneFactory = new ClipSettingPaneViewModelFactory(
            new PropertyRouterViewModelFactory(
                new MetaNumberParamPropertyViewModelFactory(
                    _selectionState,
                    _editingService,
                    _projectState,
                    new MetaNumberCoordPointViewModelFactory(
                        new InterpolationLogicMenuItemViewModelFactory(_projectState, _editingService))),
                new MediaPathPropertyViewModelFactory(
                    _editingService,
                    new Mock<IFileDialogService>().Object,
                    _projectState,
                    new Mock<ISettingsService>().Object,
                    new ProjectUiWorkflow(
                        new Mock<IProjectLifecycleService>().Object,
                        new Mock<IProjectSnapshotService>().Object,
                        new Mock<IFileDialogService>().Object)),
                new StringPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                new MetaDoubleParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                new MetaEnumParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                CreateFontParamFactory(),
                new ColorPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                new LayerTargetPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                new BlendModeParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                new BoolPropertyViewModelFactory(_selectionState, _editingService),
                new IntParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
                _projectState),
            CreateAudioEffectsFactory(),
            CreateVisualEffectsFactory(),
            _editingService,
            _projectState);

        _inspector = new InspectorViewModel(_selectionState, _projectState, _paneFactory);
    }

    [TearDown]
    public void TearDown()
    {
        _inspector.Dispose();
        _selectionState.Dispose();
        _projectState.Dispose();
        System.IO.Directory.Delete(_tempDirectory, true);
    }

    private MetaFontParamPropertyViewModelFactory CreateFontParamFactory()
    {
        var fontCatalog = new Mock<IFontCatalogService>();
        fontCatalog.Setup(x => x.GetInstalledFonts()).Returns(["Inter"]);
        fontCatalog.Setup(x => x.GetRecentFonts()).Returns([]);
        return new MetaFontParamPropertyViewModelFactory(_selectionState, _editingService, _projectState, fontCatalog.Object);
    }

    private AudioEffectsViewModelFactory CreateAudioEffectsFactory()
    {
        return new AudioEffectsViewModelFactory(
            _projectState,
            _editingService,
            CreateRouterFactory(),
            new Mock<INewObjectSelectViewModelFactory>().Object);
    }

    private VisualEffectsViewModelFactory CreateVisualEffectsFactory()
    {
        return new VisualEffectsViewModelFactory(
            _projectState,
            _editingService,
            CreateRouterFactory(),
            new Mock<INewObjectSelectViewModelFactory>().Object);
    }

    private IPropertyRouterViewModelFactory CreateRouterFactory()
    {
        return new PropertyRouterViewModelFactory(
            new MetaNumberParamPropertyViewModelFactory(
                _selectionState,
                _editingService,
                _projectState,
                new MetaNumberCoordPointViewModelFactory(
                    new InterpolationLogicMenuItemViewModelFactory(_projectState, _editingService))),
            new MediaPathPropertyViewModelFactory(
                _editingService,
                new Mock<IFileDialogService>().Object,
                _projectState,
                new Mock<ISettingsService>().Object,
                new ProjectUiWorkflow(
                    new Mock<IProjectLifecycleService>().Object,
                    new Mock<IProjectSnapshotService>().Object,
                    new Mock<IFileDialogService>().Object)),
            new StringPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            new MetaDoubleParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            new MetaEnumParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            CreateFontParamFactory(),
            new ColorPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            new LayerTargetPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            new BlendModeParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            new BoolPropertyViewModelFactory(_selectionState, _editingService),
            new IntParamPropertyViewModelFactory(_selectionState, _editingService, _projectState),
            _projectState);
    }

    private static int CountSubscribers(object target, string eventFieldName)
    {
        var field = target.GetType().GetField(eventFieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.That(field, Is.Not.Null, eventFieldName + " のフィールドが見つかりません。");
        var value = field!.GetValue(target) as Delegate;
        return value?.GetInvocationList().Length ?? 0;
    }

    private StringPropertyViewModel FindStringProperty(ClipSettingPaneViewModel pane)
    {
        return pane.Properties.Select(x => x.StringPropertyVm).First(x => x is not null)!;
    }

    [Test]
    public void SelectionChange_DisposesPreviousPaneAndUnsubscribesItsChildren()
    {
        int selectionBaseline = CountSubscribers(_selectionState, "SelectionChanged");
        int timelineBaseline = CountSubscribers(_projectState, "TimelineChanged");

        _selectionState.SelectClip(_clipA);
        Assert.That(_inspector.ClipSettingPanes, Has.Count.EqualTo(1));
        var firstPane = _inspector.ClipSettingPanes[0];
        var firstString = FindStringProperty(firstPane);
        int selectionAfterFirst = CountSubscribers(_selectionState, "SelectionChanged");
        int timelineAfterFirst = CountSubscribers(_projectState, "TimelineChanged");
        Assert.That(selectionAfterFirst, Is.GreaterThan(selectionBaseline));
        Assert.That(timelineAfterFirst, Is.GreaterThan(timelineBaseline));

        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(_clipB);

        Assert.That(_inspector.ClipSettingPanes, Has.Count.EqualTo(1));
        Assert.That(_inspector.ClipSettingPanes[0], Is.Not.SameAs(firstPane));
        Assert.That(firstPane.Properties, Is.Empty);
        Assert.That(firstString.PropertyIdentifier, Is.EqualTo("TextContents"));
        Assert.That(CountSubscribers(_selectionState, "SelectionChanged"), Is.EqualTo(selectionAfterFirst));
        Assert.That(CountSubscribers(_projectState, "TimelineChanged"), Is.EqualTo(timelineAfterFirst));
    }

    [Test]
    public void ClearSelection_DisposesPaneAndReturnsSubscribersToBaseline()
    {
        int selectionBaseline = CountSubscribers(_selectionState, "SelectionChanged");
        int timelineBaseline = CountSubscribers(_projectState, "TimelineChanged");

        _selectionState.SelectClip(_clipA);
        _selectionState.ClearSelectedClips();

        Assert.That(_inspector.ClipSettingPanes, Is.Empty);
        Assert.That(CountSubscribers(_selectionState, "SelectionChanged"), Is.EqualTo(selectionBaseline));
        Assert.That(CountSubscribers(_projectState, "TimelineChanged"), Is.EqualTo(timelineBaseline));
    }

    [Test]
    public void Dispose_UnsubscribesSelectionAndClearsPanes()
    {
        int selectionBaseline = CountSubscribers(_selectionState, "SelectionChanged") - 1;
        _selectionState.SelectClip(_clipA);
        Assert.That(CountSubscribers(_projectState, "TimelineChanged"), Is.GreaterThan(0));

        _inspector.Dispose();

        Assert.That(_inspector.ClipSettingPanes, Is.Empty);
        Assert.That(CountSubscribers(_selectionState, "SelectionChanged"), Is.EqualTo(selectionBaseline));
        var field = typeof(ProjectState).GetField("TimelineChanged", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        var delegates = (field.GetValue(_projectState) as Delegate)?.GetInvocationList() ?? [];
        Assert.That(delegates.Select(d => d.Target?.GetType().FullName), Is.Empty);
    }

    [Test]
    public async Task EditingStringThenChangingSelection_AppliesOnlyToOriginalClip()
    {
        _selectionState.SelectClip(_clipA);
        var pane = _inspector.ClipSettingPanes[0];
        var stringVm = FindStringProperty(pane);

        stringVm.PropertyValue = "A-edited";
        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(_clipB);

        Assert.That(_clipA.Contents, Is.EqualTo("A-edited"));
        Assert.That(_clipB.Contents, Is.EqualTo("B0"));

        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("A-edited"));
        Assert.That(_clipB.Contents, Is.EqualTo("B0"));

        _editingService.Undo();
        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_clipB.Contents, Is.EqualTo("B0"));
    }

    [Test]
    public void SelectionChange_DisposesDebounceTimerOfOldStringPropertyViewModel()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-edited";
        var timerField = typeof(StringPropertyViewModel).GetField("_valueEnterTimer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var timer = (InputDebounceTimer)timerField.GetValue(stringVm)!;
        Assert.That(timer.IsDisposed, Is.False);

        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(_clipB);

        Assert.That(timer.IsDisposed, Is.True);
    }

    [Test]
    public async Task EditingStringThenDisposingPane_CommitsToOriginalClipAndStopsTimer()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-edited";

        _inspector.Dispose();
        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("A-edited"));
        _editingService.Undo();
        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public async Task EditingColorThenChangingSelection_AppliesOnlyToOriginalClip()
    {
        _selectionState.SelectClip(_clipA);
        var colorVm = _inspector.ClipSettingPanes[0].Properties.Select(x => x.ColorPropertyVm).First(x => x is not null);
        colorVm.SelectedColor = Color.FromRgb(10, 20, 30);

        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(_clipB);
        await Task.Delay(400);

        Assert.That(_clipA.Color.R, Is.EqualTo(10));
        Assert.That(_clipA.Color.G, Is.EqualTo(20));
        Assert.That(_clipA.Color.B, Is.EqualTo(30));
        Assert.That(_clipB.Color.R, Is.EqualTo(255));
        Assert.That(_clipB.Color.G, Is.EqualTo(255));
        Assert.That(_clipB.Color.B, Is.EqualTo(255));
    }

    [Test]
    public async Task EditingLayerTargetThenChangingSelection_AppliesOnlyToOriginalClip()
    {
        var groupA = new GroupControlObject("groupA") { StartFrame = 100, EndFrame = 130 };
        var groupB = new GroupControlObject("groupB") { StartFrame = 140, EndFrame = 170 };
        _layer.AddClip(groupA);
        _layer.AddClip(groupB);

        _selectionState.SelectClip(groupA);
        var layerTargetVm = _inspector.ClipSettingPanes[0].Properties.Select(x => x.LayerTargetPropertyVm).First(x => x is not null);
        Assert.That(layerTargetVm.IsInfinite, Is.False);
        layerTargetVm.IsInfinite = true;
        layerTargetVm.IsInfinite = false;
        layerTargetVm.LayerCount = 3;

        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(groupB);
        await Task.Delay(400);

        Assert.That(groupA.TargetLayers.IsInfinite, Is.False);
        Assert.That(groupA.TargetLayers.LayerCount, Is.EqualTo(3));
        Assert.That(groupB.TargetLayers.IsInfinite, Is.False);
        Assert.That(groupB.TargetLayers.LayerCount, Is.EqualTo(5));
    }

    [Test]
    public void Dispose_PropertyRouterUnsubscribesAndDisposesChildren()
    {
        _selectionState.SelectClip(_clipA);
        var router = _inspector.ClipSettingPanes[0].Properties.Select(x => x).First(x => x.MetaNumberParamPropertyVm is not null);
        var numberVm = router.MetaNumberParamPropertyVm!;
        Assert.That(numberVm.CoordPoints, Is.Not.Empty);
        int timelineBefore = CountSubscribers(_projectState, "TimelineChanged");

        router.Dispose();

        Assert.That(numberVm.CoordPoints, Is.Empty);
        Assert.That(CountSubscribers(_projectState, "TimelineChanged"), Is.LessThan(timelineBefore));
    }

    [Test]
    public async Task EditingEffectColorThenChangingEffectSelection_CommitsOnlyToOriginalEffectWithoutReentranceError()
    {
        var effect1 = new Metasia.Core.Objects.VisualEffects.BorderEffect { Id = "border1" };
        var effect2 = new Metasia.Core.Objects.VisualEffects.BorderEffect { Id = "border2" };
        _clipA.VisualEffects.Add(effect1);
        _clipA.VisualEffects.Add(effect2);
        _projectState.NotifyTimelineChanged();

        _selectionState.SelectClip(_clipA);
        var effectsVm = _inspector.ClipSettingPanes[0].VisualEffectsVm;
        effectsVm.SelectedVisualEffectItem = effectsVm.VisualEffectItems.First(x => x.EffectId == "border1");
        var colorVm = effectsVm.Properties.Select(x => x.ColorPropertyVm).First(x => x is not null);
        colorVm.SelectedColor = Color.FromRgb(1, 2, 3);

        effectsVm.SelectedVisualEffectItem = effectsVm.VisualEffectItems.First(x => x.EffectId == "border2");
        await Task.Delay(400);

        Assert.That(effect1.Color.R, Is.EqualTo(1));
        Assert.That(effect1.Color.G, Is.EqualTo(2));
        Assert.That(effect1.Color.B, Is.EqualTo(3));
        Assert.That(effect2.Color.R, Is.EqualTo(0));
        Assert.That(effect2.Color.G, Is.EqualTo(0));
        Assert.That(effect2.Color.B, Is.EqualTo(0));
        Assert.That(effectsVm.Properties.Select(x => x.ColorPropertyVm).First(x => x is not null).SelectedColor, Is.EqualTo(Color.FromRgb(0, 0, 0)));
    }

    [Test]
    public async Task EditingEffectColorThenChangingClipSelection_CommitsOnlyToOriginalClip()
    {
        var effect = new Metasia.Core.Objects.VisualEffects.BorderEffect { Id = "border" };
        var otherEffect = new Metasia.Core.Objects.VisualEffects.BorderEffect { Id = "border-other" };
        _clipA.VisualEffects.Add(effect);
        _clipB.VisualEffects.Add(otherEffect);

        _selectionState.SelectClip(_clipA);
        var effectsVm = _inspector.ClipSettingPanes[0].VisualEffectsVm;
        effectsVm.SelectedVisualEffectItem = effectsVm.VisualEffectItems.First(x => x.EffectId == "border");
        var colorVm = effectsVm.Properties.Select(x => x.ColorPropertyVm).First(x => x is not null);
        colorVm.SelectedColor = Color.FromRgb(9, 8, 7);

        _selectionState.ClearSelectedClips();
        _selectionState.SelectClip(_clipB);
        await Task.Delay(400);

        Assert.That(effect.Color.R, Is.EqualTo(9));
        Assert.That(effect.Color.G, Is.EqualTo(8));
        Assert.That(effect.Color.B, Is.EqualTo(7));
        Assert.That(otherEffect.Color.R, Is.EqualTo(0));
        Assert.That(otherEffect.Color.G, Is.EqualTo(0));
        Assert.That(otherEffect.Color.B, Is.EqualTo(0));
    }

    [Test]
    public async Task EditingStringThenOtherEditArrives_KeepsSnapshotValueAndAppliesToOriginalClip()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-edited";

        _editingService.Edit("別の編集", session => session.SetClipsActive([_clipB], false));
        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("A-edited"));
        Assert.That(_clipB.IsActive, Is.False);
        Assert.That(_clipA.IsActive, Is.True);
    }

    [Test]
    public async Task EditingLayerTargetThenOtherEditArrives_KeepsPendingValue()
    {
        var group = new GroupControlObject("group") { StartFrame = 100, EndFrame = 130 };
        _layer.AddClip(group);
        _selectionState.SelectClip(group);
        var layerTargetVm = _inspector.ClipSettingPanes[0].Properties.Select(x => x.LayerTargetPropertyVm).First(x => x is not null);

        Assert.That(layerTargetVm.IsInfinite, Is.False);
        layerTargetVm.LayerCount = 4;
        _editingService.Edit("別の編集", session => session.SetClipsActive([group], false));
        await Task.Delay(400);

        Assert.That(group.IsActive, Is.False);
        Assert.That(group.TargetLayers.IsInfinite, Is.False);
        Assert.That(group.TargetLayers.LayerCount, Is.EqualTo(4));
    }

    [Test]
    public async Task EditingStringThenReturningToOriginalValue_CancelsPreviewWithoutAddingHistory()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-edited";
        stringVm.PropertyValue = "A0";
        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public async Task EditingString_WaitsForDebounceThenCommitsOnce()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-1";
        stringVm.PropertyValue = "A-2";

        Assert.That(_clipA.Contents, Is.EqualTo("A-2"), "プレビューは即時反映");
        Assert.That(_editingService.CanUndo, Is.False, "デバウンス確定前は履歴に入らない");
        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("A-2"));
        Assert.That(_editingService.CanUndo, Is.True);
        _editingService.Undo();
        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public async Task EditingStringWithMultiSelection_AppliesToAllSelectedClipsOnly()
    {
        _selectionState.SelectClips([_clipA, _clipB]);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "both";
        await Task.Delay(400);

        Assert.That(_clipA.Contents, Is.EqualTo("both"));
        Assert.That(_clipB.Contents, Is.EqualTo("both"));
        _editingService.Undo();
        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_clipB.Contents, Is.EqualTo("B0"));
    }

    [Test]
    public void EditingAudioEffect_ReloadKeepsSelectionAndDoesNotDuplicateProperties()
    {
        var audio = new AudioObject("audio") { StartFrame = 200, EndFrame = 230 };
        var effect = new Metasia.Core.Objects.AudioEffects.VolumeFadeEffect { Id = "fade" };
        audio.AudioEffects.Add(effect);
        _layer.AddClip(audio);

        _selectionState.SelectClip(audio);
        var pane = _inspector.ClipSettingPanes[0];
        var effectsVm = pane.AudioEffectsVm;
        Assert.That(effectsVm, Is.Not.Null);
        effectsVm!.SelectedAudioEffectItem = effectsVm.AudioEffectItems.First(x => x.EffectId == "fade");
        Assert.That(effectsVm.Properties, Has.Count.EqualTo(2));

        _editingService.Edit("音声エフェクトの有効状態を変更", session => session.SetAudioEffectActive(audio, effect, false));

        Assert.That(effectsVm.SelectedAudioEffectItem, Is.Not.Null);
        Assert.That(effectsVm.SelectedAudioEffectItem!.EffectId, Is.EqualTo("fade"));
        Assert.That(effectsVm.Properties, Has.Count.EqualTo(2));
        Assert.That(effectsVm.Properties.Any(x => x.MetaDoubleParamPropertyVm is not null), Is.True);
    }

    [Test]
    public void EditingVisualEffectIsActive_ReloadKeepsSelectionAndDoesNotDuplicateProperties()
    {
        var effect = new Metasia.Core.Objects.VisualEffects.BorderEffect { Id = "border" };
        _clipA.VisualEffects.Add(effect);

        _selectionState.SelectClip(_clipA);
        var effectsVm = _inspector.ClipSettingPanes[0].VisualEffectsVm;
        effectsVm.SelectedVisualEffectItem = effectsVm.VisualEffectItems.First(x => x.EffectId == "border");
        int propertyCount = effectsVm.Properties.Count;
        Assert.That(propertyCount, Is.GreaterThan(0));

        _editingService.Edit("視覚エフェクトの有効状態を変更", session => session.SetVisualEffectActive(_clipA, effect, false));

        Assert.That(effectsVm.SelectedVisualEffectItem, Is.Not.Null);
        Assert.That(effectsVm.SelectedVisualEffectItem!.EffectId, Is.EqualTo("border"));
        Assert.That(effectsVm.Properties, Has.Count.EqualTo(propertyCount));
    }

    [Test]
    public async Task EditingColorThenReturningToOriginalValue_CancelsPreviewWithoutHistory()
    {
        _selectionState.SelectClip(_clipA);
        var colorVm = _inspector.ClipSettingPanes[0].Properties.Select(x => x.ColorPropertyVm).First(x => x is not null);
        colorVm.SelectedColor = Color.FromRgb(5, 6, 7);
        colorVm.SelectedColor = Color.FromRgb(255, 255, 255);
        await Task.Delay(400);

        Assert.That(_clipA.Color.R, Is.EqualTo(255));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public async Task EditingLayerTargetThenReturningToOriginalValue_CancelsPreviewWithoutHistory()
    {
        var group = new GroupControlObject("group") { StartFrame = 100, EndFrame = 130 };
        _layer.AddClip(group);
        _selectionState.SelectClip(group);
        var layerTargetVm = _inspector.ClipSettingPanes[0].Properties.Select(x => x.LayerTargetPropertyVm).First(x => x is not null);
        var originalLayerCount = group.TargetLayers.LayerCount;

        layerTargetVm.LayerCount = originalLayerCount + 1;
        layerTargetVm.LayerCount = originalLayerCount;
        await Task.Delay(400);

        Assert.That(group.TargetLayers.LayerCount, Is.EqualTo(originalLayerCount));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void Dispose_TextPendingChangeThenDisposeAgain_DoesNotDuplicateEdit()
    {
        _selectionState.SelectClip(_clipA);
        var stringVm = FindStringProperty(_inspector.ClipSettingPanes[0]);
        stringVm.PropertyValue = "A-edited";

        _inspector.Dispose();
        _inspector.Dispose();

        Assert.That(_clipA.Contents, Is.EqualTo("A-edited"));
        _editingService.Undo();
        Assert.That(_clipA.Contents, Is.EqualTo("A0"));
        Assert.That(_editingService.CanUndo, Is.False);
    }
}

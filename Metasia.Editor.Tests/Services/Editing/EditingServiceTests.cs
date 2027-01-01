using System.IO;
using System.Threading.Tasks;
using Metasia.Core.Coordinate;
using Metasia.Core.Coordinate.InterpolationLogic;
using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.Events;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Parameters;
using Metasia.Core.Objects.Parameters.Color;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Render;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Editing;
using Moq;
using TextClip = Metasia.Core.Objects.Clips.Text;
using NUnit.Framework;

namespace Metasia.Editor.Tests.Services.Editing;

[TestFixture]
public class EditingServiceTests
{
    private string _tempDirectory = null!;
    private ProjectState _projectState = null!;
    private EditCommandManager _editCommandManager = null!;
    private TypeRegistry _typeRegistry = null!;
    private EditingService _editingService = null!;
    private MetasiaEditorProject _project = null!;
    private TimelineObject _timeline = null!;
    private LayerObject _layer = null!;
    private LayerObject _secondLayer = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDirectory);
        _projectState = new ProjectState();
        _timeline = new TimelineObject("Timeline1");
        _layer = new LayerObject("Layer1", "Layer1");
        _secondLayer = new LayerObject("Layer2", "Layer2");
        _timeline.AddLayer(_layer);
        _timeline.AddLayer(_secondLayer);
        _project = CreateProject(_timeline.Id);
        _project.Timelines.Add(_timeline);
        _projectState.LoadProjectAsync(_project).GetAwaiter().GetResult();
        _typeRegistry = new TypeRegistry();
        _typeRegistry.Register("metasia/core", "Text", typeof(TextClip));
        _typeRegistry.Register("metasia/core", "Layer", typeof(LayerObject));
        _typeRegistry.Register("metasia/core", "FlipEffect", typeof(FlipEffect));
        _typeRegistry.Register("metasia/core", "VolumeFadeEffect", typeof(VolumeFadeEffect));
        _editCommandManager = new EditCommandManager(_projectState);
        _editingService = new EditingService(_editCommandManager, _projectState, _typeRegistry);
    }

    [TearDown]
    public void TearDown()
    {
        _projectState.Dispose();
        Directory.Delete(_tempDirectory, true);
    }

    [Test]
    public void Edit_AppliesOperationsAndUndoesAsSingleHistoryEntry()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        int executedCount = 0;
        IEditCommand? executedCommand = null;
        _editCommandManager.CommandExecuted += (_, command) =>
        {
            executedCount++;
            executedCommand = command;
        };

        _editingService.Edit("テスト編集", session =>
        {
            session.AddClip(_layer, clip1);
            session.AddClip(_layer, clip2);
            session.SetClipsActive([clip1], false);
            session.ResizeClip(clip2, 35, 60);
        });

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip2 }));
        Assert.That(clip1.IsActive, Is.False);
        Assert.That(clip2.StartFrame, Is.EqualTo(35));
        Assert.That(clip2.EndFrame, Is.EqualTo(60));
        Assert.That(executedCount, Is.EqualTo(1));
        Assert.That(executedCommand!.Description, Is.EqualTo("テスト編集"));
        Assert.That(_editingService.CanUndo, Is.True);
        Assert.That(_editingService.CanRedo, Is.False);

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(clip1.IsActive, Is.True);
        Assert.That(clip2.StartFrame, Is.EqualTo(30));
        Assert.That(clip2.EndFrame, Is.EqualTo(50));
        Assert.That(_editingService.CanUndo, Is.False);
        Assert.That(_editingService.CanRedo, Is.True);

        _editingService.Redo();

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip2 }));
        Assert.That(clip1.IsActive, Is.False);
        Assert.That(clip2.StartFrame, Is.EqualTo(35));
        Assert.That(clip2.EndFrame, Is.EqualTo(60));
    }

    [Test]
    public void AddClip_WithTypeId_CreatesClipFromRegistry()
    {
        ClipObject? added = null;

        _editingService.Edit("テキストの追加", session =>
        {
            added = session.AddClip(_layer, "metasia/core:Text", 10, 40);
        });

        Assert.That(added, Is.InstanceOf<TextClip>());
        Assert.That(added!.Id, Is.Not.Empty);
        Assert.That(added.StartFrame, Is.EqualTo(10));
        Assert.That(added.EndFrame, Is.EqualTo(40));
        Assert.That(_layer.Objects, Is.EqualTo(new[] { added }));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
    }

    [Test]
    public void AddClip_WithTypeId_CanModifyCreatedClipInSameEdit()
    {
        ClipObject? added = null;

        _editingService.Edit("テキストの追加とリサイズ", session =>
        {
            added = session.AddClip(_layer, "metasia/core:Text", 0, 10);
            session.ResizeClip(added, 2, 12);
        });

        Assert.That(added, Is.Not.Null);
        Assert.That(added!.StartFrame, Is.EqualTo(2));
        Assert.That(added.EndFrame, Is.EqualTo(12));
    }

    [Test]
    public void AddClip_WithUnknownTypeId_ThrowsAndLeavesNoHistory()
    {
        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("追加", session => session.AddClip(_layer, "metasia/core:Unknown", 0, 10)));

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void AddClip_WithNonClipTypeId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("追加", session => session.AddClip(_layer, "metasia/core:Layer", 0, 10)));

        Assert.That(_layer.Objects, Is.Empty);
    }

    [Test]
    public void Methods_WhenNotOnUiThread_Throw()
    {
        var service = new EditingService(_editCommandManager, _projectState, _typeRegistry, () => false);

        Assert.Throws<InvalidOperationException>(() => service.Edit("編集", _ => { }));
        Assert.Throws<InvalidOperationException>(() => service.PreviewEdit("プレビュー", _ => { }));
        Assert.Throws<InvalidOperationException>(() => service.CancelPreview());
        Assert.Throws<InvalidOperationException>(() => service.ClearHistory());
        Assert.Throws<InvalidOperationException>(() => service.Undo());
        Assert.Throws<InvalidOperationException>(() => service.Redo());
    }

    [Test]
    public void Edit_AddThenResizeInSameEdit_UsesAddedClip()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };

        _editingService.Edit("追加してリサイズ", session =>
        {
            session.AddClip(_layer, clip);
            session.ResizeClip(clip, 5, 25);
        });

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(clip.StartFrame, Is.EqualTo(5));
        Assert.That(clip.EndFrame, Is.EqualTo(25));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(clip.StartFrame, Is.EqualTo(0));
        Assert.That(clip.EndFrame, Is.EqualTo(20));
    }

    [Test]
    public void Edit_WithNoOperations_DoesNotCreateHistoryEntry()
    {
        int executedCount = 0;
        _editCommandManager.CommandExecuted += (_, _) => executedCount++;

        _editingService.Edit("操作なし", _ => { });

        Assert.That(executedCount, Is.EqualTo(0));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void Edit_WhenCallbackThrows_RollsBackAppliedOperations()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        int executedCount = 0;
        _editCommandManager.CommandExecuted += (_, _) => executedCount++;

        Assert.Throws<InvalidOperationException>(() =>
        {
            _editingService.Edit("失敗する編集", session =>
            {
                session.AddClip(_layer, clip);
                throw new InvalidOperationException("失敗");
            });
        });

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(executedCount, Is.EqualTo(0));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void Edit_WhenOperationFailsDuringApply_RollsBackPriorOperations()
    {
        var clip = new ThrowingSplitClip("clip") { StartFrame = 0, EndFrame = 100 };
        _layer.AddClip(clip);
        int executedCount = 0;
        _editCommandManager.CommandExecuted += (_, _) => executedCount++;

        Assert.Throws<InvalidOperationException>(() =>
        {
            _editingService.Edit("分割に失敗する編集", session =>
            {
                session.ResizeClip(clip, 10, 90);
                session.SplitClips([clip], 50);
            });
        });

        Assert.That(clip.StartFrame, Is.EqualTo(0));
        Assert.That(clip.EndFrame, Is.EqualTo(100));
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(executedCount, Is.EqualTo(0));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void Edit_NestedEdit_IsMergedIntoOuterHistoryEntry()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        int executedCount = 0;
        IEditCommand? executedCommand = null;
        _editCommandManager.CommandExecuted += (_, command) =>
        {
            executedCount++;
            executedCommand = command;
        };

        _editingService.Edit("外側の編集", outer =>
        {
            outer.AddClip(_layer, clip1);
            _editingService.Edit("内側の編集", inner => inner.AddClip(_layer, clip2));
        });

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip2 }));
        Assert.That(executedCount, Is.EqualTo(1));
        Assert.That(executedCommand!.Description, Is.EqualTo("外側の編集"));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
    }

    [Test]
    public void Edit_NestedEditThrowsAndOuterCatches_InnerChangesAreRolledBack()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        var clip3 = new ClipObject("clip3") { StartFrame = 60, EndFrame = 80 };

        _editingService.Edit("外側の編集", outer =>
        {
            outer.AddClip(_layer, clip1);
            try
            {
                _editingService.Edit("内側の編集", inner =>
                {
                    inner.AddClip(_layer, clip2);
                    throw new InvalidOperationException("内側の失敗");
                });
            }
            catch (InvalidOperationException)
            {
            }
            outer.AddClip(_layer, clip3);
        });

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip3 }));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
    }

    [Test]
    public void Edit_WhenSessionIsUsedOutsideCallback_Throws()
    {
        IEditSession? capturedSession = null;
        var clip = new ClipObject("clip");

        _editingService.Edit("編集", session =>
        {
            capturedSession = session;
            session.AddClip(_layer, clip);
        });

        Assert.That(capturedSession, Is.Not.Null);
        Assert.Throws<InvalidOperationException>(() => capturedSession!.AddClip(_layer, new ClipObject("clip2")));
    }

    [Test]
    public void Edit_CancelsActivePreviewBeforeApplying()
    {
        var previewCommand = new Mock<IEditCommand>();
        _editCommandManager.PreviewExecute(previewCommand.Object);
        var clip = new ClipObject("clip");

        _editingService.Edit("編集", session => session.AddClip(_layer, clip));

        previewCommand.Verify(c => c.Undo(), Times.Once);
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
    }

    [Test]
    public void Edit_WithEmptyDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => _editingService.Edit(" ", _ => { }));
        Assert.Throws<ArgumentNullException>(() => _editingService.Edit("編集", null!));
    }

    [Test]
    public void AddClip_WithEmptyId_AssignsId()
    {
        var clip = new ClipObject();
        ClipObject? returned = null;

        _editingService.Edit("編集", session => returned = session.AddClip(_layer, clip));

        Assert.That(returned, Is.SameAs(clip));
        Assert.That(clip.Id, Is.Not.Empty);
    }

    [Test]
    public void RemoveClips_RemovesAllAndUndoRestoresOrder()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        var clip3 = new ClipObject("clip3") { StartFrame = 60, EndFrame = 80 };
        _layer.AddClip(clip1);
        _layer.AddClip(clip2);
        _layer.AddClip(clip3);

        _editingService.Edit("クリップの削除", session => session.RemoveClips([clip1, clip3]));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip2 }));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip2, clip3 }));
    }

    [Test]
    public void MoveClips_MovesToOtherLayerAndUndoRestores()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        _layer.AddClip(clip);

        _editingService.Edit("クリップの移動", session =>
        {
            session.MoveClips([new ClipMove(clip, _secondLayer, 40, 60)]);
        });

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(_secondLayer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(clip.StartFrame, Is.EqualTo(40));
        Assert.That(clip.EndFrame, Is.EqualTo(60));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_secondLayer.Objects, Is.Empty);
        Assert.That(clip.StartFrame, Is.EqualTo(0));
        Assert.That(clip.EndFrame, Is.EqualTo(20));
    }

    [Test]
    public void SplitClips_SplitsClipAndSupportsUndoRedo()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 40 };
        _layer.AddClip(clip);

        _editingService.Edit("クリップの分割", session => session.SplitClips([clip], 20));

        Assert.That(_layer.Objects, Has.Count.EqualTo(2));
        var first = _layer.Objects[0];
        var second = _layer.Objects[1];
        Assert.That(first.StartFrame, Is.EqualTo(0));
        Assert.That(first.EndFrame, Is.EqualTo(19));
        Assert.That(second.StartFrame, Is.EqualTo(20));
        Assert.That(second.EndFrame, Is.EqualTo(40));

        _editingService.Undo();
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));

        _editingService.Redo();
        Assert.That(_layer.Objects, Has.Count.EqualTo(2));
        Assert.That(_layer.Objects[0].EndFrame, Is.EqualTo(19));
        Assert.That(_layer.Objects[1].StartFrame, Is.EqualTo(20));
        Assert.That(_layer.Objects.Min(x => x.StartFrame), Is.EqualTo(0));
        Assert.That(_layer.Objects.Max(x => x.EndFrame), Is.EqualTo(40));

        _editingService.Undo();
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
    }

    [Test]
    public void AddAndRemoveTimeline_UpdatesProjectAndUndoes()
    {
        var addedTimeline = new TimelineObject("Timeline2");

        _editingService.Edit("タイムラインの追加", session => session.AddTimeline(addedTimeline));
        Assert.That(_project.Timelines, Does.Contain(addedTimeline));

        _editingService.Edit("タイムラインの削除", session => session.RemoveTimeline(addedTimeline));
        Assert.That(_project.Timelines, Does.Not.Contain(addedTimeline));

        _editingService.Undo();
        Assert.That(_project.Timelines, Does.Contain(addedTimeline));

        _editingService.Undo();
        Assert.That(_project.Timelines, Does.Not.Contain(addedTimeline));
    }

    [Test]
    public void Operations_WithClipOutsideCurrentTimeline_ThrowAndLeaveNoHistory()
    {
        var foreignClip = new ClipObject("foreign");

        Assert.Throws<ArgumentException>(() => _editingService.Edit("削除", session => session.RemoveClips([foreignClip])));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("リサイズ", session => session.ResizeClip(foreignClip, 0, 10)));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("有効化", session => session.SetClipsActive([foreignClip], false)));

        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void SplitClips_AtClipBoundary_Throws()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 40 };
        _layer.AddClip(clip);

        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("分割", session => session.SplitClips([clip], 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("分割", session => session.SplitClips([clip], 40)));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void SetString_ChangesPropertyAndUndoRedoRestore()
    {
        var clip = new TextClip { Contents = "before" };

        _editingService.Edit("テキスト変更", session => session.SetString(clip, "TextContents", "after"));

        Assert.That(clip.Contents, Is.EqualTo("after"));
        _editingService.Undo();
        Assert.That(clip.Contents, Is.EqualTo("before"));
        _editingService.Redo();
        Assert.That(clip.Contents, Is.EqualTo("after"));
    }

    [Test]
    public void SetBool_ChangesPropertyAndUndoRestores()
    {
        var effect = new FlipEffect();

        _editingService.Edit("反転", session => session.SetBool(effect, "FlipHorizontal", true));

        Assert.That(effect.FlipHorizontal, Is.True);
        _editingService.Undo();
        Assert.That(effect.FlipHorizontal, Is.False);
    }

    [Test]
    public void SetColor_ChangesPropertyAndUndoRestores()
    {
        var clip = new TextClip();
        var after = new ColorRgb8(10, 20, 30);

        _editingService.Edit("色変更", session => session.SetColor(clip, "Color", after));

        Assert.That(clip.Color.R, Is.EqualTo(10));
        Assert.That(clip.Color.G, Is.EqualTo(20));
        Assert.That(clip.Color.B, Is.EqualTo(30));
        _editingService.Undo();
        Assert.That(clip.Color.R, Is.EqualTo(255));
        Assert.That(clip.Color.G, Is.EqualTo(255));
        Assert.That(clip.Color.B, Is.EqualTo(255));
    }

    [Test]
    public void SetFont_ChangesPropertyAndUndoRestores()
    {
        var clip = new TextClip();
        var after = new MetaFontParam(clip.Font.FamilyName, isBold: true, isItalic: false);

        _editingService.Edit("フォント変更", session => session.SetFont(clip, "Font", after));

        Assert.That(clip.Font.IsBold, Is.True);
        _editingService.Undo();
        Assert.That(clip.Font.IsBold, Is.False);
    }

    [Test]
    public void SetLayerTarget_ChangesPropertyAndUndoRestores()
    {
        var clip = new CameraControlObject();
        var before = clip.TargetLayers;

        _editingService.Edit("対象レイヤー変更", session => session.SetLayerTarget(clip, "TargetLayers", new LayerTarget(2)));

        Assert.That(clip.TargetLayers.IsInfinite, Is.False);
        Assert.That(clip.TargetLayers.LayerCount, Is.EqualTo(2));
        _editingService.Undo();
        Assert.That(clip.TargetLayers.IsInfinite, Is.EqualTo(before.IsInfinite));
        Assert.That(clip.TargetLayers.LayerCount, Is.EqualTo(before.LayerCount));
    }

    [Test]
    public void SetDoubleParamValue_ChangesValueAndUndoRestores()
    {
        var param = new MetaDoubleParam(100);

        _editingService.Edit("値変更", session => session.SetDoubleParamValue(param, 50));

        Assert.That(param.Value, Is.EqualTo(50));
        _editingService.Undo();
        Assert.That(param.Value, Is.EqualTo(100));
        _editingService.Redo();
        Assert.That(param.Value, Is.EqualTo(50));
    }

    [Test]
    public void SetIntParamValue_ChangesValueAndUndoRestores()
    {
        var param = new MetaIntParam(3);

        _editingService.Edit("値変更", session => session.SetIntParamValue(param, 7));

        Assert.That(param.Value, Is.EqualTo(7));
        _editingService.Undo();
        Assert.That(param.Value, Is.EqualTo(3));
    }

    [Test]
    public void SetEnumParamIndex_ChangesIndexAndUndoRestores()
    {
        var param = new MetaEnumParam("A", "B", "C");

        _editingService.Edit("選択変更", session => session.SetEnumParamIndex(param, 2));

        Assert.That(param.SelectedIndex, Is.EqualTo(2));
        _editingService.Undo();
        Assert.That(param.SelectedIndex, Is.EqualTo(0));
    }

    [Test]
    public void SetEnumParamIndex_OutOfRange_Throws()
    {
        var param = new MetaEnumParam("A", "B");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _editingService.Edit("選択変更", session => session.SetEnumParamIndex(param, 5)));

        Assert.That(param.SelectedIndex, Is.EqualTo(0));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void SetBlendMode_ChangesValueAndUndoRestores()
    {
        var param = new BlendModeParam();

        _editingService.Edit("合成モード変更", session => session.SetBlendMode(param, BlendModeKind.Multiply));

        Assert.That(param.Value, Is.EqualTo(BlendModeKind.Multiply));
        _editingService.Undo();
        Assert.That(param.Value, Is.EqualTo(BlendModeKind.SrcOver));
    }

    [Test]
    public void SetMediaPath_ChangesPathAndUndoRestores()
    {
        var target = new MediaPath { FileName = "a.mp4", Directory = "/a" };

        _editingService.Edit("パス変更", session =>
            session.SetMediaPath(target, new MediaPath { FileName = "b.mp4", Directory = "/b" }));

        Assert.That(target.FileName, Is.EqualTo("b.mp4"));
        Assert.That(target.Directory, Is.EqualTo("/b"));
        _editingService.Undo();
        Assert.That(target.FileName, Is.EqualTo("a.mp4"));
        Assert.That(target.Directory, Is.EqualTo("/a"));
    }

    [Test]
    public void SetNumberPointValue_ChangesValueAndUndoRestores()
    {
        var param = new MetaNumberParam<double>(10);

        _editingService.Edit("値変更", session => session.SetNumberPointValue(param, param.StartPoint, 25));

        Assert.That(param.StartPoint.Value, Is.EqualTo(25));
        _editingService.Undo();
        Assert.That(param.StartPoint.Value, Is.EqualTo(10));
        _editingService.Redo();
        Assert.That(param.StartPoint.Value, Is.EqualTo(25));
    }

    [Test]
    public void MoveNumberPoint_ChangesFrameAndUndoRestores()
    {
        var param = new MetaNumberParam<double>(0) { IsMovable = true };
        var middle = new CoordPoint { Frame = 10, Value = 5 };
        param.AddPoint(middle);

        _editingService.Edit("点の移動", session => session.MoveNumberPoint(param, middle, 20));

        Assert.That(middle.Frame, Is.EqualTo(20));
        _editingService.Undo();
        Assert.That(middle.Frame, Is.EqualTo(10));
    }

    [Test]
    public void AddAndRemoveNumberPoint_ChangePointsAndUndoRestores()
    {
        var param = new MetaNumberParam<double>(0) { IsMovable = true };
        var point = new CoordPoint { Frame = 10, Value = 5 };

        _editingService.Edit("点の追加", session => session.AddNumberPoint(param, point));
        Assert.That(param.Params, Does.Contain(point));

        _editingService.Edit("点の削除", session => session.RemoveNumberPoint(param, point));
        Assert.That(param.Params, Does.Not.Contain(point));

        _editingService.Undo();
        Assert.That(param.Params, Does.Contain(point));
        _editingService.Undo();
        Assert.That(param.Params, Is.Empty);
    }

    [Test]
    public void RemoveNumberPoint_StartPoint_Throws()
    {
        var param = new MetaNumberParam<double>(0);

        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("点の削除", session => session.RemoveNumberPoint(param, param.StartPoint)));

        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void AddNumberPoint_WithExistingId_Throws()
    {
        var param = new MetaNumberParam<double>(0);
        var duplicate = new CoordPoint { Id = param.StartPoint.Id, Frame = 10, Value = 1 };

        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("点の追加", session => session.AddNumberPoint(param, duplicate)));
    }

    [Test]
    public void SetNumberPointInterpolation_ChangesLogicAndUndoRestores()
    {
        var param = new MetaNumberParam<double>(0) { IsMovable = true };
        var point = new CoordPoint { Frame = 10, Value = 5 };
        param.AddPoint(point);

        _editingService.Edit("補間変更", session => session.SetNumberPointInterpolation(param, point, new EaseInOutLogic()));

        Assert.That(point.InterpolationLogic, Is.InstanceOf<EaseInOutLogic>());
        _editingService.Undo();
        Assert.That(point.InterpolationLogic, Is.InstanceOf<LinearLogic>());
    }

    [Test]
    public void SetNumberParamMovable_ChangesFlagAndUndoRestores()
    {
        var param = new MetaNumberParam<double>(0);

        _editingService.Edit("移動有効化", session => session.SetNumberParamMovable(param, true));

        Assert.That(param.IsMovable, Is.True);
        _editingService.Undo();
        Assert.That(param.IsMovable, Is.False);
    }

    [Test]
    public void SetNumberPointValue_WithForeignPoint_Throws()
    {
        var param = new MetaNumberParam<double>(0);
        var foreignPoint = new CoordPoint { Frame = 10, Value = 5 };

        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("値変更", session => session.SetNumberPointValue(param, foreignPoint, 20)));

        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void PropertySetters_WithWrongIdentifierOrType_Throw()
    {
        var clip = new TextClip();

        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.SetString(clip, "NotExists", "x")));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.SetString(clip, "Color", "x")));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.SetBool(clip, "TextContents", true)));

        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void PropertyEditsInSameEdit_AreGroupedIntoOneUndo()
    {
        ClipObject? added = null;

        _editingService.Edit("テキストの追加と編集", session =>
        {
            added = session.AddClip(_layer, "metasia/core:Text", 0, 30);
            session.SetString(added, "TextContents", "hello");
            session.SetNumberPointValue(((TextClip)added).X, ((TextClip)added).X.StartPoint, 120);
        });

        var text = (TextClip)added!;
        Assert.That(text.Contents, Is.EqualTo("hello"));
        Assert.That(text.X.StartPoint.Value, Is.EqualTo(120));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.Empty);
        Assert.That(text.Contents, Is.EqualTo(string.Empty));
    }

    [Test]
    public void AddVisualEffect_WithTypeId_CreatesAndAddsEffect()
    {
        var text = new TextClip();
        VisualEffectBase? added = null;

        _editingService.Edit("視覚エフェクトを追加", session =>
        {
            added = session.AddVisualEffect(text, "metasia/core:FlipEffect");
        });

        Assert.That(added, Is.InstanceOf<FlipEffect>());
        Assert.That(added!.Id, Is.Not.Empty);
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { added }));

        _editingService.Undo();
        Assert.That(text.VisualEffects, Is.Empty);
    }

    [Test]
    public void AddAudioEffect_WithTypeId_CreatesAndAddsEffect()
    {
        var audio = new Metasia.Core.Objects.Clips.AudioObject();
        AudioEffectBase? added = null;

        _editingService.Edit("音声エフェクトを追加", session =>
        {
            added = session.AddAudioEffect(audio, "metasia/core:VolumeFadeEffect");
        });

        Assert.That(added, Is.InstanceOf<VolumeFadeEffect>());
        Assert.That(added!.Id, Is.Not.Empty);
        Assert.That(audio.AudioEffects, Is.EqualTo(new[] { added }));
    }

    [Test]
    public void AddEffect_WithWrongKindOrUnknownTypeId_Throws()
    {
        var text = new TextClip();

        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session => session.AddVisualEffect(text, "metasia/core:Text")));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session => session.AddVisualEffect(text, "metasia/core:Unknown")));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void VisualEffectOperations_AddMoveActivateRemoveAndUndo()
    {
        var text = new TextClip();
        var first = new FlipEffect();
        var second = new FlipEffect();

        _editingService.Edit("視覚エフェクトを追加", session =>
        {
            session.AddVisualEffect(text, first);
            session.AddVisualEffect(text, second);
        });
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { first, second }));

        _editingService.Edit("視覚エフェクトを移動", session => session.MoveVisualEffect(text, first, 1));
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { second, first }));

        _editingService.Edit("有効状態を変更", session => session.SetVisualEffectActive(text, first, false));
        Assert.That(first.IsActive, Is.False);

        _editingService.Edit("視覚エフェクトを削除", session => session.RemoveVisualEffect(text, first));
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { second }));

        _editingService.Undo();
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { second, first }));
        Assert.That(first.IsActive, Is.False);

        _editingService.Undo();
        Assert.That(first.IsActive, Is.True);
        _editingService.Undo();
        Assert.That(text.VisualEffects, Is.EqualTo(new[] { first, second }));
        _editingService.Undo();
        Assert.That(text.VisualEffects, Is.Empty);
    }

    [Test]
    public void AudioEffectOperations_AddSetActiveRemoveAndUndo()
    {
        var audio = new Metasia.Core.Objects.Clips.AudioObject();
        var effect = new Metasia.Core.Objects.AudioEffects.VolumeFadeEffect();

        _editingService.Edit("音声エフェクトを追加", session => session.AddAudioEffect(audio, effect));
        Assert.That(audio.AudioEffects, Is.EqualTo(new[] { effect }));

        _editingService.Edit("有効状態を変更", session => session.SetAudioEffectActive(audio, effect, false));
        Assert.That(effect.IsActive, Is.False);

        _editingService.Edit("音声エフェクトを削除", session => session.RemoveAudioEffect(audio, effect));
        Assert.That(audio.AudioEffects, Is.Empty);

        _editingService.Undo();
        Assert.That(audio.AudioEffects, Is.EqualTo(new[] { effect }));
        _editingService.Undo();
        Assert.That(effect.IsActive, Is.True);
    }

    [Test]
    public void EffectOperations_WithEffectNotInTarget_Throw()
    {
        var text = new TextClip();
        var effect = new FlipEffect();

        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.RemoveVisualEffect(text, effect)));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.MoveVisualEffect(text, effect, 0)));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("編集", session => session.SetVisualEffectActive(text, effect, false)));
    }

    [Test]
    public void AddLayer_AddsLayerToTimelineAndUndoRemoves()
    {
        var addedLayer = new LayerObject("Layer3", "Layer 3");

        _editingService.Edit("レイヤーの追加", session => session.AddLayer(_timeline, addedLayer));

        Assert.That(_timeline.Layers, Does.Contain(addedLayer));
        _editingService.Undo();
        Assert.That(_timeline.Layers, Does.Not.Contain(addedLayer));

        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("レイヤーの追加", session => session.AddLayer(_timeline, _layer)));
    }

    [Test]
    public void SetLayerActive_ChangesLayerAndUndoRestores()
    {
        _editingService.Edit("レイヤーの有効状態を変更", session => session.SetLayerActive(_layer, false));

        Assert.That(_layer.IsActive, Is.False);
        _editingService.Undo();
        Assert.That(_layer.IsActive, Is.True);

        var foreignLayer = new LayerObject("Foreign", "Foreign");
        Assert.Throws<ArgumentException>(() =>
            _editingService.Edit("編集", session => session.SetLayerActive(foreignLayer, false)));
    }

    [Test]
    public void SetTimelineSelectionRange_ChangesRangeAndUndoRestores()
    {
        int originalStart = _timeline.SelectionStart;
        int originalEnd = _timeline.SelectionEnd;

        _editingService.Edit("選択範囲を変更", session => session.SetTimelineSelectionRange(_timeline, 10, 50));

        Assert.That(_timeline.SelectionStart, Is.EqualTo(10));
        Assert.That(_timeline.SelectionEnd, Is.EqualTo(50));
        _editingService.Undo();
        Assert.That(_timeline.SelectionStart, Is.EqualTo(originalStart));
        Assert.That(_timeline.SelectionEnd, Is.EqualTo(originalEnd));
    }

    [Test]
    public void Events_FireForEditPreviewUndoRedo()
    {
        var clip = new TextClip { Contents = "start" };
        int editApplied = 0, previewApplied = 0, undone = 0, redone = 0;
        string? editDescription = null, previewDescription = null, undoneDescription = null, redoneDescription = null;
        _editingService.EditApplied += (_, e) => { editApplied++; editDescription = e.Description; };
        _editingService.PreviewApplied += (_, e) => { previewApplied++; previewDescription = e.Description; };
        _editingService.Undone += (_, e) => { undone++; undoneDescription = e.Description; };
        _editingService.Redone += (_, e) => { redone++; redoneDescription = e.Description; };

        _editingService.PreviewEdit("preview", session => session.SetString(clip, "TextContents", "p"));
        Assert.That(previewApplied, Is.EqualTo(1));
        Assert.That(editApplied, Is.EqualTo(0));
        Assert.That(previewDescription, Is.EqualTo("preview"));

        _editingService.Edit("edit", session => session.SetString(clip, "TextContents", "final"));
        Assert.That(editApplied, Is.EqualTo(1));
        Assert.That(editDescription, Is.EqualTo("edit"));

        _editingService.Undo();
        Assert.That(undone, Is.EqualTo(1));
        Assert.That(undoneDescription, Is.EqualTo("edit"));

        _editingService.Redo();
        Assert.That(redone, Is.EqualTo(1));
        Assert.That(redoneDescription, Is.EqualTo("edit"));
    }

    [Test]
    public void UndoneAndRedone_DescriptionsFollowHistoryOrder()
    {
        var clip = new TextClip { Contents = "start" };
        var undone = new List<string>();
        var redone = new List<string>();
        _editingService.Undone += (_, e) => undone.Add(e.Description);
        _editingService.Redone += (_, e) => redone.Add(e.Description);

        _editingService.Edit("first", session => session.SetString(clip, "TextContents", "one"));
        _editingService.Edit("second", session => session.SetString(clip, "TextContents", "two"));

        _editingService.Undo();
        _editingService.Undo();
        _editingService.Redo();
        _editingService.Redo();

        Assert.That(undone, Is.EqualTo(new[] { "second", "first" }));
        Assert.That(redone, Is.EqualTo(new[] { "first", "second" }));
    }

    [Test]
    public void Undo_WithActivePreview_CancelsPreviewAndReportsHistoryDescription()
    {
        var clip = new TextClip { Contents = "start" };
        string? undoneDescription = null;
        _editingService.Undone += (_, e) => undoneDescription = e.Description;

        _editingService.Edit("commit", session => session.SetString(clip, "TextContents", "committed"));
        _editingService.PreviewEdit("preview", session => session.SetString(clip, "TextContents", "previewed"));
        _editingService.Undo();

        Assert.That(clip.Contents, Is.EqualTo("start"));
        Assert.That(undoneDescription, Is.EqualTo("commit"));
    }

    [Test]
    public void Events_DoNotFireWithoutChanges()
    {
        int editApplied = 0, previewApplied = 0, undone = 0, redone = 0;
        _editingService.EditApplied += (_, _) => editApplied++;
        _editingService.PreviewApplied += (_, _) => previewApplied++;
        _editingService.Undone += (_, _) => undone++;
        _editingService.Redone += (_, _) => redone++;

        _editingService.Undo();
        _editingService.Redo();
        _editingService.Edit("空", _ => { });
        _editingService.PreviewEdit("空", _ => { });

        Assert.That(editApplied, Is.EqualTo(0));
        Assert.That(previewApplied, Is.EqualTo(0));
        Assert.That(undone, Is.EqualTo(0));
        Assert.That(redone, Is.EqualTo(0));
    }

    [Test]
    public void ClearHistory_ClearsUndoAndRedo()
    {
        var clip = new TextClip { Contents = "before" };
        _editingService.Edit("編集", session => session.SetString(clip, "TextContents", "after"));
        _editingService.Undo();

        _editingService.ClearHistory();

        Assert.That(_editingService.CanUndo, Is.False);
        Assert.That(_editingService.CanRedo, Is.False);
    }

    [Test]
    public void PreviewEdit_WhenCallbackThrows_RollsBackAppliedOperations()
    {
        var clip = new TextClip { Contents = "before" };

        Assert.Throws<InvalidOperationException>(() =>
        {
            _editingService.PreviewEdit("preview", session =>
            {
                session.SetString(clip, "TextContents", "changed");
                throw new InvalidOperationException("失敗");
            });
        });

        Assert.That(clip.Contents, Is.EqualTo("before"));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void Operations_CalledInsideEditCallback_ThrowAndOuterEditRollsBack()
    {
        var clip = new TextClip { Contents = "before" };

        Assert.Throws<InvalidOperationException>(() =>
        {
            _editingService.Edit("outer", session =>
            {
                session.SetString(clip, "TextContents", "outer");
                _editingService.PreviewEdit("preview", inner => inner.SetString(clip, "TextContents", "inner"));
            });
        });
        Assert.That(clip.Contents, Is.EqualTo("before"));
        Assert.That(_editingService.CanUndo, Is.False);

        Action[] actions =
        [
            () => _editingService.Edit("outer", _ => _editingService.CancelPreview()),
            () => _editingService.Edit("outer", _ => _editingService.Undo()),
            () => _editingService.Edit("outer", _ => _editingService.Redo()),
            () => _editingService.Edit("outer", _ => _editingService.ClearHistory()),
        ];
        foreach (var action in actions)
        {
            Assert.Throws<InvalidOperationException>(() => action());
        }
        Assert.That(clip.Contents, Is.EqualTo("before"));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void ClearHistory_WhilePreviewActive_RestoresModelBeforeClearing()
    {
        var clip = new TextClip { Contents = "before" };
        _editingService.PreviewEdit("preview", session => session.SetString(clip, "TextContents", "preview"));
        Assert.That(clip.Contents, Is.EqualTo("preview"));

        _editingService.ClearHistory();

        Assert.That(clip.Contents, Is.EqualTo("before"));
        Assert.That(_editingService.CanUndo, Is.False);
        Assert.That(_editingService.CanRedo, Is.False);
    }

    [Test]
    public void AddClip_WithClipAlreadyInTimeline_Throws()
    {
        var clip = new ClipObject("clip");
        _layer.AddClip(clip);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session => session.AddClip(_layer, clip)));
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_editingService.CanUndo, Is.False);

        var otherClip = new ClipObject("other");
        _secondLayer.AddClip(otherClip);
        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session => session.AddClip(_layer, otherClip)));
        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_secondLayer.Objects, Is.EqualTo(new[] { otherClip }));
    }

    [Test]
    public void MoveClips_WithDuplicateOrInvalidRange_Throws()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        _layer.AddClip(clip);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("移動", session => session.MoveClips([
            new ClipMove(clip, _secondLayer, 10, 20),
            new ClipMove(clip, _secondLayer, 30, 40)])));
        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("移動", session => session.MoveClips([
            new ClipMove(clip, _secondLayer, -1, 20)])));
        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("移動", session => session.MoveClips([
            new ClipMove(clip, _secondLayer, 20, 10)])));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_secondLayer.Objects, Is.Empty);
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void SetString_WithNullProperty_RestoresNullOnUndo()
    {
        var layer = new LayerObject("nullable-layer", null!);

        _editingService.Edit("変更", session => session.SetString(layer, "LayerName", "value"));
        Assert.That(layer.Name, Is.EqualTo("value"));

        _editingService.Undo();
        Assert.That(layer.Name, Is.Null);
    }

    [Test]
    public void PreviewEdit_AppliesWithoutHistoryAndCancelPreviewRestores()
    {
        var clip = new TextClip { Contents = "before" };
        int previewEvents = 0;
        int executedEvents = 0;
        _editCommandManager.CommandPreviewExecuted += (_, _) => previewEvents++;
        _editCommandManager.CommandExecuted += (_, _) => executedEvents++;

        _editingService.PreviewEdit("プレビュー", session => session.SetString(clip, "TextContents", "preview"));

        Assert.That(clip.Contents, Is.EqualTo("preview"));
        Assert.That(_editingService.CanUndo, Is.False);
        Assert.That(previewEvents, Is.EqualTo(1));
        Assert.That(executedEvents, Is.EqualTo(0));

        _editingService.CancelPreview();

        Assert.That(clip.Contents, Is.EqualTo("before"));
    }

    [Test]
    public void PreviewEdit_ReplacesPreviousPreview()
    {
        var clip = new TextClip { Contents = "before" };

        _editingService.PreviewEdit("preview1", session => session.SetString(clip, "TextContents", "one"));
        _editingService.PreviewEdit("preview2", session => session.SetString(clip, "TextContents", "two"));

        Assert.That(clip.Contents, Is.EqualTo("two"));

        _editingService.CancelPreview();

        Assert.That(clip.Contents, Is.EqualTo("before"));
    }

    [Test]
    public void PreviewEdit_ThenEdit_UndoReturnsToStateBeforePreview()
    {
        var clip = new TextClip { Contents = "before" };

        _editingService.PreviewEdit("preview", session => session.SetString(clip, "TextContents", "preview"));
        _editingService.Edit("確定", session => session.SetString(clip, "TextContents", "final"));

        Assert.That(clip.Contents, Is.EqualTo("final"));
        Assert.That(_editingService.CanUndo, Is.True);

        _editingService.Undo();

        Assert.That(clip.Contents, Is.EqualTo("before"));
    }

    [Test]
    public void AddClip_OverlappingExistingClip_ThrowsAndLeavesNoHistory()
    {
        var existing = new ClipObject("existing") { StartFrame = 10, EndFrame = 20 };
        _layer.AddClip(existing);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session =>
            session.AddClip(_layer, new ClipObject("added") { StartFrame = 20, EndFrame = 30 })));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session =>
            session.AddClip(_layer, "metasia/core:Text", 0, 10)));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { existing }));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void AddClip_DifferentInstanceWithSameId_ThrowsAndLeavesNoHistory()
    {
        var existing = new ClipObject("shared") { StartFrame = 10, EndFrame = 20 };
        _layer.AddClip(existing);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session =>
            session.AddClip(_layer, new ClipObject("shared") { StartFrame = 30, EndFrame = 40 })));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { existing }));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void AddClip_SameIdOnAnotherLayer_ThrowsAndLeavesNoHistory()
    {
        var existing = new ClipObject("shared") { StartFrame = 10, EndFrame = 20 };
        _layer.AddClip(existing);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("追加", session =>
            session.AddClip(_secondLayer, new ClipObject("shared") { StartFrame = 30, EndFrame = 40 })));

        Assert.That(_secondLayer.Objects, Is.Empty);
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void AddClip_AdjacentToExistingClip_IsAllowed()
    {
        var existing = new ClipObject("existing") { StartFrame = 10, EndFrame = 20 };
        _layer.AddClip(existing);

        var added = new ClipObject("added") { StartFrame = 21, EndFrame = 30 };

        _editingService.Edit("追加", session => session.AddClip(_layer, added));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { existing, added }));
    }

    [Test]
    public void MoveClips_OverlappingTarget_ThrowsAndLeavesNoHistory()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        var other = new ClipObject("other") { StartFrame = 40, EndFrame = 60 };
        _layer.AddClip(clip);
        _secondLayer.AddClip(other);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("移動", session =>
            session.MoveClips([new ClipMove(clip, _secondLayer, 50, 70)])));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_secondLayer.Objects, Is.EqualTo(new[] { other }));
        Assert.That(clip.StartFrame, Is.EqualTo(0));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void MoveClips_TwoClipsToSameRange_Throws()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        _layer.AddClip(clip1);
        _layer.AddClip(clip2);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("移動", session =>
            session.MoveClips([
                new ClipMove(clip1, _layer, 100, 120),
                new ClipMove(clip2, _layer, 110, 130)])));

        Assert.That(clip1.StartFrame, Is.EqualTo(0));
        Assert.That(clip2.StartFrame, Is.EqualTo(30));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void MoveClips_SwappingTwoClipsInSameLayer_IsAllowed()
    {
        var clip1 = new ClipObject("clip1") { StartFrame = 0, EndFrame = 20 };
        var clip2 = new ClipObject("clip2") { StartFrame = 30, EndFrame = 50 };
        _layer.AddClip(clip1);
        _layer.AddClip(clip2);

        _editingService.Edit("移動", session =>
            session.MoveClips([
                new ClipMove(clip1, _layer, 30, 50),
                new ClipMove(clip2, _layer, 0, 20)]));

        Assert.That(clip1.StartFrame, Is.EqualTo(30));
        Assert.That(clip2.StartFrame, Is.EqualTo(0));

        _editingService.Undo();
        Assert.That(clip1.StartFrame, Is.EqualTo(0));
        Assert.That(clip2.StartFrame, Is.EqualTo(30));
    }

    [Test]
    public void ResizeClip_OverlappingOtherClip_ThrowsAndKeepsModel()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        var other = new ClipObject("other") { StartFrame = 30, EndFrame = 50 };
        _layer.AddClip(clip);
        _layer.AddClip(other);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("リサイズ", session =>
            session.ResizeClip(clip, 0, 30)));

        Assert.That(clip.EndFrame, Is.EqualTo(20));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void ResizeClip_ToOneFrame_IsAllowed()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        _layer.AddClip(clip);

        _editingService.Edit("リサイズ", session => session.ResizeClip(clip, 10, 10));

        Assert.That(clip.StartFrame, Is.EqualTo(10));
        Assert.That(clip.EndFrame, Is.EqualTo(10));
    }

    [Test]
    public void RollEditClips_ValidChange_IsOneUndoAndRedoRestores()
    {
        var clipA = new ClipObject("clipA") { StartFrame = 0, EndFrame = 49 };
        var clipB = new ClipObject("clipB") { StartFrame = 50, EndFrame = 99 };
        _layer.AddClip(clipA);
        _layer.AddClip(clipB);

        _editingService.Edit("ロールエディット", session =>
            session.RollEditClips(clipA, 0, 59, clipB, 60, 99));

        Assert.That(clipA.EndFrame, Is.EqualTo(59));
        Assert.That(clipB.StartFrame, Is.EqualTo(60));
        Assert.That(_editCommandManager.CanUndo, Is.True);

        _editingService.Undo();
        Assert.That(clipA.EndFrame, Is.EqualTo(49));
        Assert.That(clipB.StartFrame, Is.EqualTo(50));

        _editingService.Redo();
        Assert.That(clipA.EndFrame, Is.EqualTo(59));
        Assert.That(clipB.StartFrame, Is.EqualTo(60));
    }

    [Test]
    public void RollEditClips_OverlappingOrInvalid_Throws()
    {
        var clipA = new ClipObject("clipA") { StartFrame = 0, EndFrame = 49 };
        var clipB = new ClipObject("clipB") { StartFrame = 50, EndFrame = 99 };
        _layer.AddClip(clipA);
        _layer.AddClip(clipB);

        Assert.Throws<ArgumentException>(() => _editingService.Edit("ロール", session =>
            session.RollEditClips(clipA, 0, 60, clipB, 60, 99)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("ロール", session =>
            session.RollEditClips(clipA, -1, 49, clipB, 50, 99)));
        Assert.Throws<ArgumentException>(() => _editingService.Edit("ロール", session =>
            session.RollEditClips(clipA, 0, 49, clipA, 50, 99)));

        Assert.That(clipA.EndFrame, Is.EqualTo(49));
        Assert.That(clipB.StartFrame, Is.EqualTo(50));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void RemoveTimeline_RootTimeline_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => _editingService.Edit("タイムラインを削除", session =>
            session.RemoveTimeline(_timeline)));

        Assert.That(_project.Timelines, Does.Contain(_timeline));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void UndoAndRedo_DoNotRevalidateOverlap()
    {
        var clipA = new ClipObject("clipA") { StartFrame = 0, EndFrame = 20 };
        var clipB = new ClipObject("clipB") { StartFrame = 40, EndFrame = 60 };
        _layer.AddClip(clipA);
        _layer.AddClip(clipB);

        _editingService.Edit("リサイズ", session => session.ResizeClip(clipB, 30, 60));

        // 編集の外で別の変更により重なりが生じた後でも、履歴のUndoとRedoは検証し直さない
        clipA.EndFrame = 45;

        _editingService.Undo();
        Assert.That(clipB.StartFrame, Is.EqualTo(40));

        _editingService.Redo();
        Assert.That(clipB.StartFrame, Is.EqualTo(30));
    }

    [Test]
    public void SplitClips_WhenSecondClipFails_RollsBackFirstSplit()
    {
        var first = new ClipObject("first") { StartFrame = 0, EndFrame = 40 };
        var throwing = new ThrowingSplitClip("throwing") { StartFrame = 0, EndFrame = 40 };
        _layer.AddClip(first);
        _layer.AddClip(throwing);

        Assert.Throws<InvalidOperationException>(() => _editingService.Edit("分割", session =>
            session.SplitClips([first, throwing], 20)));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { first, throwing }));
        Assert.That(_editingService.CanUndo, Is.False);
    }

    [Test]
    public void TransactionEditCommand_WhenRedoFailsMidway_UndoesCompletedCommands()
    {
        var first = new RecordingCommand("first");
        var second = new RecordingCommand("second");
        var transaction = new TransactionEditCommand([first, second], "まとめ");
        transaction.Execute();

        second.ThrowOnExecute = true;

        Assert.Throws<InvalidOperationException>(() => transaction.Execute());

        Assert.That(first.Applied, Is.False);
        Assert.That(second.Applied, Is.False);
    }

    [Test]
    public void TransactionEditCommand_WhenUndoFailsMidway_ReexecutesUndoneCommands()
    {
        var first = new RecordingCommand("first");
        var second = new RecordingCommand("second");
        var third = new RecordingCommand("third");
        var transaction = new TransactionEditCommand([first, second, third], "まとめ");
        first.Execute();
        second.Execute();
        third.Execute();
        transaction.Execute();

        second.ThrowOnUndo = true;

        Assert.Throws<InvalidOperationException>(() => transaction.Undo());

        // thirdはUndo済みのため再実行して戻す。firstはまだUndoされていない
        Assert.That(first.Applied, Is.True);
        Assert.That(second.Applied, Is.True);
        Assert.That(third.Applied, Is.True);
    }

    private sealed class RecordingCommand : IEditCommand
    {
        private readonly string _name;

        public RecordingCommand(string name)
        {
            _name = name;
        }

        public string Description => _name;

        public bool Applied { get; private set; }

        public bool ThrowOnExecute { get; set; }

        public bool ThrowOnUndo { get; set; }

        public void Execute()
        {
            if (ThrowOnExecute)
            {
                throw new InvalidOperationException("execute失敗:" + _name);
            }
            Applied = true;
        }

        public void Undo()
        {
            if (ThrowOnUndo)
            {
                throw new InvalidOperationException("undo失敗:" + _name);
            }
            Applied = false;
        }
    }

    private MetasiaEditorProject CreateProject(string rootTimelineId)
    {
        return new MetasiaEditorProject(
            new DirectoryEntity(_tempDirectory),
            new MetasiaProjectFile
            {
                RootTimelineId = rootTimelineId,
                Framerate = 24,
                Resolution = new VideoResolution { Width = 1280, Height = 720 },
                AudioSamplingRate = 48000,
                AudioChannels = 2,
                AudioChannelLayout = "Stereo"
            });
    }

    private sealed class ThrowingSplitClip : ClipObject
    {
        public ThrowingSplitClip(string id) : base(id)
        {
        }

        public override (ClipObject firstClip, ClipObject secondClip) SplitAtFrame(int splitFrame, SplitContext? context = null)
        {
            throw new InvalidOperationException("分割に失敗しました。");
        }
    }
}

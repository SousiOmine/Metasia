using System.IO;
using System.Threading.Tasks;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.EditCommands;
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
        _timeline.Layers.Add(_layer);
        _timeline.Layers.Add(_secondLayer);
        _project = CreateProject(_timeline.Id);
        _project.Timelines.Add(_timeline);
        _projectState.LoadProjectAsync(_project).GetAwaiter().GetResult();
        _typeRegistry = new TypeRegistry();
        _typeRegistry.Register("metasia/core", "Text", typeof(TextClip));
        _typeRegistry.Register("metasia/core", "Layer", typeof(LayerObject));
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
        _layer.Objects.Add(clip);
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
        var clip1 = new ClipObject("clip1");
        var clip2 = new ClipObject("clip2");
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
        var clip1 = new ClipObject("clip1");
        var clip2 = new ClipObject("clip2");
        var clip3 = new ClipObject("clip3");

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
        var clip1 = new ClipObject("clip1");
        var clip2 = new ClipObject("clip2");
        var clip3 = new ClipObject("clip3");
        _layer.Objects.Add(clip1);
        _layer.Objects.Add(clip2);
        _layer.Objects.Add(clip3);

        _editingService.Edit("クリップの削除", session => session.RemoveClips([clip1, clip3]));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip2 }));

        _editingService.Undo();

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip1, clip2, clip3 }));
    }

    [Test]
    public void MoveClips_MovesToOtherLayerAndUndoRestores()
    {
        var clip = new ClipObject("clip") { StartFrame = 0, EndFrame = 20 };
        _layer.Objects.Add(clip);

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
        _layer.Objects.Add(clip);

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
        _layer.Objects.Add(clip);

        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("分割", session => session.SplitClips([clip], 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _editingService.Edit("分割", session => session.SplitClips([clip], 40)));

        Assert.That(_layer.Objects, Is.EqualTo(new[] { clip }));
        Assert.That(_editingService.CanUndo, Is.False);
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

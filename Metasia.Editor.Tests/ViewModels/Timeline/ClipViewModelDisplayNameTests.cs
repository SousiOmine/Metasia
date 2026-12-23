using Avalonia.Media;
using Metasia.Core.Attributes;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.ViewModels;
using Metasia.Editor.ViewModels.Timeline;
using Moq;
using SkiaSharp;

namespace Metasia.Editor.Tests.ViewModels.Timeline;

[TestFixture]
public class ClipViewModelDisplayNameTests
{
    [Test]
    public void DisplayName_TextClipWithContents_ShowsContents()
    {
        var clip = new Text { Contents = "字幕テキスト" };
        var clipViewModel = CreateClipViewModel(clip, out _);

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("字幕テキスト"));
    }

    [Test]
    public void DisplayName_ChangesWhenContentsEditedAndRevertsOnUndo()
    {
        var clip = new Text { Contents = "最初のテキスト" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);

        editingService.Edit("文字列プロパティを変更", session => session.SetString(clip, "TextContents", "変更後のテキスト"));

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("変更後のテキスト"));

        editingService.Undo();

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("最初のテキスト"));
    }

    [Test]
    public void DisplayName_UpdatesDuringPreview()
    {
        var clip = new Text { Contents = "最初のテキスト" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);

        editingService.PreviewEdit("文字列プロパティを変更", session => session.SetString(clip, "TextContents", "プレビュー中のテキスト"));

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("プレビュー中のテキスト"));
    }

    [Test]
    public void DisplayName_UpdatesOnRedo()
    {
        var clip = new Text { Contents = "最初のテキスト" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);

        editingService.Edit("文字列プロパティを変更", session => session.SetString(clip, "TextContents", "変更後のテキスト"));
        editingService.Undo();
        editingService.Redo();

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("変更後のテキスト"));
    }

    [Test]
    public void DisplayName_NotifiesPropertyChangedWhenContentsEdited()
    {
        var clip = new Text { Contents = "最初のテキスト" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);
        var changedProperties = new List<string?>();
        clipViewModel.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

        editingService.Edit("文字列プロパティを変更", session => session.SetString(clip, "TextContents", "変更後のテキスト"));

        Assert.That(changedProperties, Does.Contain(nameof(ClipViewModel.DisplayName)));
    }

    [Test]
    public void DisplayName_CustomClipOverride_ShowsReturnedTextAndUpdatesWhenEdited()
    {
        var clip = new CustomDisplayClip { DisplayText = "初期の表示" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("初期の表示"));

        editingService.Edit("文字列プロパティを変更", session => session.SetString(clip, "DisplayText", "更新後の表示"));

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("更新後の表示"));

        editingService.Undo();

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("初期の表示"));
    }

    [Test]
    public void DisplayName_WhenContentsCleared_ShowsClipTypeName()
    {
        var clip = new Text { Contents = "最初のテキスト" };
        var clipViewModel = CreateClipViewModel(clip, out var editingService);

        editingService.Edit("文字列プロパティを変更", session => session.SetString(clip, "TextContents", ""));

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("テキスト"));
    }

    [Test]
    public void DisplayName_UpdatesWhenClipNotifiesTimelineDisplayTextChanged()
    {
        var clip = new CustomDisplayClip { DisplayText = "初期の表示" };
        var clipViewModel = CreateClipViewModel(clip, out _);
        var changedProperties = new List<string?>();
        clipViewModel.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

        clip.UpdateDisplayText("内部状態の変更");

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("内部状態の変更"));
        Assert.That(changedProperties, Does.Contain(nameof(ClipViewModel.DisplayName)));
    }

    [Test]
    public void DisplayName_UpdatesWhenTextContentsChangedDirectly()
    {
        var clip = new Text { Contents = "初期の表示" };
        var clipViewModel = CreateClipViewModel(clip, out _);

        clip.Contents = "直接変更した表示";

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("直接変更した表示"));
    }

    [Test]
    public void DisplayName_FallsBackToTypeNameWhenNotifiedDisplayTextBecomesEmpty()
    {
        var clip = new CustomDisplayClip { DisplayText = "初期の表示" };
        var clipViewModel = CreateClipViewModel(clip, out _);

        clip.UpdateDisplayText("");

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("Custom Display Clip"));
    }

    [Test]
    public void DisplayName_DoesNotUpdateAfterDispose()
    {
        var clip = new CustomDisplayClip { DisplayText = "初期の表示" };
        var clipViewModel = CreateClipViewModel(clip, out _);

        clipViewModel.Dispose();
        clip.UpdateDisplayText("破棄後の変更");

        Assert.That(clipViewModel.DisplayName, Is.EqualTo("初期の表示"));
    }

    private static ClipViewModel CreateClipViewModel(ClipObject clip, out EditingService editingService)
    {
        var timeline = new TimelineObject();
        var timelineViewState = new TestTimelineViewState { Frame_Per_DIP = 2 };

        var projectStateMock = new Mock<IProjectState>();
        projectStateMock.SetupGet(x => x.CurrentTimeline).Returns(timeline);
        projectStateMock.SetupGet(x => x.CurrentProjectInfo).Returns(new ProjectInfo(60, new SKSize(1920, 1080), 48000, 2));

        var selectionStateMock = new Mock<ISelectionState>();
        selectionStateMock.SetupGet(x => x.SelectedClips).Returns(Array.Empty<ClipObject>());

        var playbackStateMock = new Mock<IPlaybackState>();
        playbackStateMock.SetupGet(x => x.CurrentFrame).Returns(0);
        playbackStateMock.SetupGet(x => x.IsPlaying).Returns(false);
        playbackStateMock.SetupGet(x => x.SamplingRate).Returns(48000);
        playbackStateMock.SetupGet(x => x.AudioChannels).Returns(2);

        var layerButtonFactoryMock = new Mock<ILayerButtonViewModelFactory>();
        var layerCanvasFactoryMock = new Mock<ILayerCanvasViewModelFactory>();
        var clipboardServiceMock = new Mock<IClipboardService>();
        var clipColorProviderMock = new Mock<IClipColorProvider>();
        clipColorProviderMock.Setup(x => x.GetBrush(It.IsAny<ClipObject>())).Returns(Brushes.Blue);
        var fileDialogServiceMock = new Mock<IFileDialogService>();

        var editCommandManager = new EditCommandManager(projectStateMock.Object);
        editingService = new EditingService(editCommandManager, projectStateMock.Object, new Metasia.Core.Xml.TypeRegistry(), () => true);

        var timelineViewModel = new TimelineViewModel(
            timeline,
            layerButtonFactoryMock.Object,
            layerCanvasFactoryMock.Object,
            selectionStateMock.Object,
            playbackStateMock.Object,
            projectStateMock.Object,
            editingService,
            timelineViewState,
            clipboardServiceMock.Object);

        return new ClipViewModel(
            clip,
            timelineViewModel,
            editingService,
            timelineViewState,
            clipColorProviderMock.Object,
            selectionStateMock.Object,
            projectStateMock.Object,
            fileDialogServiceMock.Object);
    }

    private sealed class CustomDisplayClip : ClipObject
    {
        private string _displayText = string.Empty;

        [EditableProperty("DisplayText")]
        public string DisplayText
        {
            get => _displayText;
            set => _displayText = value;
        }

        public void UpdateDisplayText(string value)
        {
            _displayText = value;
            NotifyTimelineDisplayTextChanged();
        }

        public override string? GetTimelineDisplayText()
        {
            return string.IsNullOrWhiteSpace(DisplayText) ? null : DisplayText;
        }
    }

    private sealed class TestTimelineViewState : ITimelineViewState
    {
        public double Frame_Per_DIP
        {
            get => _framePerDip;
            set
            {
                if (_framePerDip == value) return;
                _framePerDip = value;
                Frame_Per_DIP_Changed?.Invoke(this, new FramePerDipChangedEventArgs(_framePerDip));
            }
        }

        public event EventHandler<FramePerDipChangedEventArgs>? Frame_Per_DIP_Changed;

        public int HorizontalScrollPosition
        {
            get => _horizontalScrollPosition;
            set
            {
                if (_horizontalScrollPosition == value) return;
                _horizontalScrollPosition = value;
                HorizontalScrollPosition_Changed?.Invoke(this, new HorizontalScrollPositionChangedEventArgs(_horizontalScrollPosition));
            }
        }

        public event EventHandler<HorizontalScrollPositionChangedEventArgs>? HorizontalScrollPosition_Changed;

        public int LastPreviewFrame
        {
            get => _lastPreviewFrame;
            set
            {
                if (_lastPreviewFrame == value) return;
                _lastPreviewFrame = value;
                LastPreviewFrame_Changed?.Invoke(this, new LastPreviewFrameChangedEventArgs(_lastPreviewFrame));
            }
        }

        public event EventHandler<LastPreviewFrameChangedEventArgs>? LastPreviewFrame_Changed;

        public void Dispose()
        {
        }

        private double _framePerDip;
        private int _horizontalScrollPosition;
        private int _lastPreviewFrame;
    }
}

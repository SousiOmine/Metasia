using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.Parameters;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Models.Timeline.Preview;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Services;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.Views.Dialogs;
using ReactiveUI;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Metasia.Editor.ViewModels.Timeline
{
    public class ClipViewModel : ViewModelBase
    {
        public sealed record MidpointDragTarget(
            MetaNumberParam<double> TargetParam,
            Metasia.Core.Coordinate.CoordPoint TargetCoordPoint,
            int BeforeFrame);

        public ObservableCollection<ClipMidpointMarkerViewModel> MidpointMarkers { get; } = new();

        public ClipObject TargetObject
        {
            get;
            set;
        }

        public bool IsSelecting
        {
            get => isSelecting;
            set => this.RaiseAndSetIfChanged(ref isSelecting, value);
        }
        public double Width
        {
            get => width;
            set => this.RaiseAndSetIfChanged(ref width, value);
        }

        public double Frame_Per_DIP
        {
            get => _frame_per_DIP;
            private set
            {
                this.RaiseAndSetIfChanged(ref _frame_per_DIP, value);
                RecalculateSize();
            }
        }

        public double StartFrame
        {
            get => startFrame;
            set => this.RaiseAndSetIfChanged(ref startFrame, value);
        }

        private double width;
        private double _frame_per_DIP;
        private double startFrame;
        private bool isSelecting;

        /// <summary>
        /// ドラッグ中かどうかを示すフラグ
        /// </summary>
        private bool _isDragging = false;

        /// <summary>
        /// ドラッグされているのが始端か終端かを示す
        /// </summary>
        private string _dragHandleName = string.Empty;  // "StartHandle" または "EndHandle"

        /// <summary>
        /// ドラッグ開始時のポインタ位置
        /// </summary>
        private double _dragStartX = 0;

        private int _originalStartFrame;
        private int _originalEndFrame;

        /// <summary>
        /// ロールエディット時の隣接クリップ（null なら通常リサイズ）
        /// </summary>
        private ClipObject? _adjacentClip;
        private int _adjacentOriginalStartFrame;
        private int _adjacentOriginalEndFrame;

        private TimelineViewModel parentTimeline;
        private readonly IEditCommandManager editCommandManager;
        private readonly ITimelineViewState _timelineViewState;
        private readonly IClipColorProvider _clipColorProvider;
        private readonly ISelectionState _selectionState;
        private readonly IProjectState _projectState;
        private readonly IFileDialogService _fileDialogService;
        private readonly ILogger<ClipViewModel> _logger;
        public IClipPreviewViewModel? Preview { get; }
        public ICommand RemoveClipCommand { get; }
        public ICommand SplitClipCommand { get; }
        public ICommand ExportTemplateCommand { get; }
        public ICommand CopyCommand { get; }
        public ICommand CutCommand { get; }
        public ICommand PasteCommand { get; }
        public ICommand ChangeLengthCommand { get; }

        public IBrush ClipColor => _clipColorProvider.GetBrush(TargetObject);

        public string DisplayName => DisplayTextResolver.ResolveClipDisplayName(TargetObject.GetType());

        public ClipViewModel(
            ClipObject targetObject,
            TimelineViewModel parentTimeline,
            IEditCommandManager editCommandManager,
            ITimelineViewState timelineViewState,
            IClipColorProvider clipColorProvider,
            ISelectionState selectionState,
            IProjectState projectState,
            IFileDialogService fileDialogService,
            ILogger<ClipViewModel>? logger = null,
            IClipPreviewViewModel? preview = null)
        {
            TargetObject = targetObject;
            this.parentTimeline = parentTimeline;
            IsSelecting = false;
            this.editCommandManager = editCommandManager;
            this._timelineViewState = timelineViewState;
            this._clipColorProvider = clipColorProvider;
            this._selectionState = selectionState;
            this._projectState = projectState;
            this._fileDialogService = fileDialogService;
            _logger = logger ?? NullLogger<ClipViewModel>.Instance;
            Preview = preview;
            RemoveClipCommand = ReactiveCommand.Create(() => parentTimeline.ClipRemove(TargetObject));

            SplitClipCommand = ReactiveCommand.Create(() => parentTimeline.SplitSelectedClips());

            ExportTemplateCommand = ReactiveCommand.CreateFromTask(ExportTemplateAsync);

            CopyCommand = ReactiveCommand.Create(() => parentTimeline.CopySelectedClips());
            CutCommand = ReactiveCommand.Create(() => parentTimeline.CutSelectedClips());
            PasteCommand = ReactiveCommand.Create(() => parentTimeline.PasteClips());
            ChangeLengthCommand = ReactiveCommand.CreateFromTask(ChangeLengthAsync);

            _timelineViewState.Frame_Per_DIP_Changed += OnFramePerDipChanged;
            Frame_Per_DIP = _timelineViewState.Frame_Per_DIP;

            editCommandManager.CommandExecuted += OnTimelineStructureOrPreviewChanged;
            editCommandManager.CommandPreviewExecuted += OnTimelineStructureOrPreviewChanged;
            editCommandManager.CommandUndone += OnTimelineStructureOrPreviewChanged;
            editCommandManager.CommandRedone += OnTimelineStructureOrPreviewChanged;
            _projectState.TimelineChanged += RefreshMidpointMarkers;
        }

        private async Task ChangeLengthAsync()
        {
            int framerate = _projectState.CurrentProjectInfo?.Framerate ?? 60;
            int currentLengthFrames = TargetObject.EndFrame - TargetObject.StartFrame + 1;

            var dialogVm = new ChangeClipLengthViewModel(currentLengthFrames, framerate);
            var dialog = new ChangeClipLengthDialog
            {
                DataContext = dialogVm,
            };

            if (App.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                && desktop.MainWindow is Window owner)
            {
                var result = await dialog.ShowDialog<bool>(owner);
                if (result)
                {
                    int newLengthFrames = dialogVm.GetNewLengthFrames();
                    int newEndFrame = TargetObject.StartFrame + newLengthFrames - 1;

                    var ownerLayer = ClipInteractor.FindOwnerLayer(parentTimeline.Timeline, TargetObject);
                    if (ownerLayer is not null)
                    {
                        int clampedEndFrame = newEndFrame;
                        foreach (var other in ownerLayer.Objects)
                        {
                            if (other.Id == TargetObject.Id) continue;
                            if (other.StartFrame > TargetObject.StartFrame && other.StartFrame <= newEndFrame)
                            {
                                clampedEndFrame = Math.Min(clampedEndFrame, other.StartFrame - 1);
                            }
                        }
                        newEndFrame = clampedEndFrame;
                    }

                    if (newEndFrame > TargetObject.EndFrame || newEndFrame < TargetObject.EndFrame)
                    {
                        var command = new ClipResizeCommand(
                            TargetObject,
                            TargetObject.StartFrame, TargetObject.StartFrame,
                            TargetObject.EndFrame, newEndFrame);
                        editCommandManager.Execute(command);
                        RecalculateSize();
                    }
                }
            }
        }

        private async Task ExportTemplateAsync()
        {
            var selectedClips = _selectionState.SelectedClips;
            if (selectedClips.Count == 0) return;

            if (_projectState.CurrentTimeline == null) return;

            var file = await _fileDialogService.SaveFileDialogAsync(
                "テンプレートを保存",
                new[] { "mtmp" },
                "mtmp");

            if (file == null) return;

            string filePath = file.Path.LocalPath;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                _logger.LogWarning("テンプレートの保存先が指定されていません。");
                return;
            }

            try
            {
                var template = Core.Xml.ClipTemplateSerializer.CreateFromClips(selectedClips, _projectState.CurrentTimeline);
                Core.Xml.ClipTemplateSerializer.SaveToFile(template, filePath);
            }
            catch (System.IO.IOException ex)
            {
                _logger.LogError(ex, "クリップテンプレートを保存できませんでした: {FilePath}", filePath);
            }
            catch (System.UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "クリップテンプレートの保存が拒否されました: {FilePath}", filePath);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "クリップテンプレートを保存できませんでした: {FilePath}", filePath);
            }
        }

        /// <summary>
        /// クリップのサイズを再計算する
        /// </summary>
        public void RecalculateSize()
        {
            Width = (TargetObject.EndFrame - TargetObject.StartFrame + 1) * _timelineViewState.Frame_Per_DIP;
            StartFrame = TargetObject.StartFrame * _timelineViewState.Frame_Per_DIP;
            Preview?.OnClipChanged();
            RefreshMidpointMarkers();
        }

        public void ClipClick(bool isMultiSelect, int targetFrame = -1)
        {
            // まず通常の選択処理を実行
            parentTimeline.ClipSelect(TargetObject, isMultiSelect);

            if (targetFrame >= 0)
            {
                // 次にプレビュー位置を移動
                parentTimeline.SeekFrame(targetFrame);
            }
        }

        public void SelectOnly()
        {
            parentTimeline.ClipSelect(TargetObject, false);
        }

        public void RefreshMidpointMarkers()
        {
            Preview?.OnClipChanged();

            var desiredMarkers = TimelineInteractor
                .EnumerateEditableMetaNumberParams(TargetObject)
                .SelectMany(info => info.PropertyValue.Params.Select(coordPoint => new
                {
                    MarkerId = $"{info.Owner.GetType().FullName}:{info.PropertyIdentifier}:{coordPoint.Id}",
                    TargetParam = info.PropertyValue,
                    TargetCoordPoint = coordPoint
                }))
                .OrderBy(x => x.MarkerId, StringComparer.Ordinal)
                .ToList();

            var existingMarkers = MidpointMarkers.ToDictionary(x => x.MarkerId, StringComparer.Ordinal);

            for (int i = MidpointMarkers.Count - 1; i >= 0; i--)
            {
                if (!desiredMarkers.Any(x => string.Equals(x.MarkerId, MidpointMarkers[i].MarkerId, StringComparison.Ordinal)))
                {
                    MidpointMarkers.RemoveAt(i);
                }
            }

            for (int i = 0; i < desiredMarkers.Count; i++)
            {
                var desiredMarker = desiredMarkers[i];
                if (existingMarkers.TryGetValue(desiredMarker.MarkerId, out var existingMarker))
                {
                    existingMarker.Refresh(desiredMarker.TargetParam, desiredMarker.TargetCoordPoint, _timelineViewState.Frame_Per_DIP);
                    int currentIndex = MidpointMarkers.IndexOf(existingMarker);
                    if (currentIndex != i)
                    {
                        MidpointMarkers.Move(currentIndex, i);
                    }
                }
                else
                {
                    MidpointMarkers.Insert(i, new ClipMidpointMarkerViewModel(
                        desiredMarker.MarkerId,
                        this,
                        desiredMarker.TargetParam,
                        desiredMarker.TargetCoordPoint,
                        editCommandManager,
                        _timelineViewState.Frame_Per_DIP));
                }
            }
        }

        public List<MidpointDragTarget> CaptureMidpointGroupAtFrame(int frame)
        {
            return MidpointMarkers
                .Where(x => x.CurrentFrame == frame)
                .Select(x => new MidpointDragTarget(x.TargetParam, x.TargetCoordPoint, x.CurrentFrame))
                .ToList();
        }

        /// <summary>
        /// ドラッグ開始時の処理
        /// </summary>
        /// <param name="handleName">StartHandle あるいは EndHandle</param>
        /// <param name="pointerPositionXOnCanvas">ポインタの初期位置</param>
        public void StartDrag(string handleName, double pointerPositionXOnCanvas)
        {
            _isDragging = true;
            _dragHandleName = handleName;
            _dragStartX = pointerPositionXOnCanvas;

            _originalStartFrame = TargetObject.StartFrame;
            _originalEndFrame = TargetObject.EndFrame;

            // 隣接クリップの検出（ロールエディット判定）
            var ownerLayer = ClipInteractor.FindOwnerLayer(parentTimeline.Timeline, TargetObject);
            _adjacentClip = ownerLayer != null
                ? ClipInteractor.FindAdjacentClip(TargetObject, handleName, ownerLayer)
                : null;
            if (_adjacentClip != null)
            {
                _adjacentOriginalStartFrame = _adjacentClip.StartFrame;
                _adjacentOriginalEndFrame = _adjacentClip.EndFrame;
            }
        }

        public void UpdateDrag(double pointerPositionXOnCanvas)
        {
            if (!_isDragging) return;

            double deltaPixels = pointerPositionXOnCanvas - _dragStartX;
            var ownerLayer = ClipInteractor.FindOwnerLayer(parentTimeline.Timeline, TargetObject);

            if (_adjacentClip != null && ownerLayer is not null)
            {
                // ロールエディットモード
                var (newStart, newEnd, adjNewStart, adjNewEnd) = ClipInteractor.ComputeRollEditFrames(
                    TargetObject, _adjacentClip, _dragHandleName,
                    _originalStartFrame, _originalEndFrame,
                    _adjacentOriginalStartFrame, _adjacentOriginalEndFrame,
                    deltaPixels, _timelineViewState.Frame_Per_DIP);

                if (ClipInteractor.CanRollEdit(TargetObject, newStart, newEnd, _adjacentClip, adjNewStart, adjNewEnd, ownerLayer))
                {
                    var command = ClipInteractor.CreateRollEditCommand(
                        TargetObject,
                        _originalStartFrame, newStart,
                        _originalEndFrame, newEnd,
                        _adjacentClip,
                        _adjacentOriginalStartFrame, adjNewStart,
                        _adjacentOriginalEndFrame, adjNewEnd);
                    editCommandManager.PreviewExecute(command);
                }
                else
                {
                    editCommandManager.CancelPreview();
                }
            }
            else
            {
                // 通常リサイズモード
                var (newStart, newEnd) = ClipInteractor.ApplyResizeSnapping(
                    TargetObject,
                    _dragHandleName,
                    _originalStartFrame,
                    _originalEndFrame,
                    deltaPixels,
                    parentTimeline.Timeline,
                    _timelineViewState.Frame_Per_DIP);

                if (ownerLayer is not null && ClipInteractor.CanResize(TargetObject, newStart, newEnd, ownerLayer))
                {
                    var command = ClipInteractor.CreateResizeCommand(
                        TargetObject,
                        _originalStartFrame, newStart,
                        _originalEndFrame, newEnd);
                    editCommandManager.PreviewExecute(command);
                }
                else
                {
                    editCommandManager.CancelPreview();
                }
            }
        }

        /// <summary>
        /// ドラッグ終了時の処理
        /// </summary>
        /// <param name="pointerPositionXOnCanvas">ポインタの最後の位置</param>
        public void EndDrag(double pointerPositionXOnCanvas)
        {
            if (!_isDragging || string.IsNullOrEmpty(_dragHandleName))
            {
                return;
            }

            double deltaPixels = pointerPositionXOnCanvas - _dragStartX;
            var ownerLayer = ClipInteractor.FindOwnerLayer(parentTimeline.Timeline, TargetObject);

            if (_adjacentClip != null && ownerLayer is not null)
            {
                // ロールエディットモード
                var (newStart, newEnd, adjNewStart, adjNewEnd) = ClipInteractor.ComputeRollEditFrames(
                    TargetObject, _adjacentClip, _dragHandleName,
                    _originalStartFrame, _originalEndFrame,
                    _adjacentOriginalStartFrame, _adjacentOriginalEndFrame,
                    deltaPixels, _timelineViewState.Frame_Per_DIP);

                bool canRollEdit = ClipInteractor.CanRollEdit(
                    TargetObject, newStart, newEnd,
                    _adjacentClip, adjNewStart, adjNewEnd, ownerLayer);

                if (canRollEdit)
                {
                    bool changed = newStart != _originalStartFrame || newEnd != _originalEndFrame
                                || adjNewStart != _adjacentOriginalStartFrame || adjNewEnd != _adjacentOriginalEndFrame;
                    if (changed)
                    {
                        var command = ClipInteractor.CreateRollEditCommand(
                            TargetObject,
                            _originalStartFrame, newStart,
                            _originalEndFrame, newEnd,
                            _adjacentClip,
                            _adjacentOriginalStartFrame, adjNewStart,
                            _adjacentOriginalEndFrame, adjNewEnd);
                        editCommandManager.Execute(command);

                        RecalculateSize();
                        // 隣接クリップのVMもサイズ再計算が必要
                        parentTimeline.RecalculateClipSize(_adjacentClip);
                    }
                    else
                    {
                        editCommandManager.CancelPreview();
                    }
                }
                else
                {
                    editCommandManager.CancelPreview();
                    RecalculateSize();
                    parentTimeline.RecalculateClipSize(_adjacentClip);
                }
            }
            else
            {
                // 通常リサイズモード
                var (newStart, newEnd) = ClipInteractor.ApplyResizeSnapping(
                    TargetObject,
                    _dragHandleName,
                    _originalStartFrame,
                    _originalEndFrame,
                    deltaPixels,
                    parentTimeline.Timeline,
                    _timelineViewState.Frame_Per_DIP);

                bool canResize = ownerLayer is not null &&
                                ClipInteractor.CanResize(TargetObject, newStart, newEnd, ownerLayer);

                if (canResize)
                {
                    if (newStart != _originalStartFrame || newEnd != _originalEndFrame)
                    {
                        var command = ClipInteractor.CreateResizeCommand(
                            TargetObject,
                            _originalStartFrame, newStart,
                            _originalEndFrame, newEnd);
                        editCommandManager.Execute(command);

                        RecalculateSize();
                    }
                    else
                    {
                        editCommandManager.CancelPreview();
                    }
                }
                else
                {
                    editCommandManager.CancelPreview();
                    RecalculateSize();
                }
            }

            _isDragging = false;
            _dragHandleName = string.Empty;
            _adjacentClip = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                editCommandManager.CommandExecuted -= OnTimelineStructureOrPreviewChanged;
                editCommandManager.CommandPreviewExecuted -= OnTimelineStructureOrPreviewChanged;
                editCommandManager.CommandUndone -= OnTimelineStructureOrPreviewChanged;
                editCommandManager.CommandRedone -= OnTimelineStructureOrPreviewChanged;
                _projectState.TimelineChanged -= RefreshMidpointMarkers;
                _timelineViewState.Frame_Per_DIP_Changed -= OnFramePerDipChanged;
            }

            base.Dispose(disposing);
        }

        private void OnFramePerDipChanged()
        {
            Frame_Per_DIP = _timelineViewState.Frame_Per_DIP;
        }

        private void OnTimelineStructureOrPreviewChanged(object? sender, IEditCommand e)
        {
            RefreshMidpointMarkers();
        }
    }
}


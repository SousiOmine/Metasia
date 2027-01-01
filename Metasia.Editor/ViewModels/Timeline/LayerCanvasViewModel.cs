using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using ReactiveUI;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using Metasia.Editor.Models.Interactor;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.ViewModels.Dialogs;
using Metasia.Editor.Models.DragDrop;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Views.Behaviors;

namespace Metasia.Editor.ViewModels.Timeline
{
    public class LayerCanvasViewModel : ViewModelBase
    {
        public ObservableCollection<ClipViewModel> ClipsAndBlanks { get; set; } = new();

        public double Frame_Per_DIP
        {
            get => _frame_per_DIP;
            private set => this.RaiseAndSetIfChanged(ref _frame_per_DIP, value);
        }

        public double Width
        {
            get => width;
            set => this.RaiseAndSetIfChanged(ref width, value);
        }

        public bool IsSelected
        {
            get => _isSelected;
            private set => this.RaiseAndSetIfChanged(ref _isSelected, value);
        }

        private bool _isSelected = false;

        public bool IsActive
        {
            get => _isActive;
            private set => this.RaiseAndSetIfChanged(ref _isActive, value);
        }
        private bool _isActive = true;

        public ICommand HandleDropCommand { get; }
        public ICommand HandleDragOverCommand { get; }
        public ICommand HandleDragLeaveCommand { get; }
        public Interaction<NewObjectSelectViewModel, IMetasiaObject?> NewObjectSelectInteraction { get; } = new();
        public ICommand NewClipCommand { get; }
        public ICommand PasteCommand { get; }

        private TimelineViewModel parentTimeline;
        public LayerObject TargetLayer { get; private set; }
        public TimelineObject Timeline => parentTimeline.Timeline;

        private readonly IClipViewModelFactory _clipViewModelFactory;
        private readonly IProjectState _projectState;
        private readonly ISelectionState selectionState;
        private readonly IEditingService _editingService;
        private readonly ITimelineViewState _timelineViewState;
        private readonly IDropHandlerRegistry _dropHandlerRegistry;
        private readonly INewObjectSelectViewModelFactory _newObjectSelectViewModelFactory;
        private readonly INotificationService _notificationService;
        public ObservableCollection<ControlHighlightInfo> ControlHighlights { get; } = new();

        private double _frame_per_DIP;
        private double width;
        private bool _disposed;

        public LayerCanvasViewModel(
            TimelineViewModel parentTimeline,
            LayerObject targetLayer,
            IClipViewModelFactory clipViewModelFactory,
            IProjectState projectState,
            ISelectionState selectionState,
            IEditingService editingService,
            ITimelineViewState timelineViewState,
            IDropHandlerRegistry dropHandlerRegistry,
            INewObjectSelectViewModelFactory newObjectSelectViewModelFactory,
            INotificationService notificationService)
        {
            this.parentTimeline = parentTimeline;
            TargetLayer = targetLayer;
            _clipViewModelFactory = clipViewModelFactory;
            _projectState = projectState;
            this.selectionState = selectionState;
            _editingService = editingService;
            this._timelineViewState = timelineViewState;
            this._dropHandlerRegistry = dropHandlerRegistry;
            this._newObjectSelectViewModelFactory = newObjectSelectViewModelFactory;
            _notificationService = notificationService;

            HandleDropCommand = ReactiveCommand.CreateFromTask<DropEventData>(
                execute: ExecuteHandleDropAsync,
                canExecute: this.WhenAnyValue(x => x.TargetLayer).Select(layer => layer != null)
            );
            HandleDragOverCommand = ReactiveCommand.Create<DropEventData>(
                execute: ExecuteHandleDragOver,
                canExecute: this.WhenAnyValue(x => x.TargetLayer).Select(layer => layer != null)
            );
            HandleDragLeaveCommand = ReactiveCommand.Create(ExecuteHandleDragLeave);
            NewClipCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                var vm = _newObjectSelectViewModelFactory.Create(NewObjectSelectViewModel.TargetType.Clip);
                var result = await NewObjectSelectInteraction.Handle(vm);

                if (result is not null && result is ClipObject clipObject)
                {
                    AddNewClip(clipObject);
                }
            });
            PasteCommand = ReactiveCommand.Create(() => parentTimeline.PasteClips());

            _timelineViewState.Frame_Per_DIP_Changed += OnFramePerDIPChangedWithRecalculation;
            Frame_Per_DIP = _timelineViewState.Frame_Per_DIP;

            RelocateClips();

            _projectState.ProjectLoaded += OnProjectLoaded;
            _projectState.TimelineChanged += OnTimelineChanged;

            selectionState.SelectionChanged += OnSelectionChangedWithClipSelection;
            selectionState.LayerSelectionChanged += OnLayerSelectionChanged;

            UpdateIsSelected();
            IsActive = TargetLayer.IsActive;

            _editingService.EditApplied += OnEditingChanged;
            _editingService.PreviewApplied += OnEditingChanged;
            _editingService.Undone += OnEditingChanged;
            _editingService.Redone += OnEditingChanged;
        }

        public void ResetSelectedClip()
        {
            foreach (var clip in ClipsAndBlanks)
            {
                clip.IsSelecting = false;
            }
        }

        public void RecalculateSize()
        {
            foreach (var clip in ClipsAndBlanks)
            {
                clip.RecalculateSize();
            }
        }

        public void EmptyAreaClicked(int frame)
        {
            parentTimeline.SeekFrame(frame);
            parentTimeline.SelectLayer(TargetLayer);
        }

        private void AddNewClip(ClipObject clipObject)
        {
            int startFrame = parentTimeline.Frame;

            clipObject.StartFrame = startFrame;
            clipObject.EndFrame = startFrame + 100;

            try
            {
                _editingService.Edit("クリップの追加", session => session.AddClip(TargetLayer, clipObject));
            }
            catch (ArgumentException)
            {
                _notificationService.ShowWarning("クリップを追加できません", "指定した位置には、同じレイヤーの別のクリップと重なるため追加できません。");
                return;
            }

            RelocateClips();
        }

        private async Task ExecuteHandleDropAsync(DropEventData dropEventData)
        {
            _editingService.CancelPreview();

            var context = new DropTargetContext(
                dropEventData.TargetLayer,
                dropEventData.TargetFrame,
                dropEventData.Timeline,
                dropEventData.DropPosition
            );

            var handler = _dropHandlerRegistry.FindHandler(dropEventData.Data, context);
            if (handler is null) return;

            var operation = await handler.HandleDropAsync(dropEventData.Data, context);
            if (operation is not null)
            {
                try
                {
                    _editingService.Edit(operation.Description, operation.Apply);
                }
                catch (ArgumentException)
                {
                    _notificationService.ShowWarning("ドロップできません", "ドロップした位置には、同じレイヤーの別のクリップと重なるため配置できません。");
                }
            }
        }

        private void ExecuteHandleDragOver(DropEventData dropEventData)
        {
            _editingService.CancelPreview();

            var context = new DropTargetContext(
                dropEventData.TargetLayer,
                dropEventData.TargetFrame,
                dropEventData.Timeline,
                dropEventData.DropPosition
            );

            var handler = _dropHandlerRegistry.FindHandler(dropEventData.Data, context);
            if (handler is null) return;

            var result = handler.HandleDragOver(dropEventData.Data, context);
            if (result?.PreviewOperation is not null)
            {
                _editingService.PreviewEdit(result.PreviewOperation.Description, result.PreviewOperation.Apply);
            }
        }

        private void ExecuteHandleDragLeave()
        {
            _editingService.CancelPreview();
        }

        private void RelocateClips()
        {
            List<string> objectIds = TargetLayer.Objects.Select(x => x.Id).ToList();
            List<string> clipIds = ClipsAndBlanks.Select(x => x.TargetObject.Id).ToList();

            var diffIds = objectIds.Except(clipIds).ToList();

            foreach (var id in diffIds)
            {
                var obj = TargetLayer.Objects.FirstOrDefault(x => x.Id == id);
                if (obj is not null)
                {
                    var clipVM = _clipViewModelFactory.Create(obj, parentTimeline);
                    ClipsAndBlanks.Add(clipVM);
                    if (selectionState.SelectedClips.Any(x => x.Id == id))
                    {
                        clipVM.IsSelecting = true;
                    }
                }
            }

            var diffIds2 = clipIds.Except(objectIds).ToList();

            foreach (var id in diffIds2)
            {
                var clipVM = ClipsAndBlanks.FirstOrDefault(x => x.TargetObject.Id == id);
                if (clipVM is not null)
                {
                    ClipsAndBlanks.Remove(clipVM);
                    clipVM.Dispose();
                }
            }

            RecalculateSize();
            ChangeFramePerDIP();

        }

        private void ChangeFramePerDIP()
        {
            Width = parentTimeline.TimelineWidth;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _editingService.EditApplied -= OnEditingChanged;
                    _editingService.PreviewApplied -= OnEditingChanged;
                    _editingService.Undone -= OnEditingChanged;
                    _editingService.Redone -= OnEditingChanged;

                    if (_timelineViewState != null)
                    {
                        _timelineViewState.Frame_Per_DIP_Changed -= OnFramePerDIPChangedWithRecalculation;
                    }

                    if (_projectState != null)
                    {
                        _projectState.ProjectLoaded -= OnProjectLoaded;
                        _projectState.TimelineChanged -= OnTimelineChanged;
                    }

                    if (selectionState != null)
                    {
                        selectionState.SelectionChanged -= OnSelectionChangedWithClipSelection;
                        selectionState.LayerSelectionChanged -= OnLayerSelectionChanged;
                    }

                    foreach (var clip in ClipsAndBlanks)
                    {
                        clip.Dispose();
                    }
                    ClipsAndBlanks.Clear();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void OnEditingChanged(object? sender, EditEventArgs e) => RelocateClips();

        private void OnFramePerDIPChangedWithRecalculation(object? sender, FramePerDipChangedEventArgs e)
        {
            Frame_Per_DIP = _timelineViewState.Frame_Per_DIP;
            ChangeFramePerDIP();
            RecalculateControlHighlights();
        }

        public void RecalculateControlHighlights()
        {
            foreach (var h in ControlHighlights)
            {
                h.Recalculate(_timelineViewState.Frame_Per_DIP);
            }
        }

        private void OnProjectLoaded() => RelocateClips();
        private void OnTimelineChanged()
        {
            RelocateClips();
            IsActive = TargetLayer.IsActive;
        }
        private void OnSelectionChangedWithClipSelection(object? sender, SelectionChangedEventArgs e)
        {
            ResetSelectedClip();
            foreach (var obj in selectionState.SelectedClips)
            {
                var clip = ClipsAndBlanks.FirstOrDefault(c => c.TargetObject.Id == obj.Id);
                if (clip is not null)
                {
                    clip.IsSelecting = true;
                }
            }
        }
        private void OnLayerSelectionChanged(object? sender, LayerSelectionChangedEventArgs e)
        {
            UpdateIsSelected();
        }

        private void UpdateIsSelected()
        {
            IsSelected = selectionState.SelectedLayer?.Id == TargetLayer.Id;
        }
    }
}

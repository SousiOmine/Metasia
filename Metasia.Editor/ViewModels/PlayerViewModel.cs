using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using DynamicData;
using Metasia.Core.Coordinate;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Project;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Services;
using ReactiveUI;

namespace Metasia.Editor.ViewModels
{
    public class PlayerViewModel : ViewModelBase
    {
        private bool _isPlaying;
        private int frame;
        private int sliderMaximum = 100;
        private int sliderMinimum;
        private bool _isUpdatingFrameFromPlayback;

        public int AudioVolume { get; set; } = 100;

        public ProjectInfo TargetProjectInfo { get; private set; }

        public TimelineObject TargetTimeline { get; private set; }

        public event EventHandler? ProjectChanged;

        /// <summary>
        /// 再生中であるか否か
        /// </summary>
        public bool IsPlaying
        {
            get => _isPlaying;
            set => this.RaiseAndSetIfChanged(ref _isPlaying, value);
        }

        /// <summary>
        /// 現在表示しているフレーム 変更すると再描写する
        /// </summary>
        public string CurrentTime
        {
            get
            {
                if (TargetProjectInfo is null || TargetProjectInfo.Framerate <= 0) return "00:00:00.00";
                double totalSeconds = (double)Frame / TargetProjectInfo.Framerate;
                var ts = TimeSpan.FromSeconds(totalSeconds);
                return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}.{(ts.Milliseconds / 10):D2}";
            }
        }

        public int Frame
        {
            get => frame;
            set
            {
                if (frame != value)
                {
                    this.RaiseAndSetIfChanged(ref frame, value);
                    this.RaisePropertyChanged(nameof(CurrentTime));

                    if (!_isUpdatingFrameFromPlayback)
                    {
                        playbackState.Seek(value);
                        playbackState.RequestReRendering();
                    }
                }
            }
        }

        /// <summary>
        /// 再生バーの最大値
        /// </summary>
        public int SliderMaximum
        {
            get => sliderMaximum;
            set => this.RaiseAndSetIfChanged(ref sliderMaximum, value);
        }

        /// <summary>
        /// 再生バーの最小値
        /// </summary>
        public int SliderMinimum
        {
            get => sliderMinimum;
            set => this.RaiseAndSetIfChanged(ref sliderMinimum, value);
        }

        public int SliderSelectionStart
        {
            get => _sliderSelectionStart;
            set => this.RaiseAndSetIfChanged(ref _sliderSelectionStart, value);
        }

        public int SliderSelectionEnd
        {
            get => _sliderSelectionEnd;
            set => this.RaiseAndSetIfChanged(ref _sliderSelectionEnd, value);
        }

        public ObservableCollection<ClipObject> SelectingObjects { get; } = new();

        public Action? PlayStart;

        public ICommand NextFrame { get; }
        public ICommand PreviousFrame { get; }
        public ICommand Play { get; }
        public ICommand Pause { get; }
        public ICommand PlayPauseToggle { get; }

        public ICommand SetSelectionStart { get; }
        public ICommand SetSelectionEnd { get; }


        private int _sliderSelectionStart;
        private int _sliderSelectionEnd;

        private readonly IPlaybackState playbackState;
        private readonly IProjectState projectState;
        private readonly IEditingService _editingService;
        private readonly ISelectionState selectionState;

        public string ProjectPath => projectState.CurrentProject?.ProjectPath?.Path ?? string.Empty;

        public IReadOnlyDictionary<string, TimelineObject> AvailableTimelines
        {
            get
            {
                Dictionary<string, TimelineObject> result = new(StringComparer.OrdinalIgnoreCase);

                foreach (var timeline in projectState.CurrentProject?.Timelines ?? [])
                {
                    if (timeline is null || string.IsNullOrWhiteSpace(timeline.Id))
                    {
                        continue;
                    }

                    result[timeline.Id] = timeline;
                }

                if (!string.IsNullOrWhiteSpace(TargetTimeline.Id))
                {
                    result[TargetTimeline.Id] = TargetTimeline;
                }

                return result;
            }
        }

        public PlayerViewModel(
            TimelineObject targetTimeline,
            ProjectInfo projectInfo,
            ISelectionState selectionState,
            IPlaybackState playbackState,
            IProjectState projectState,
            IEditingService editingService)
        {
            TargetTimeline = targetTimeline;
            TargetProjectInfo = projectInfo;
            this.selectionState = selectionState;
            this.playbackState = playbackState;
            this.projectState = projectState;
            _editingService = editingService;

            selectionState.SelectionChanged += OnSelectionChanged;

            _editingService.EditApplied += OnCommandExecuted;
            _editingService.PreviewApplied += OnCommandPreviewExecuted;
            _editingService.Undone += OnCommandUndone;
            _editingService.Redone += OnCommandRedone;

            NextFrame = ReactiveCommand.Create(() => playbackState.Seek(Frame + 1));
            PreviousFrame = ReactiveCommand.Create(() => playbackState.Seek(Frame - 1));
            Play = ReactiveCommand.Create(PlayMethod);
            Pause = ReactiveCommand.Create(PauseMethod);
            SetSelectionStart = ReactiveCommand.Create(SetSelectionStartMethod);
            SetSelectionEnd = ReactiveCommand.Create(SetSelectionEndMethod);
            PlayPauseToggle = ReactiveCommand.Create(() =>
            {
                if (IsPlaying)
                {
                    Pause.Execute(null);
                }
                else
                {
                    Play.Execute(null);
                }
            });

            playbackState.PlaybackFrameChanged += OnPlaybackFrameChanged;
            playbackState.PlaybackStarted += OnPlaybackStarted;
            playbackState.PlaybackPaused += OnPlaybackPaused;
            playbackState.PlaybackSeeked += OnPlaybackFrameChanged;
            projectState.TimelineChanged += UpdateSlider;
            projectState.ProjectSettingsChanged += OnProjectSettingsChanged;

            SyncFrameFromPlayback();
            NotifyProjectChanged();
        }

        private void OnProjectSettingsChanged()
        {
            playbackState.ImageCache?.Clear();
            this.RaisePropertyChanged(nameof(CurrentTime));
            NotifyProjectChanged();
        }

        public void NotifyProjectChanged()
        {
            if (!playbackState.IsPlaying)
            {
                playbackState.RequestReRendering();
            }

            UpdateSlider();
            ProjectChanged?.Invoke(this, EventArgs.Empty);
        }

        private void PlayMethod()
        {
            playbackState.Play();
        }

        private void PauseMethod()
        {
            playbackState.Pause();
        }

        public void PauseAndSeekToFrame(int frame)
        {
            playbackState.Pause();
            playbackState.Seek(frame);
        }

        private void SetSelectionStartMethod()
        {
            _editingService.Edit("選択範囲を変更", session => session.SetTimelineSelectionRange(TargetTimeline, Frame, TargetTimeline.SelectionEnd));
        }

        private void SetSelectionEndMethod()
        {
            _editingService.Edit("選択範囲を変更", session => session.SetTimelineSelectionRange(TargetTimeline, TargetTimeline.SelectionStart, Frame));
        }

        private void UpdateSlider()
        {
            SliderSelectionStart = TargetTimeline.SelectionStart;
            SliderSelectionEnd = TargetTimeline.SelectionEnd;
            SliderMaximum = Math.Max(TargetTimeline.SelectionEnd, TargetTimeline.GetLastFrameOfClips());
        }

        private void OnPlaybackFrameChanged(object? sender, PlaybackEventArgs e) => SyncFrameFromPlayback();

        private void SyncFrameFromPlayback()
        {
            _isUpdatingFrameFromPlayback = true;
            Frame = playbackState.CurrentFrame;
            _isUpdatingFrameFromPlayback = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                selectionState.SelectionChanged -= OnSelectionChanged;
                playbackState.PlaybackFrameChanged -= OnPlaybackFrameChanged;
                playbackState.PlaybackStarted -= OnPlaybackStarted;
                playbackState.PlaybackPaused -= OnPlaybackPaused;
                playbackState.PlaybackSeeked -= OnPlaybackFrameChanged;
                projectState.TimelineChanged -= UpdateSlider;
                projectState.ProjectSettingsChanged -= OnProjectSettingsChanged;
                _editingService.EditApplied -= OnCommandExecuted;
                _editingService.PreviewApplied -= OnCommandPreviewExecuted;
                _editingService.Undone -= OnCommandUndone;
                _editingService.Redone -= OnCommandRedone;
            }

            base.Dispose(disposing);
        }

        private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            SelectingObjects.Clear();
            SelectingObjects.AddRange(selectionState.SelectedClips);
        }

        private void OnCommandExecuted(object? sender, EditEventArgs e)
        {
            playbackState.RequestReRendering();
            projectState.NotifyTimelineChanged();
        }

        private void OnCommandPreviewExecuted(object? sender, EditEventArgs e)
        {
            playbackState.RequestReRendering();
        }

        private void OnCommandUndone(object? sender, EditEventArgs e)
        {
            playbackState.RequestReRendering();
            projectState.NotifyTimelineChanged();
        }

        private void OnCommandRedone(object? sender, EditEventArgs e)
        {
            playbackState.RequestReRendering();
            projectState.NotifyTimelineChanged();
        }

        private void OnPlaybackStarted(object? sender, PlaybackEventArgs e)
        {
            IsPlaying = true;
        }

        private void OnPlaybackPaused(object? sender, PlaybackEventArgs e)
        {
            IsPlaying = false;
        }
    }
}

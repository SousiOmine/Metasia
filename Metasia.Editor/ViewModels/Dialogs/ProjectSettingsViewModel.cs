using System;
using System.Collections.ObjectModel;
using System.Linq;
using Metasia.Core.Sounds;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using ReactiveUI;
using RxVoid = ReactiveUI.Primitives.RxVoid;

namespace Metasia.Editor.ViewModels.Dialogs;

/// <summary>
/// 音声のサンプリングレートの選択肢
/// </summary>
public class AudioSamplingRateOption
{
    public int Rate { get; }
    public string Name => $"{Rate:N0} Hz";

    public AudioSamplingRateOption(int rate)
    {
        Rate = rate;
    }
}

/// <summary>
/// 開いているプロジェクトの設定を変更するダイアログのViewModel
/// </summary>
public class ProjectSettingsViewModel : ViewModelBase
{
    private static readonly int[] DefaultAudioSamplingRates = [44100, 48000, 96000, 192000];

    public ReactiveCommand<RxVoid, bool> OkCommand { get; }
    public ReactiveCommand<RxVoid, bool> CancelCommand { get; }

    public ObservableCollection<VideoPreset> Presets { get; } = new(VideoPreset.DefaultPresets);
    public ObservableCollection<AudioChannelOption> AudioChannelOptions { get; } = new(new[]
    {
        new AudioChannelOption("モノラル 1ch", AudioChannelLayout.Mono),
        new AudioChannelOption("ステレオ 2ch", AudioChannelLayout.Stereo),
        new AudioChannelOption("5.1サラウンド 6ch", AudioChannelLayout.Surround5_1),
    });
    public ObservableCollection<AudioSamplingRateOption> AudioSamplingRateOptions { get; } = new();

    private readonly IProjectState _projectState;
    private readonly IPlaybackState _playbackState;
    private readonly INotificationService _notificationService;
    private readonly ProjectSettings _originalSettings;

    private VideoPreset? _selectedPreset;
    public VideoPreset? SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (ReferenceEquals(_selectedPreset, value))
            {
                return;
            }

            _selectedPreset = value;
            this.RaisePropertyChanged(nameof(SelectedPreset));

            if (value is not null && !value.IsCustom)
            {
                _width = value.Width;
                _height = value.Height;
                _frameRate = value.FrameRate;
                this.RaisePropertyChanged(nameof(Width));
                this.RaisePropertyChanged(nameof(Height));
                this.RaisePropertyChanged(nameof(FrameRate));
                NotifyDerivedChanged();
            }
        }
    }

    private int _width;
    public int Width
    {
        get => _width;
        set
        {
            var clamped = Math.Clamp(value, ProjectSettings.MinDimension, ProjectSettings.MaxDimension);
            if (_width == clamped)
            {
                return;
            }

            _width = clamped;
            this.RaisePropertyChanged(nameof(Width));
            UpdateSelectedPresetFromValues();
            NotifyDerivedChanged();
        }
    }

    private int _height;
    public int Height
    {
        get => _height;
        set
        {
            var clamped = Math.Clamp(value, ProjectSettings.MinDimension, ProjectSettings.MaxDimension);
            if (_height == clamped)
            {
                return;
            }

            _height = clamped;
            this.RaisePropertyChanged(nameof(Height));
            UpdateSelectedPresetFromValues();
            NotifyDerivedChanged();
        }
    }

    private int _frameRate;
    public int FrameRate
    {
        get => _frameRate;
        set
        {
            var clamped = Math.Clamp(value, ProjectSettings.MinFramerate, ProjectSettings.MaxFramerate);
            if (_frameRate == clamped)
            {
                return;
            }

            _frameRate = clamped;
            this.RaisePropertyChanged(nameof(FrameRate));
            UpdateSelectedPresetFromValues();
            NotifyDerivedChanged();
        }
    }

    private AudioSamplingRateOption? _selectedAudioSamplingRate;
    public AudioSamplingRateOption? SelectedAudioSamplingRate
    {
        get => _selectedAudioSamplingRate;
        set
        {
            if (ReferenceEquals(_selectedAudioSamplingRate, value))
            {
                return;
            }

            _selectedAudioSamplingRate = value;
            this.RaisePropertyChanged(nameof(SelectedAudioSamplingRate));
            NotifyDerivedChanged();
        }
    }

    private AudioChannelOption? _selectedAudioChannelOption;
    public AudioChannelOption? SelectedAudioChannelOption
    {
        get => _selectedAudioChannelOption;
        set
        {
            if (ReferenceEquals(_selectedAudioChannelOption, value))
            {
                return;
            }

            _selectedAudioChannelOption = value;
            this.RaisePropertyChanged(nameof(SelectedAudioChannelOption));
            NotifyDerivedChanged();
        }
    }

    public bool HasFrameRateChange => FrameRate != _originalSettings.Framerate;

    public string FrameRateWarning =>
        "フレームレートを変更すると、クリップのフレーム位置は保持されますが、動画の長さと音声の再生位置が変わります。";

    public string Summary =>
        $"{Width} × {Height}, {FrameRate} fps, {SelectedAudioSamplingRate?.Name ?? "-"}, {SelectedAudioChannelOption?.Name ?? "-"}";

    public string? ValidationError
    {
        get
        {
            if (SelectedAudioSamplingRate is null)
            {
                return "サンプリングレートを選択してください。";
            }

            if (SelectedAudioChannelOption is null)
            {
                return "チャンネル数を選択してください。";
            }

            return new ProjectSettings(
                Width,
                Height,
                FrameRate,
                SelectedAudioSamplingRate.Rate,
                SelectedAudioChannelOption.Layout).Validate();
        }
    }

    public bool HasValidationError => ValidationError is not null;

    public bool HasChanges
    {
        get
        {
            if (SelectedAudioSamplingRate is null || SelectedAudioChannelOption is null)
            {
                return false;
            }

            return Width != _originalSettings.Width
                || Height != _originalSettings.Height
                || FrameRate != _originalSettings.Framerate
                || SelectedAudioSamplingRate.Rate != _originalSettings.AudioSamplingRate
                || SelectedAudioChannelOption.Layout != _originalSettings.AudioChannelLayout;
        }
    }

    public bool CanApply => HasChanges && !HasValidationError;

    public ProjectSettingsViewModel(
        IProjectState projectState,
        IPlaybackState playbackState,
        INotificationService notificationService)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(playbackState);
        ArgumentNullException.ThrowIfNull(notificationService);

        _projectState = projectState;
        _playbackState = playbackState;
        _notificationService = notificationService;

        var projectInfo = _projectState.CurrentProjectInfo
            ?? throw new InvalidOperationException("プロジェクトが読み込まれていません。");

        _originalSettings = new ProjectSettings(
            (int)Math.Round(projectInfo.Size.Width),
            (int)Math.Round(projectInfo.Size.Height),
            projectInfo.Framerate,
            projectInfo.AudioSamplingRate,
            projectInfo.AudioChannelLayout);

        _width = _originalSettings.Width;
        _height = _originalSettings.Height;
        _frameRate = _originalSettings.Framerate;

        foreach (int rate in DefaultAudioSamplingRates.Append(_originalSettings.AudioSamplingRate).Distinct().OrderBy(rate => rate))
        {
            AudioSamplingRateOptions.Add(new AudioSamplingRateOption(rate));
        }

        _selectedAudioSamplingRate = AudioSamplingRateOptions.FirstOrDefault(option => option.Rate == _originalSettings.AudioSamplingRate);
        _selectedAudioChannelOption = AudioChannelOptions.FirstOrDefault(option => option.Layout == _originalSettings.AudioChannelLayout);
        _selectedPreset = VideoPreset.FindMatch(Width, Height, FrameRate);

        OkCommand = ReactiveCommand.Create(Apply, this.WhenAnyValue(x => x.CanApply));
        CancelCommand = ReactiveCommand.Create(() => false);
    }

    private bool Apply()
    {
        string? validationError = ValidationError;
        if (validationError is not null)
        {
            _notificationService.ShowWarning("プロジェクト設定", validationError);
            return false;
        }

        var settings = new ProjectSettings(
            Width,
            Height,
            FrameRate,
            SelectedAudioSamplingRate!.Rate,
            SelectedAudioChannelOption!.Layout);

        try
        {
            _playbackState.Pause();
            _projectState.ApplyProjectSettings(settings);
            _notificationService.ShowSuccess("プロジェクト設定", "プロジェクト設定を変更しました。");
            return true;
        }
        catch (Exception ex)
        {
            _notificationService.ShowError("プロジェクト設定", $"プロジェクト設定を変更できませんでした。\n{ex.Message}");
            return false;
        }
    }

    private void UpdateSelectedPresetFromValues()
    {
        var match = VideoPreset.FindMatch(Width, Height, FrameRate) ?? VideoPreset.Custom;
        if (!ReferenceEquals(_selectedPreset, match))
        {
            _selectedPreset = match;
            this.RaisePropertyChanged(nameof(SelectedPreset));
        }
    }

    private void NotifyDerivedChanged()
    {
        this.RaisePropertyChanged(nameof(HasFrameRateChange));
        this.RaisePropertyChanged(nameof(Summary));
        this.RaisePropertyChanged(nameof(ValidationError));
        this.RaisePropertyChanged(nameof(HasValidationError));
        this.RaisePropertyChanged(nameof(HasChanges));
        this.RaisePropertyChanged(nameof(CanApply));
    }
}

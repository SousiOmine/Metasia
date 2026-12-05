using System;
using System.IO;
using System.Threading.Tasks;
using Metasia.Core.Media;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Sounds;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.Timeline.Preview;
using Metasia.Editor.Services.Audio;
using Microsoft.Extensions.Logging;
using ReactiveUI;

namespace Metasia.Editor.ViewModels.Timeline;

/// <summary>
/// 音声クリップ内の波形表示。読み込みは表示されたときに一度だけ行う。
/// </summary>
public sealed class AudioWaveformPreviewViewModel : ViewModelBase, IClipPreviewViewModel
{
    private readonly AudioObject _clip;
    private readonly IAudioWaveformService _waveformService;
    private readonly IProjectState _projectState;
    private readonly ILogger<AudioWaveformPreviewViewModel> _logger;

    private AudioWaveformData? _data;
    private bool _isLoading;
    private bool _loadStarted;
    private string? _loadedPath;
    private string? _errorMessage;
    private double _startSeconds;
    private double _durationSeconds;

    public AudioWaveformPreviewViewModel(
        AudioObject clip,
        IAudioWaveformService waveformService,
        IProjectState projectState,
        ILogger<AudioWaveformPreviewViewModel>? logger = null)
    {
        _clip = clip ?? throw new ArgumentNullException(nameof(clip));
        _waveformService = waveformService ?? throw new ArgumentNullException(nameof(waveformService));
        _projectState = projectState ?? throw new ArgumentNullException(nameof(projectState));
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<AudioWaveformPreviewViewModel>.Instance;

        UpdateTimeRange();
    }

    public AudioWaveformData? Data
    {
        get => _data;
        private set => this.RaiseAndSetIfChanged(ref _data, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => this.RaiseAndSetIfChanged(ref _isLoading, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => this.RaiseAndSetIfChanged(ref _errorMessage, value);
    }

    /// <summary>
    /// クリップが参照する音声の開始秒。
    /// </summary>
    public double StartSeconds
    {
        get => _startSeconds;
        private set => this.RaiseAndSetIfChanged(ref _startSeconds, value);
    }

    /// <summary>
    /// クリップ内で表示する音声の長さ。再生速度を反映する。
    /// </summary>
    public double DurationSeconds
    {
        get => _durationSeconds;
        private set => this.RaiseAndSetIfChanged(ref _durationSeconds, value);
    }

    public void EnsureLoaded()
    {
        if (_loadStarted)
        {
            return;
        }

        _loadStarted = true;
        _ = LoadAsync();
    }

    public void OnClipChanged()
    {
        UpdateTimeRange();

        var path = ResolvePath();
        if (_loadStarted && !string.Equals(path, _loadedPath, StringComparison.Ordinal))
        {
            _loadStarted = false;
            Data = null;
            EnsureLoaded();
        }
    }

    private void UpdateTimeRange()
    {
        int frameRate = _projectState.CurrentProjectInfo?.Framerate ?? 60;
        int frameCount = Math.Max(1, _clip.EndFrame - _clip.StartFrame + 1);
        double speed = Math.Max(0.01, _clip.Speed.Value / 100.0);

        StartSeconds = Math.Max(0, _clip.AudioStartSeconds.Get(0, 1));
        DurationSeconds = frameCount / (double)frameRate * speed;
    }

    private async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;

        string? path = ResolvePath();
        _loadedPath = path;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            IsLoading = false;
            ErrorMessage = "音声ファイルがありません。";
            return;
        }

        try
        {
            AudioWaveformData? data = await _waveformService.GetWaveformAsync(path);
            Data = data;

            if (data is null)
            {
                ErrorMessage = "波形を読み込めませんでした。";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "波形の読み込みに失敗しました: {Path}", path);
            ErrorMessage = "波形の読み込みに失敗しました。";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string? ResolvePath()
    {
        if (_clip.AudioPath is null || string.IsNullOrWhiteSpace(_clip.AudioPath.FileName))
        {
            return null;
        }

        string? projectDirectory = null;
        string? projectFilePath = _projectState.CurrentProject?.ProjectFilePath;
        if (!string.IsNullOrWhiteSpace(projectFilePath))
        {
            projectDirectory = Path.GetDirectoryName(projectFilePath);
        }

        try
        {
            return MediaPath.GetFullPath(_clip.AudioPath, projectDirectory);
        }
        catch (Exception)
        {
            return null;
        }
    }
}

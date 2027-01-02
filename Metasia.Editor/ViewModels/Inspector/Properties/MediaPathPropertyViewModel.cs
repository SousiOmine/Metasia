using Metasia.Core.Media;
using Metasia.Core.Objects;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models;
using Metasia.Editor.Models.EditCommands.Commands;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Projects;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Input;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

public class MediaPathPropertyViewModel : ViewModelBase
{
    public string PropertyDisplayName
    {
        get => _propertyDisplayName;
        set => this.RaiseAndSetIfChanged(ref _propertyDisplayName, value);
    }

    public string FileName
    {
        get => _fileName;
        set => this.RaiseAndSetIfChanged(ref _fileName, value);
    }

    public ICommand OpenFileCommand { get; }

    private string _propertyDisplayName;
    private string _fileName;

    private readonly MediaPath _target;
    private readonly IEditingService _editingService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IProjectState _projectState;
    private readonly ISettingsService _settingsService;
    private readonly ProjectUiWorkflow _projectUiWorkflow;
    private readonly bool _allowMultiClipApply;
    private readonly IMetasiaObject? _owner;
    private bool _disposed;

    public MediaPathPropertyViewModel(
        string propertyIdentifier,
        MediaPath target,
        IEditingService editingService,
        IFileDialogService fileDialogService,
        IProjectState projectState,
        ISettingsService settingsService,
        ProjectUiWorkflow projectUiWorkflow,
        bool allowMultiClipApply = true,
        IMetasiaObject? owner = null
    )
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(fileDialogService);
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(settingsService);
        ArgumentNullException.ThrowIfNull(projectUiWorkflow);

        _propertyDisplayName = propertyIdentifier;
        _target = target;
        _editingService = editingService;
        _fileDialogService = fileDialogService;
        _projectState = projectState;
        _settingsService = settingsService;
        _projectUiWorkflow = projectUiWorkflow;
        _allowMultiClipApply = allowMultiClipApply;
        _owner = owner;
        _fileName = target?.FileName ?? "";
        OpenFileCommand = ReactiveCommand.Create(OpenFileCommandExecute);

        _projectState.TimelineChanged += TimelineChanged;
    }

    private void TimelineChanged()
    {
        if (_disposed) return;
        _fileName = _target?.FileName ?? "";
    }

    private async void OpenFileCommandExecute()
    {
        var filePatterns = GetFilePatterns();
        var file = await _fileDialogService.OpenFileDialogAsync("ファイルを開く", filePatterns);

        if (file is null) return;

        var directory = Path.GetDirectoryName(file.Path?.LocalPath ?? "") ?? "";
        var fileName = Path.GetFileName(file.Path?.LocalPath ?? "");

        bool saveAsRelative = _settingsService.CurrentSettings.General.MediaPathStyle == MediaPathStyle.Relative;
        if (saveAsRelative && _projectState.CurrentProject?.ProjectFilePath == null)
        {
            var saved = await _projectUiWorkflow.SaveCurrentProjectAsync();
            if (!saved) return;
        }

        var projectDir = _projectState.CurrentProject?.ProjectPath.Path;
        var mediaPath = MediaPath.CreateFromPath(directory, fileName, projectDir, saveAsRelative);

        _editingService.Edit("メディアパスを変更", session => session.SetMediaPath(_target, mediaPath));
    }

    private string[] GetFilePatterns()
    {
        var patterns = new List<string>();

        if (_target.Types is null)
        {
            return ["*"];
        }

        foreach (var type in _target.Types)
        {
            switch (type)
            {
                case MediaType.Image:
                    patterns.AddRange(["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp", "*.tiff"]);
                    break;
                case MediaType.Video:
                    patterns.AddRange(["*.mp4", "*.avi", "*.mov", "*.wmv", "*.mkv", "*.webm", "*.flv"]);
                    break;
                case MediaType.Audio:
                    patterns.AddRange(["*.mp3", "*.wav", "*.aac", "*.m4a", "*.flac", "*.ogg", "*.wma"]);
                    break;
                default:
                    // ここまでで特に設定されていないやつであれば全拡張子を受け入れる
                    patterns.Add("*");
                    break;
            }
        }

        return patterns.Count > 0 ? patterns.ToArray() : ["*"];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _projectState.TimelineChanged -= TimelineChanged;
        }

        base.Dispose(disposing);
    }
}

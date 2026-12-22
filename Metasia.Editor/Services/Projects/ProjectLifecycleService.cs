using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Project;
using Metasia.Core.Sounds;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Models;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.ProjectGenerate;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Models.States;
using Metasia.Editor.Services.Editing;
using SkiaSharp;

namespace Metasia.Editor.Services.Projects;

/// <summary>
/// <see cref="IProjectLifecycleService"/>の実装。
/// 新規作成、読み込み、保存を既存のプロジェクト生成・保存読み込み処理で行い、
/// プロジェクトの切り替え時には編集履歴、再生、選択状態をリセットする。
/// </summary>
public sealed class ProjectLifecycleService : IProjectLifecycleService
{
    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;
    private readonly IPlaybackState _playbackState;
    private readonly ISelectionState _selectionState;
    private readonly Func<bool> _isOnUiThread;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    public ProjectLifecycleService(
        IProjectState projectState,
        IEditingService editingService,
        IPlaybackState playbackState,
        ISelectionState selectionState,
        Func<bool>? isOnUiThread = null)
    {
        ArgumentNullException.ThrowIfNull(projectState);
        ArgumentNullException.ThrowIfNull(editingService);
        ArgumentNullException.ThrowIfNull(playbackState);
        ArgumentNullException.ThrowIfNull(selectionState);

        _projectState = projectState;
        _editingService = editingService;
        _playbackState = playbackState;
        _selectionState = selectionState;
        _isOnUiThread = isOnUiThread ?? DefaultIsOnUiThread;
    }

    public string? CurrentProjectFilePath
    {
        get
        {
            EnsureOnUiThread();
            return _projectState.CurrentProject?.ProjectFilePath;
        }
    }

    public bool IsDirty
    {
        get
        {
            EnsureOnUiThread();
            return _projectState.CurrentProject is not null && _projectState.IsDirty;
        }
    }

    public async Task CreateNewProjectAsync(
        NewProjectOptions options,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);

        string? fullPath = null;
        if (options.FilePath is not null)
        {
            fullPath = NormalizeFilePath(options.FilePath, nameof(options.FilePath));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (fullPath is not null)
        {
            EnsureParentDirectoryExists(fullPath);
            if (File.Exists(fullPath))
            {
                throw new IOException($"指定したパスにファイルがすでに存在します: {fullPath}");
            }
        }
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();
            EnsureCanReplaceProject(discardUnsavedChanges);

            var projectInfo = new ProjectInfo(
                options.Framerate,
                new SKSize(options.Width, options.Height),
                options.AudioSamplingRate,
                (int)options.AudioChannelLayout);

            MetasiaEditorProject project;
            if (fullPath is null)
            {
                project = ProjectGenerator.CreateInMemoryProject(projectInfo);
            }
            else
            {
                EnsureParentDirectoryExists(fullPath);
                if (File.Exists(fullPath))
                {
                    throw new IOException($"指定したパスにファイルがすでに存在します: {fullPath}");
                }

                // 保存を開始した後はキャンセルで中断しない
                project = await Task.Run(() => ProjectGenerator.CreateProject(fullPath, projectInfo)).ConfigureAwait(true);
            }

            await SwitchProjectAsync(project).ConfigureAwait(true);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task<IReadOnlyList<string>> OpenProjectAsync(
        string filePath,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        string fullPath = NormalizeFilePath(filePath, nameof(filePath));
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"プロジェクトファイルが見つかりません: {fullPath}", fullPath);
        }
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();
            EnsureCanReplaceProject(discardUnsavedChanges);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"プロジェクトファイルが見つかりません: {fullPath}", fullPath);
            }

            var warnings = new List<string>();
            MetasiaEditorProject project = await Task.Run(() =>
            {
                try
                {
                    MetasiaEditorProject loaded = ProjectSaveLoadManager.Load(fullPath, warnings);
                    loaded.ProjectFilePath = fullPath;
                    return loaded;
                }
                catch (Exception ex) when (ex is not IOException and not InvalidDataException and not UnauthorizedAccessException)
                {
                    throw new InvalidDataException("プロジェクトファイルの内容が不正です。", ex);
                }
            }).ConfigureAwait(true);

            cancellationToken.ThrowIfCancellationRequested();
            await SwitchProjectAsync(project).ConfigureAwait(true);
            return warnings;
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task SaveProjectAsync(CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        cancellationToken.ThrowIfCancellationRequested();
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();

            MetasiaEditorProject project = _projectState.CurrentProject
                ?? throw new InvalidOperationException("プロジェクトが開かれていません。");
            string? currentPath = project.ProjectFilePath;
            if (string.IsNullOrWhiteSpace(currentPath))
            {
                throw new InvalidOperationException("保存先が決まっていません。SaveProjectAsAsyncで保存先を指定してください。");
            }

            string fullPath = NormalizeFilePath(currentPath, nameof(project.ProjectFilePath));
            ProjectSaveLoadManager.Save(project, fullPath);
            _projectState.MarkProjectSaved();
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task SaveProjectAsAsync(
        string filePath,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        string fullPath = NormalizeFilePath(filePath, nameof(filePath));
        cancellationToken.ThrowIfCancellationRequested();
        string directory = EnsureParentDirectoryExists(fullPath);
        if (!overwrite && File.Exists(fullPath))
        {
            throw new IOException($"保存先にファイルがすでに存在します: {fullPath}");
        }
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();
            directory = EnsureParentDirectoryExists(fullPath);
            if (!overwrite && File.Exists(fullPath))
            {
                throw new IOException($"保存先にファイルがすでに存在します: {fullPath}");
            }

            MetasiaEditorProject project = _projectState.CurrentProject
                ?? throw new InvalidOperationException("プロジェクトが開かれていません。");
            var directoryEntity = new DirectoryEntity(directory);
            ProjectSaveLoadManager.Save(project, fullPath);

            project.ProjectFilePath = fullPath;
            project.ProjectPath = directoryEntity;
            _projectState.MarkProjectSaved();
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task SwitchProjectAsync(MetasiaEditorProject project)
    {
        _editingService.ClearHistory();
        if (_playbackState.IsPlaying)
        {
            _playbackState.Pause();
        }
        _selectionState.ClearSelectedClips();
        _selectionState.ClearSelectedLayer();
        await _projectState.LoadProjectAsync(project).ConfigureAwait(true);
    }

    private void EnsureCanReplaceProject(bool discardUnsavedChanges)
    {
        if (_projectState.CurrentProject is not null
            && _projectState.IsDirty
            && !discardUnsavedChanges)
        {
            throw new InvalidOperationException("未保存の変更があります。先に保存するか、未保存の変更を破棄してから実行してください。");
        }
    }

    private void EnsureNotEditing()
    {
        if (_editingService is EditingService editingService && editingService.IsEditing)
        {
            throw new InvalidOperationException("編集コールバック内ではプロジェクト操作を呼び出せません。");
        }
    }

    private static void ValidateOptions(NewProjectOptions options)
    {
        if (options.Width < NewProjectOptions.MinDimension || options.Width > NewProjectOptions.MaxDimension)
        {
            throw new ArgumentException(
                $"幅は{NewProjectOptions.MinDimension}から{NewProjectOptions.MaxDimension}の範囲で指定してください。",
                nameof(options));
        }
        if (options.Height < NewProjectOptions.MinDimension || options.Height > NewProjectOptions.MaxDimension)
        {
            throw new ArgumentException(
                $"高さは{NewProjectOptions.MinDimension}から{NewProjectOptions.MaxDimension}の範囲で指定してください。",
                nameof(options));
        }
        if (options.Framerate < NewProjectOptions.MinFramerate || options.Framerate > NewProjectOptions.MaxFramerate)
        {
            throw new ArgumentException(
                $"フレームレートは{NewProjectOptions.MinFramerate}から{NewProjectOptions.MaxFramerate}の範囲で指定してください。",
                nameof(options));
        }
        if (options.AudioSamplingRate < NewProjectOptions.MinAudioSamplingRate || options.AudioSamplingRate > NewProjectOptions.MaxAudioSamplingRate)
        {
            throw new ArgumentException(
                $"サンプリングレートは{NewProjectOptions.MinAudioSamplingRate}から{NewProjectOptions.MaxAudioSamplingRate}Hzの範囲で指定してください。",
                nameof(options));
        }
        if (!Enum.IsDefined(typeof(AudioChannelLayout), options.AudioChannelLayout))
        {
            throw new ArgumentException("音声のチャンネルレイアウトが不正です。Mono、Stereo、Surround5_1のいずれかを指定してください。", nameof(options));
        }
    }

    private static string NormalizeFilePath(string filePath, string paramName)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("ファイルパスを空にはできません。", paramName);
        }

        try
        {
            return Path.GetFullPath(filePath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ArgumentException("ファイルパスが不正です。", paramName, ex);
        }
    }

    private static string EnsureParentDirectoryExists(string fullPath)
    {
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"保存先のディレクトリが見つかりません: {directory}");
        }
        return directory;
    }

    private void EnsureOnUiThread()
    {
        if (!_isOnUiThread())
        {
            throw new InvalidOperationException("プロジェクト操作APIはUIスレッドから呼び出してください。");
        }
    }

    private static bool DefaultIsOnUiThread()
    {
        // アプリ起動前やヘッドレスのテストではAvaloniaのApplicationが存在しないため、その場合は通す
        return Application.Current is null || Dispatcher.UIThread.CheckAccess();
    }
}

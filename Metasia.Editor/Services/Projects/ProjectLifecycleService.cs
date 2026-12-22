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
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Metasia.Editor.Services.Projects;

/// <summary>
/// <see cref="IProjectLifecycleService"/>と<see cref="IProjectSnapshotService"/>の実装。
/// 新規作成、読み込み、保存、自動保存・復元を既存のプロジェクト生成・保存読み込み処理で行い、
/// プロジェクトの切り替え時には編集履歴、再生、選択状態をリセットする。
/// 保存はUIスレッドでスナップショットを作り、ファイルへの書き出しは別スレッドで行う。
/// </summary>
public sealed class ProjectLifecycleService : IProjectLifecycleService, IProjectSnapshotService
{
    private readonly IProjectState _projectState;
    private readonly IEditingService _editingService;
    private readonly IPlaybackState _playbackState;
    private readonly ISelectionState _selectionState;
    private readonly Func<bool> _isOnUiThread;
    private readonly ILogger<ProjectLifecycleService>? _logger;
    private readonly Func<ProjectSaveSnapshot, string, Task> _writeSnapshotAsync;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    public ProjectLifecycleService(
        IProjectState projectState,
        IEditingService editingService,
        IPlaybackState playbackState,
        ISelectionState selectionState,
        Func<bool>? isOnUiThread = null,
        ILogger<ProjectLifecycleService>? logger = null,
        Func<ProjectSaveSnapshot, string, Task>? writeSnapshotAsync = null)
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
        _logger = logger;
        _writeSnapshotAsync = writeSnapshotAsync
            ?? ((snapshot, path) => Task.Run(() => ProjectSaveLoadManager.WriteSnapshot(snapshot, path)));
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
            MetasiaEditorProject project = await Task.Run(() => LoadProjectOrThrow(fullPath, fullPath, warnings)).ConfigureAwait(true);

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
            bool unchanged = await WriteProjectSnapshotAsync(project, fullPath).ConfigureAwait(true);
            if (unchanged)
            {
                _projectState.MarkProjectSaved();
            }

            // 保存できたので、このプロジェクトの自動保存データは不要になる
            DeleteAutoSaveFileCore(fullPath);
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
            string? oldPath = project.ProjectFilePath;
            bool unchanged = await WriteProjectSnapshotAsync(project, fullPath).ConfigureAwait(true);
            if (!ReferenceEquals(_projectState.CurrentProject, project))
            {
                return;
            }

            project.ProjectFilePath = fullPath;
            project.ProjectPath = new DirectoryEntity(directory);
            if (unchanged)
            {
                _projectState.MarkProjectSaved();
            }

            // 保存できたので、新旧の保存先に対応する自動保存データは不要になる
            DeleteAutoSaveFileCore(fullPath);
            if (!string.IsNullOrWhiteSpace(oldPath) && !IsSamePath(oldPath, fullPath))
            {
                DeleteAutoSaveFileCore(oldPath);
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task<bool> SaveSnapshotAsync(
        string filePath,
        MetasiaEditorProject? expectedProject = null,
        bool requireUnsavedChanges = false,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        string fullPath = NormalizeFilePath(filePath, nameof(filePath));
        cancellationToken.ThrowIfCancellationRequested();
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();

            MetasiaEditorProject project = _projectState.CurrentProject
                ?? throw new InvalidOperationException("プロジェクトが開かれていません。");

            // 排他の待ち合わせ中にプロジェクトが切り替わった場合、別のプロジェクトの内容を書き出さない
            if (expectedProject is not null && !ReferenceEquals(project, expectedProject))
            {
                return false;
            }

            // 待ち合わせ中に保存済みになった場合など、書き出す必要がなくなっていれば書き出さない
            if (requireUnsavedChanges && !_projectState.IsDirty)
            {
                return false;
            }

            EnsureParentDirectoryExists(fullPath);

            // ドラッグなどでプレビュー中の状態は未確定なので書き出さない
            if (IsPreviewActive())
            {
                return false;
            }

            ProjectSaveSnapshot snapshot = ProjectSaveLoadManager.CaptureSnapshot(project);
            await _writeSnapshotAsync(snapshot, fullPath).ConfigureAwait(true);
            return true;
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public string GetAutoSaveFilePath(string projectFilePath)
    {
        EnsureOnUiThread();
        return ProjectAutoSaveFiles.GetPath(NormalizeFilePath(projectFilePath, nameof(projectFilePath)));
    }

    public bool HasAutoSaveData(string projectFilePath)
    {
        EnsureOnUiThread();
        return File.Exists(GetAutoSaveFilePath(projectFilePath));
    }

    public async Task<IReadOnlyList<string>> RestoreAutoSaveAsync(
        string projectFilePath,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        string fullPath = NormalizeFilePath(projectFilePath, nameof(projectFilePath));
        string autoSavePath = ProjectAutoSaveFiles.GetPath(fullPath);
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(autoSavePath))
        {
            throw new FileNotFoundException($"自動保存ファイルが見つかりません: {autoSavePath}", autoSavePath);
        }
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            EnsureNotEditing();
            cancellationToken.ThrowIfCancellationRequested();
            EnsureCanReplaceProject(discardUnsavedChanges);
            if (!File.Exists(autoSavePath))
            {
                throw new FileNotFoundException($"自動保存ファイルが見つかりません: {autoSavePath}", autoSavePath);
            }

            var warnings = new List<string>();
            MetasiaEditorProject project = await Task.Run(() => LoadProjectOrThrow(autoSavePath, fullPath, warnings)).ConfigureAwait(true);

            cancellationToken.ThrowIfCancellationRequested();
            await SwitchProjectAsync(project).ConfigureAwait(true);

            // 自動保存データから復元した内容は、まだファイルへ保存していない変更として扱う
            _projectState.IsDirty = true;
            return warnings;
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public void DeleteAutoSaveData(string projectFilePath)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        DeleteAutoSaveFileCore(NormalizeFilePath(projectFilePath, nameof(projectFilePath)));
    }

    /// <summary>
    /// プロジェクトのスナップショットを書き出す。
    /// スナップショットはUIスレッドで作り、ファイルへの書き出しを待つ。
    /// </summary>
    /// <returns>書き出し中にプロジェクトが切り替わらず、かつ編集も加わらなかった場合true</returns>
    private async Task<bool> WriteProjectSnapshotAsync(MetasiaEditorProject project, string fullPath)
    {
        long changeVersion = _projectState.ChangeVersion;
        ProjectSaveSnapshot snapshot = ProjectSaveLoadManager.CaptureSnapshot(project);

        await _writeSnapshotAsync(snapshot, fullPath).ConfigureAwait(true);

        return ReferenceEquals(_projectState.CurrentProject, project)
            && _projectState.ChangeVersion == changeVersion;
    }

    private async Task SwitchProjectAsync(MetasiaEditorProject project)
    {
        string? previousPath = _projectState.CurrentProject?.ProjectFilePath;

        _editingService.ClearHistory();
        if (_playbackState.IsPlaying)
        {
            _playbackState.Pause();
        }
        _selectionState.ClearSelectedClips();
        _selectionState.ClearSelectedLayer();
        await _projectState.LoadProjectAsync(project).ConfigureAwait(true);

        // 置き換え前のプロジェクトの自動保存データは破棄したので残さない
        if (!string.IsNullOrWhiteSpace(previousPath) && !IsSamePath(previousPath, project.ProjectFilePath))
        {
            DeleteAutoSaveFileCore(previousPath);
        }
    }

    private void DeleteAutoSaveFileCore(string projectFilePath)
    {
        string autoSavePath = ProjectAutoSaveFiles.GetPath(projectFilePath);
        try
        {
            if (File.Exists(autoSavePath))
            {
                File.Delete(autoSavePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger?.LogWarning(ex, "自動保存ファイルを削除できませんでした: {AutoSavePath}", autoSavePath);
        }
    }

    private bool IsPreviewActive()
    {
        return _editingService is EditingService editingService && editingService.IsPreviewActive;
    }

    private static MetasiaEditorProject LoadProjectOrThrow(string loadPath, string projectFilePath, List<string> warnings)
    {
        try
        {
            MetasiaEditorProject loaded = ProjectSaveLoadManager.Load(loadPath, warnings);
            loaded.ProjectFilePath = projectFilePath;
            return loaded;
        }
        catch (Exception ex) when (ex is not IOException and not InvalidDataException and not UnauthorizedAccessException)
        {
            throw new InvalidDataException("プロジェクトファイルの内容が不正です。", ex);
        }
    }

    private static bool IsSamePath(string? first, string? second)
    {
        if (first is null || second is null)
        {
            return false;
        }

        try
        {
            return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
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

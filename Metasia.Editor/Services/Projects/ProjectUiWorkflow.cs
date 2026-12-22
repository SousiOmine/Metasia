using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.ViewModels.Dialogs;

namespace Metasia.Editor.Services.Projects;

/// <summary>
/// 画面から行うプロジェクト操作の共通手順。
/// 未保存の変更の確認、保存先の選択、自動保存データからの復元の確認を行い、
/// 実際の読み書きは <see cref="IProjectLifecycleService"/> と <see cref="IProjectSnapshotService"/> に任せる。
/// すべてUIスレッドから呼ぶ。
/// </summary>
public sealed class ProjectUiWorkflow
{
    private readonly IProjectLifecycleService _lifecycleService;
    private readonly IProjectSnapshotService _snapshotService;
    private readonly IFileDialogService _fileDialogService;

    public ProjectUiWorkflow(
        IProjectLifecycleService lifecycleService,
        IProjectSnapshotService snapshotService,
        IFileDialogService fileDialogService)
    {
        ArgumentNullException.ThrowIfNull(lifecycleService);
        ArgumentNullException.ThrowIfNull(snapshotService);
        ArgumentNullException.ThrowIfNull(fileDialogService);

        _lifecycleService = lifecycleService;
        _snapshotService = snapshotService;
        _fileDialogService = fileDialogService;
    }

    /// <summary>
    /// 現在のプロジェクトを保存する。保存先が決まっていない場合は保存ダイアログでファイルを選ぶ。
    /// </summary>
    /// <returns>保存した場合true。保存ダイアログがキャンセルされた場合false。</returns>
    /// <exception cref="InvalidOperationException">プロジェクトが開かれていない場合</exception>
    public async Task<bool> SaveCurrentProjectAsync(CancellationToken cancellationToken = default)
    {
        if (_lifecycleService.CurrentProjectFilePath is null)
        {
            var file = await _fileDialogService.SaveFileDialogAsync(
                "プロジェクトを保存",
                ["*.mtpj"],
                "mtpj");
            if (file is null)
            {
                return false;
            }

            await _lifecycleService.SaveProjectAsAsync(file.Path.LocalPath, overwrite: true, cancellationToken);
            return true;
        }

        await _lifecycleService.SaveProjectAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// 現在のプロジェクトを置き換えてよいか確認する。
    /// 未保存の変更があれば保存するか破棄するかを確認し、保存を選んだ場合は保存する。
    /// </summary>
    /// <returns>続行してよい場合true。キャンセルされた場合false。</returns>
    public async Task<(bool Proceed, bool DiscardUnsavedChanges)> ConfirmReplaceCurrentProjectAsync(
        Func<ConfirmRequest, Task<ConfirmDialogResult>> confirm,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(confirm);

        if (!_lifecycleService.IsDirty)
        {
            return (true, false);
        }

        ConfirmDialogResult result = await confirm(new ConfirmRequest(
            "Metasia",
            "プロジェクトに未保存の変更があります。\n保存しますか？",
            "保存",
            "保存しない",
            "キャンセル"));

        return result switch
        {
            ConfirmDialogResult.Primary => (await SaveCurrentProjectAsync(cancellationToken), false),
            ConfirmDialogResult.Secondary => (true, true),
            _ => (false, false),
        };
    }

    /// <summary>
    /// プロジェクトファイルを開く。
    /// 未保存の変更の確認と、対応する自動保存データからの復元確認を行う。
    /// </summary>
    /// <returns>読み込めなかったタイムラインなどの警告。キャンセルされた場合はnull。</returns>
    public async Task<IReadOnlyList<string>?> OpenProjectAsync(
        string filePath,
        Func<ConfirmRequest, Task<ConfirmDialogResult>> confirm,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(confirm);

        var (proceed, discardUnsavedChanges) = await ConfirmReplaceCurrentProjectAsync(confirm, cancellationToken);
        if (!proceed)
        {
            return null;
        }

        if (_snapshotService.HasAutoSaveData(filePath))
        {
            ConfirmDialogResult result = await confirm(new ConfirmRequest(
                "Metasia",
                "このプロジェクトの自動保存データが見つかりました。\n自動保存データから復元しますか？",
                "復元",
                "破棄",
                "キャンセル"));

            switch (result)
            {
                case ConfirmDialogResult.Primary:
                    return await _snapshotService.RestoreAutoSaveAsync(filePath, discardUnsavedChanges, cancellationToken);
                case ConfirmDialogResult.Secondary:
                    _snapshotService.DeleteAutoSaveData(filePath);
                    break;
                default:
                    return null;
            }
        }

        return await _lifecycleService.OpenProjectAsync(filePath, discardUnsavedChanges, cancellationToken);
    }

    /// <summary>
    /// 現在のプロジェクトの未保存の変更を破棄する。対応する自動保存データも削除する。
    /// </summary>
    public void DiscardUnsavedChanges()
    {
        if (_lifecycleService.CurrentProjectFilePath is { } path)
        {
            _snapshotService.DeleteAutoSaveData(path);
        }
    }
}

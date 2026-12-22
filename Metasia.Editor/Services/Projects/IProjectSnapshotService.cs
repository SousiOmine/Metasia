using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Metasia.Editor.Abstractions.Projects;
using Metasia.Editor.Models.Projects;

namespace Metasia.Editor.Services.Projects;

/// <summary>
/// 自動保存・バックアップ・復元で使うプロジェクトのスナップショット入出力。
/// 排他制御とスナップショットの作成は <see cref="IProjectLifecycleService"/> と同じものを使う。
/// すべてのメンバーをUIスレッドから呼ぶ。
/// </summary>
public interface IProjectSnapshotService
{
    /// <summary>
    /// 現在のプロジェクトのスナップショットを指定したパスへ書き出す。
    /// プロジェクトの保存先と未保存の変更の状態は変えない。
    /// 書き出さなかった場合はfalseを返す。書き出さない条件は次のとおり。
    /// プレビュー編集が適用されている、<paramref name="expectedProject"/>が現在のプロジェクトと一致しない、
    /// または<paramref name="requireUnsavedChanges"/>がtrueで未保存の変更がない。
    /// </summary>
    /// <param name="filePath">書き出し先のパス</param>
    /// <param name="expectedProject">呼び出し元が対象にしたプロジェクト。指定すると排他の待ち合わせ後も現在のプロジェクトが同じインスタンスであるときだけ書き出す</param>
    /// <param name="requireUnsavedChanges">trueの場合は未保存の変更があるときだけ書き出す</param>
    /// <param name="cancellationToken">開始前と書き出しを始める前に確認するトークン</param>
    /// <returns>書き出した場合true。書き出さなかった場合false。</returns>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、プロジェクトが開かれていない場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentException">filePathが空または不正な場合</exception>
    /// <exception cref="DirectoryNotFoundException">書き出し先の親ディレクトリが存在しない場合</exception>
    /// <exception cref="IOException">ファイルを書き込めない場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task<bool> SaveSnapshotAsync(
        string filePath,
        MetasiaEditorProject? expectedProject = null,
        bool requireUnsavedChanges = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定したプロジェクトファイルに対応する自動保存ファイルのパスを返す。
    /// </summary>
    /// <param name="projectFilePath">プロジェクトファイルのパス</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合</exception>
    /// <exception cref="ArgumentException">projectFilePathが空または不正な場合</exception>
    string GetAutoSaveFilePath(string projectFilePath);

    /// <summary>
    /// 指定したプロジェクトファイルの自動保存ファイルがあるか。
    /// </summary>
    /// <param name="projectFilePath">プロジェクトファイルのパス</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合</exception>
    /// <exception cref="ArgumentException">projectFilePathが空または不正な場合</exception>
    bool HasAutoSaveData(string projectFilePath);

    /// <summary>
    /// 自動保存ファイルからプロジェクトを読み込み、指定したプロジェクトファイルの未保存の変更として開く。
    /// 読み込んだ後も自動保存ファイルは残す。
    /// </summary>
    /// <param name="projectFilePath">自動保存データのもとになったプロジェクトファイルのパス</param>
    /// <param name="discardUnsavedChanges">現在のプロジェクトに未保存の変更があっても破棄する場合true</param>
    /// <param name="cancellationToken">開始前と状態を切り替える前に確認するトークン</param>
    /// <returns>読み込めなかったタイムラインなどの警告の一覧。問題がなければ空</returns>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、未保存の変更がありdiscardUnsavedChangesがfalseの場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentException">projectFilePathが空または不正な場合</exception>
    /// <exception cref="FileNotFoundException">自動保存ファイルが存在しない場合</exception>
    /// <exception cref="InvalidDataException">自動保存ファイルの内容が不正な場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task<IReadOnlyList<string>> RestoreAutoSaveAsync(
        string projectFilePath,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定したプロジェクトファイルの自動保存ファイルを削除する。存在しない場合は何もしない。
    /// </summary>
    /// <param name="projectFilePath">プロジェクトファイルのパス</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentException">projectFilePathが空または不正な場合</exception>
    void DeleteAutoSaveData(string projectFilePath);
}

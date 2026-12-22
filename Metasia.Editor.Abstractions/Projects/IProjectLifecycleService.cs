using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Metasia.Editor.Abstractions.Projects;

/// <summary>
/// プラグインがプロジェクトの新規作成、読み込み、保存を行うためのAPI。
/// 状態はエディタのUIスレッドで更新されるため、すべてのメンバーをUIスレッドから呼ぶ。
/// 同時に呼ばれた処理はホストが順番に実行する。
/// </summary>
public interface IProjectLifecycleService
{
    /// <summary>
    /// 現在のプロジェクトのファイルパス。未保存またはプロジェクトが開かれていない場合はnull。
    /// </summary>
    string? CurrentProjectFilePath { get; }

    /// <summary>
    /// 保存されていない変更があるか。プロジェクトが開かれていない場合はfalse。
    /// </summary>
    bool IsDirty { get; }

    /// <summary>
    /// 新しいプロジェクトを作成し、現在のプロジェクトと置き換える。
    /// 作成後のプロジェクトは、<see cref="NewProjectOptions.FilePath"/>がnullなら未保存の状態になる。
    /// </summary>
    /// <param name="options">作成するプロジェクトの設定</param>
    /// <param name="discardUnsavedChanges">現在のプロジェクトに未保存の変更があっても破棄する場合true</param>
    /// <param name="cancellationToken">開始前と状態を切り替える前に確認するトークン</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、未保存の変更がありdiscardUnsavedChangesがfalseの場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentNullException">optionsがnullの場合</exception>
    /// <exception cref="ArgumentException">設定値が範囲外の場合、音声レイアウトが未対応の場合、またはファイルパスが不正な場合</exception>
    /// <exception cref="DirectoryNotFoundException">FilePathの親ディレクトリが存在しない場合</exception>
    /// <exception cref="IOException">FilePathにファイルがすでに存在する場合、または作成したファイルを保存できない場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task CreateNewProjectAsync(
        NewProjectOptions options,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定したプロジェクトファイルを読み込み、現在のプロジェクトと置き換える。
    /// 読み込みに失敗した場合は現在のプロジェクトを変更しない。
    /// </summary>
    /// <param name="filePath">読み込むプロジェクトファイルのパス</param>
    /// <param name="discardUnsavedChanges">現在のプロジェクトに未保存の変更があっても破棄する場合true</param>
    /// <param name="cancellationToken">開始前と状態を切り替える前に確認するトークン</param>
    /// <returns>読み込めなかったタイムラインなどの警告の一覧。問題がなければ空</returns>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、未保存の変更がありdiscardUnsavedChangesがfalseの場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentException">filePathが空または不正な場合</exception>
    /// <exception cref="FileNotFoundException">指定したファイルが存在しない場合</exception>
    /// <exception cref="IOException">ファイルを読み込めない場合</exception>
    /// <exception cref="InvalidDataException">プロジェクトファイルの内容が不正な場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task<IReadOnlyList<string>> OpenProjectAsync(
        string filePath,
        bool discardUnsavedChanges = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 現在のプロジェクトを<see cref="CurrentProjectFilePath"/>へ保存し、未保存の変更を解消する。
    /// </summary>
    /// <param name="cancellationToken">開始前と書き込みを始める前に確認するトークン</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、プロジェクトが開かれていない場合、保存先が決まっていない場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="IOException">ファイルを書き込めない場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task SaveProjectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 現在のプロジェクトを指定したパスへ保存し、保存先をそのパスへ変更する。
    /// 保存に失敗した場合は保存先と未保存の変更を変更しない。
    /// 相対メディアパスの解決基準は新しいプロジェクトのディレクトリになる。
    /// </summary>
    /// <param name="filePath">保存先のプロジェクトファイルのパス</param>
    /// <param name="overwrite">保存先にファイルがすでに存在する場合上書きするならtrue</param>
    /// <param name="cancellationToken">開始前と書き込みを始める前に確認するトークン</param>
    /// <exception cref="InvalidOperationException">UIスレッド以外から呼んだ場合、プロジェクトが開かれていない場合、または編集コールバック内から呼んだ場合</exception>
    /// <exception cref="ArgumentException">filePathが空または不正な場合</exception>
    /// <exception cref="DirectoryNotFoundException">保存先の親ディレクトリが存在しない場合</exception>
    /// <exception cref="IOException">overwriteがfalseで保存先にファイルがすでに存在する場合、またはファイルを書き込めない場合</exception>
    /// <exception cref="OperationCanceledException">cancellationTokenがキャンセルされた場合</exception>
    Task SaveProjectAsAsync(
        string filePath,
        bool overwrite = false,
        CancellationToken cancellationToken = default);
}

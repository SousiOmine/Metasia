using System;

namespace Metasia.Editor.Models.EditCommands;

/// <summary>
/// 戻る進むの履歴を管理する。履歴へ登録する前の検証は呼び出し側のEditSessionが行う。
/// </summary>
internal interface IEditCommandManager
{
    /// <summary>
    /// Undoできるかどうか
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Redoできるかどうか
    /// </summary>
    bool CanRedo { get; }

    /// <summary>
    /// 取り消されていないプレビューがあるかどうか
    /// </summary>
    bool HasPreview { get; }

    /// <summary>
    /// コマンドが実行されたときに発火する
    /// </summary>
    event EventHandler<IEditCommand> CommandExecuted;

    /// <summary>
    /// プレビューに反映するためのコマンドが実行されたときに発火する
    /// </summary>
    event EventHandler<IEditCommand> CommandPreviewExecuted;

    /// <summary>
    /// Undoが実行されたときに発火する
    /// </summary>
    event EventHandler<IEditCommand> CommandUndone;

    /// <summary>
    /// Redoが実行されたときに発火する
    /// </summary>
    event EventHandler<IEditCommand> CommandRedone;

    /// <summary>
    /// コマンドを実行して履歴へ積む
    /// </summary>
    void Execute(IEditCommand command);

    /// <summary>
    /// プレビューに反映するためのコマンドを実行する
    /// </summary>
    void PreviewExecute(IEditCommand command);

    /// <summary>
    /// 直前のコマンドをUndoする
    /// </summary>
    void Undo();

    /// <summary>
    /// Undoしたコマンドを再実行する
    /// </summary>
    void Redo();

    /// <summary>
    /// 履歴をクリアする
    /// </summary>
    void Clear();

    /// <summary>
    /// プレビューをキャンセルする
    /// </summary>
    void CancelPreview();
}

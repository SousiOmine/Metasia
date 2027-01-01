using System;

namespace Metasia.Editor.Models.EditCommands;

/// <summary>
/// 戻る進むの履歴を管理する。履歴へ登録する前の検証は呼び出し側のEditSessionが行う。
/// </summary>
internal interface IEditCommandManager
{
    bool CanUndo { get; }
    bool CanRedo { get; }
    bool HasPreview { get; }

    event EventHandler<IEditCommand> CommandExecuted;
    event EventHandler<IEditCommand> CommandPreviewExecuted;
    event EventHandler<IEditCommand> CommandUndone;
    event EventHandler<IEditCommand> CommandRedone;

    void Execute(IEditCommand command);
    void PreviewExecute(IEditCommand command);
    void Undo();
    void Redo();
    void Clear();
    void CancelPreview();
}

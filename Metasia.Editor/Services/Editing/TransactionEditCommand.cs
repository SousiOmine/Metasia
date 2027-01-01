using System;
using System.Collections.Generic;
using Metasia.Editor.Models.EditCommands;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// 1回のEditで登録された複数の編集コマンドを1つの履歴として扱うコマンド。
/// 各コマンドはEditSessionがすでに実行済みのため、履歴へ登録するときの初回Executeは何もしない。
/// Redoで再度Executeされたときは、すべてのコマンドを先頭から実行し直す。
/// 途中のコマンドが失敗した場合は、実行済みの変更を逆順に戻してから例外を呼び出し元へ返す。
/// Undoの途中で失敗した場合は、Undo済みのコマンドを逆順に再実行して元の状態へ戻してから例外を呼び出し元へ返す。
/// </summary>
internal sealed class TransactionEditCommand : IEditCommand
{
    private readonly IReadOnlyList<IEditCommand> _commands;
    private readonly string _description;
    private bool _isRegistered;

    public TransactionEditCommand(IReadOnlyList<IEditCommand> commands, string description)
    {
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _description = description ?? throw new ArgumentNullException(nameof(description));
    }

    public string Description => _description;

    public void Execute()
    {
        if (!_isRegistered)
        {
            _isRegistered = true;
            return;
        }

        // 各コマンドは途中で失敗したときもUndoで適用済みの変更を戻せるため、失敗したコマンド自身も戻す対象に含める
        int completed = 0;
        try
        {
            for (int i = 0; i < _commands.Count; i++)
            {
                completed = i + 1;
                _commands[i].Execute();
            }
        }
        catch
        {
            UndoCompleted(completed);
            throw;
        }
    }

    public void Undo()
    {
        int undone = 0;
        try
        {
            for (int i = _commands.Count - 1; i >= 0; i--)
            {
                _commands[i].Undo();
                undone++;
            }
        }
        catch
        {
            RedoUndone(undone);
            throw;
        }
    }

    private void UndoCompleted(int completedCount)
    {
        for (int i = completedCount - 1; i >= 0; i--)
        {
            try
            {
                _commands[i].Undo();
            }
            catch
            {
                // ロールバック中は残りのコマンドも戻すことを優先し、最初の例外を呼び出し元へ返す
            }
        }
    }

    private void RedoUndone(int undoneCount)
    {
        int lastIndex = _commands.Count - 1;
        for (int i = lastIndex - undoneCount + 1; i <= lastIndex; i++)
        {
            try
            {
                _commands[i].Execute();
            }
            catch
            {
                // ロールバック中は残りのコマンドも戻すことを優先し、最初の例外を呼び出し元へ返す
            }
        }
    }
}

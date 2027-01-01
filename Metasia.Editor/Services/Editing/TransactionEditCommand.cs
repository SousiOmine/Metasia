using System;
using System.Collections.Generic;
using Metasia.Editor.Models.EditCommands;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// 1回のEditで登録された複数の編集コマンドを1つの履歴として扱う。
/// 初回のExecuteはEditSessionが実行済みなので何もせず、RedoのExecuteとUndoは途中で失敗した変更を戻してから例外を投げる。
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
            }
        }
    }
}

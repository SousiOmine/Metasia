using System.Collections.Generic;
using Metasia.Editor.Abstractions.EditCommands;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// 1回のEditで登録された複数の編集コマンドを1つの履歴として扱うコマンド。
/// 各コマンドはEditSessionがすでに実行済みのため、履歴へ登録するときの初回Executeは何もしない。
/// Redoで再度Executeされたときは、すべてのコマンドを実行し直す。
/// </summary>
internal sealed class TransactionEditCommand : IEditCommand
{
    private readonly IReadOnlyList<IEditCommand> _commands;
    private readonly string _description;
    private bool _isRegistered;

    public TransactionEditCommand(IReadOnlyList<IEditCommand> commands, string description)
    {
        _commands = commands;
        _description = description;
    }

    public string Description => _description;

    public void Execute()
    {
        if (!_isRegistered)
        {
            _isRegistered = true;
            return;
        }

        for (int i = 0; i < _commands.Count; i++)
        {
            _commands[i].Execute();
        }
    }

    public void Undo()
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
        {
            _commands[i].Undo();
        }
    }
}

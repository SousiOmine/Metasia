using System;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// <see cref="IEditingService"/>の実装。
/// 1回のEditで受け付けた操作はその場で実行して記録し、終了時に1つの履歴として<see cref="IEditCommandManager"/>へ登録する。
/// </summary>
public sealed class EditingService : IEditingService
{
    private readonly IEditCommandManager _editCommandManager;
    private readonly IProjectState _projectState;
    private EditSession? _currentSession;

    public EditingService(IEditCommandManager editCommandManager, IProjectState projectState)
    {
        _editCommandManager = editCommandManager;
        _projectState = projectState;
    }

    public bool CanUndo => _editCommandManager.CanUndo;

    public bool CanRedo => _editCommandManager.CanRedo;

    public void Edit(string description, Action<IEditSession> edit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(edit);

        // 入れ子のEditは外側のセッションへまとめ、1回のUndoに含める
        if (_currentSession is not null)
        {
            int checkpoint = _currentSession.CommandCount;
            try
            {
                edit(_currentSession);
            }
            catch
            {
                _currentSession.RollbackTo(checkpoint);
                throw;
            }
            return;
        }

        _editCommandManager.CancelPreview();

        var session = new EditSession(_projectState);
        _currentSession = session;
        try
        {
            edit(session);
        }
        catch
        {
            session.RollbackTo(0);
            throw;
        }
        finally
        {
            session.Close();
            _currentSession = null;
        }

        if (session.Commands.Count == 0)
        {
            return;
        }

        _editCommandManager.Execute(new TransactionEditCommand(session.Commands, description));
    }

    public void Undo()
    {
        _editCommandManager.Undo();
    }

    public void Redo()
    {
        _editCommandManager.Redo();
    }
}

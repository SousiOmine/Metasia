using System;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// <see cref="IEditingService"/>の実装。
/// 1回のEditで受け付けた操作はその場で実行して記録し、終了時に1つの履歴として<see cref="IEditCommandManager"/>へ登録する。
/// UIスレッド以外から編集メソッドを呼ぶとInvalidOperationExceptionを投げる。
/// </summary>
public sealed class EditingService : IEditingService
{
    private readonly IEditCommandManager _editCommandManager;
    private readonly IProjectState _projectState;
    private readonly TypeRegistry _typeRegistry;
    private readonly Func<bool> _isOnUiThread;
    private EditSession? _currentSession;

    public EditingService(
        IEditCommandManager editCommandManager,
        IProjectState projectState,
        TypeRegistry typeRegistry,
        Func<bool>? isOnUiThread = null)
    {
        _editCommandManager = editCommandManager;
        _projectState = projectState;
        _typeRegistry = typeRegistry;
        _isOnUiThread = isOnUiThread ?? DefaultIsOnUiThread;
    }

    public bool CanUndo => _editCommandManager.CanUndo;

    public bool CanRedo => _editCommandManager.CanRedo;

    public event Action? EditApplied;

    public event Action? PreviewApplied;

    public event Action? Undone;

    public event Action? Redone;

    public void Edit(string description, Action<IEditSession> edit)
    {
        EnsureOnUiThread();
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

        var session = new EditSession(_projectState, _typeRegistry);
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
        EditApplied?.Invoke();
    }

    public void PreviewEdit(string description, Action<IEditSession> edit)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(edit);

        _editCommandManager.CancelPreview();

        var session = new EditSession(_projectState, _typeRegistry);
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
        }

        if (session.Commands.Count == 0)
        {
            return;
        }

        _editCommandManager.PreviewExecute(new TransactionEditCommand(session.Commands, description));
        PreviewApplied?.Invoke();
    }

    public void CancelPreview()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        _editCommandManager.CancelPreview();
    }

    public void Undo()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        if (!_editCommandManager.CanUndo)
        {
            return;
        }
        _editCommandManager.Undo();
        Undone?.Invoke();
    }

    public void Redo()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        if (!_editCommandManager.CanRedo)
        {
            return;
        }
        _editCommandManager.Redo();
        Redone?.Invoke();
    }

    public void ClearHistory()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        _editCommandManager.CancelPreview();
        _editCommandManager.Clear();
    }

    private void EnsureNotEditing()
    {
        if (_currentSession is not null)
        {
            throw new InvalidOperationException("Editのコールバック内では呼び出せません。");
        }
    }

    private void EnsureOnUiThread()
    {
        if (!_isOnUiThread())
        {
            throw new InvalidOperationException("編集APIはUIスレッドから呼び出してください。");
        }
    }

    private static bool DefaultIsOnUiThread()
    {
        // アプリ起動前やヘッドレスのテストではAvaloniaのApplicationが存在しないため、その場合は通す
        return Application.Current is null || Dispatcher.UIThread.CheckAccess();
    }
}

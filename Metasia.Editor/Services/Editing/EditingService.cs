using System;
using Avalonia;
using Avalonia.Threading;
using Metasia.Core.Xml;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Services.Editing;

/// <summary>
/// <see cref="IEditingService"/>の実装。
/// 1回のEditで受け付けた操作はその場で実行して記録し、終了時に1つの履歴として<see cref="IEditCommandManager"/>へ登録する。
/// UIスレッド以外から編集メソッドを呼ぶとInvalidOperationExceptionを投げる。
/// </summary>
internal sealed class EditingService : IEditingService
{
    private readonly IEditCommandManager _editCommandManager;
    private readonly IProjectState _projectState;
    private readonly TypeRegistry _typeRegistry;
    private readonly Func<bool> _isOnUiThread;
    private EditSession? _currentSession;
    private bool _hasPreview;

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

    /// <summary>
    /// Editのコールバックを実行中かどうか。プラグイン向けのプロジェクト操作で呼び出しを拒否するために使う。
    /// </summary>
    internal bool IsEditing => _currentSession is not null;

    /// <summary>
    /// プレビュー編集が適用中かどうか。自動保存が未確定の状態を書き出さないかの判定に使う。
    /// </summary>
    internal bool IsPreviewActive => _hasPreview;

    public bool CanRedo => _editCommandManager.CanRedo;

    public event EventHandler<EditEventArgs>? EditApplied;

    public event EventHandler<EditEventArgs>? PreviewApplied;

    public event EventHandler<EditEventArgs>? Undone;

    public event EventHandler<EditEventArgs>? Redone;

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
        _hasPreview = false;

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
        EditApplied?.Invoke(this, new EditEventArgs(description));
    }

    public void PreviewEdit(string description, Action<IEditSession> edit)
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(edit);

        _editCommandManager.CancelPreview();
        _hasPreview = false;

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
        _hasPreview = true;
        PreviewApplied?.Invoke(this, new EditEventArgs(description));
    }

    public void CancelPreview()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        _editCommandManager.CancelPreview();
        _hasPreview = false;
    }

    public void Undo()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        if (!_editCommandManager.CanUndo)
        {
            return;
        }
        string description = string.Empty;
        EventHandler<IEditCommand> onUndone = (_, command) => description = command?.Description ?? string.Empty;
        _editCommandManager.CommandUndone += onUndone;
        try
        {
            _editCommandManager.Undo();
        }
        finally
        {
            // プレビューの解除に成功して本体のUndoだけが失敗した場合に備え、コマンド履歴側の状態に合わせる
            _hasPreview = _editCommandManager.HasPreview;
            _editCommandManager.CommandUndone -= onUndone;
        }
        Undone?.Invoke(this, new EditEventArgs(description));
    }

    public void Redo()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        if (!_editCommandManager.CanRedo)
        {
            return;
        }
        string description = string.Empty;
        EventHandler<IEditCommand> onRedone = (_, command) => description = command?.Description ?? string.Empty;
        _editCommandManager.CommandRedone += onRedone;
        try
        {
            _editCommandManager.Redo();
        }
        finally
        {
            _hasPreview = _editCommandManager.HasPreview;
            _editCommandManager.CommandRedone -= onRedone;
        }
        Redone?.Invoke(this, new EditEventArgs(description));
    }

    public void ClearHistory()
    {
        EnsureOnUiThread();
        EnsureNotEditing();
        _editCommandManager.CancelPreview();
        _hasPreview = false;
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

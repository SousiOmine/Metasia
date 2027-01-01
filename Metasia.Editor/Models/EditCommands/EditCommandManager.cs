using System;
using System.Collections.Generic;
using Metasia.Editor.Models.States;

namespace Metasia.Editor.Models.EditCommands
{
    /// <summary>
    /// 戻る進むの履歴を保存する。コマンドの実行とUndoが成功したときだけ、履歴のスタックを動かす。
    /// UndoまたはRedoの途中で例外が発生した場合は、履歴を変更せずに例外を呼び出し元へ返す。
    /// </summary>
    internal sealed class EditCommandManager : IEditCommandManager
    {
        private readonly IProjectState _projectState;
        private readonly Stack<IEditCommand> undoStack = new();
        private readonly Stack<IEditCommand> redoStack = new();

        private IEditCommand? lastPreviewCommand = null;

        public EditCommandManager(IProjectState projectState)
        {
            _projectState = projectState;
        }

        public bool CanUndo => undoStack.Count > 0;
        public bool CanRedo => redoStack.Count > 0;
        public bool HasPreview => lastPreviewCommand is not null;

        public event EventHandler<IEditCommand> CommandExecuted = delegate { };
        public event EventHandler<IEditCommand> CommandPreviewExecuted = delegate { };
        public event EventHandler<IEditCommand> CommandUndone = delegate { };
        public event EventHandler<IEditCommand> CommandRedone = delegate { };

        public void Execute(IEditCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);

            CancelPreview();

            command.Execute();
            undoStack.Push(command);
            redoStack.Clear();

            _projectState.IsDirty = true;
            CommandExecuted?.Invoke(this, command);
        }

        public void PreviewExecute(IEditCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);

            CancelPreview();
            command.Execute();
            lastPreviewCommand = command;
            CommandPreviewExecuted?.Invoke(this, command);
        }

        public void Undo()
        {
            if (undoStack.Count == 0)
            {
                return;
            }

            CancelPreview();
            IEditCommand command = undoStack.Peek();
            command.Undo();
            undoStack.Pop();
            redoStack.Push(command);

            _projectState.IsDirty = true;
            CommandUndone?.Invoke(this, command);
        }

        public void Redo()
        {
            if (redoStack.Count == 0)
            {
                return;
            }

            CancelPreview();
            IEditCommand command = redoStack.Peek();
            command.Execute();
            redoStack.Pop();
            undoStack.Push(command);

            _projectState.IsDirty = true;
            CommandRedone?.Invoke(this, command);
        }

        public void Clear()
        {
            undoStack.Clear();
            redoStack.Clear();
            lastPreviewCommand = null;
            _projectState.IsDirty = false;
        }

        public void CancelPreview()
        {
            if (lastPreviewCommand is null)
            {
                return;
            }

            lastPreviewCommand.Undo();
            lastPreviewCommand = null;
        }
    }
}

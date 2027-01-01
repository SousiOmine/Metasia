namespace Metasia.Editor.Models.EditCommands;

/// <summary>
/// 1つの編集操作を表すコマンド。ExecuteとUndoは検証済みの値をそのまま適用する。
/// </summary>
internal interface IEditCommand
{
    string Description { get; }

    void Execute();

    void Undo();
}

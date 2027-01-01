namespace Metasia.Editor.Models.EditCommands;

/// <summary>
/// 1つの編集操作を表すコマンド。実行とUndoを持ち、履歴から呼ばれる。
/// 検証はEditSessionが履歴へ登録する前に行う。コマンドのExecuteとUndoは検証済みの値をそのまま適用する。
/// </summary>
internal interface IEditCommand
{
    /// <summary>
    /// コマンドが行う編集の説明
    /// </summary>
    string Description { get; }

    /// <summary>
    /// コマンドを実行する
    /// </summary>
    void Execute();

    /// <summary>
    /// 実行した変更を巻き戻す
    /// </summary>
    void Undo();
}

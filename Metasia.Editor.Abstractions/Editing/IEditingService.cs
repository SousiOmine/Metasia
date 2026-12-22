namespace Metasia.Editor.Abstractions.Editing;

/// <summary>
/// プラグインとエディタ本体が共通で使う編集APIの入口。
/// 編集はすべて<see cref="Edit"/>を通して行い、1回の呼び出しが1回のUndoに対応する。
/// 状態はエディタのUIスレッドで更新される。UIスレッド以外からEdit、Undo、Redoを呼ぶとInvalidOperationExceptionを投げる。
/// </summary>
public interface IEditingService
{
    /// <summary>
    /// 編集操作を1つのまとまりとして実行する。
    /// editの中で呼んだ操作はeditが正常に終わったときにまとめて反映される。
    /// editの中で例外が発生した場合は操作を反映せずに例外を再スローする。
    /// 反映の途中で失敗した場合は、反映済みの変更を巻き戻してから例外を再スローする。
    /// 操作が1つも登録されなかった場合は履歴に残らない。
    /// </summary>
    /// <param name="description">Undo履歴に表示する編集の説明</param>
    /// <param name="edit">編集操作を登録するコールバック</param>
    void Edit(string description, Action<IEditSession> edit);

    /// <summary>
    /// Undoできるかどうか
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Redoできるかどうか
    /// </summary>
    bool CanRedo { get; }

    /// <summary>
    /// 直前の編集をUndoする
    /// </summary>
    void Undo();

    /// <summary>
    /// Undoした編集をRedoする
    /// </summary>
    void Redo();
}

using Metasia.Editor.Abstractions.Events;

namespace Metasia.Editor.Abstractions.Editing;

/// <summary>
/// プラグインとエディタ本体が共通で使う編集APIの入口。
/// 編集はEditまたは<see cref="PreviewEdit"/>を通して行い、1回のEditが1回のUndoに対応する。
/// 状態はエディタのUIスレッドで更新される。UIスレッド以外からEdit、PreviewEdit、CancelPreview、ClearHistory、Undo、Redoを呼ぶとInvalidOperationExceptionを投げる。
/// Editのコールバック内からEditを呼ぶと外側のEditにまとめられる。PreviewEdit、CancelPreview、ClearHistory、Undo、RedoはEditのコールバック内では呼べず、InvalidOperationExceptionを投げる。
/// </summary>
public interface IEditingService
{
    /// <summary>
    /// 編集操作を1つのまとまりとして実行する。
    /// editの中で呼んだ操作は呼び出し時に検証して即時に実行し、editが正常に終わるとそのまま確定して履歴に1件として残る。
    /// editの中で例外が発生した場合や、反映の途中で失敗した場合は、実行済みの変更をすべて巻き戻してから例外を再スローする。
    /// editの中でEditを呼んだ場合は外側のEditにまとめる。
    /// 操作が1つも登録されなかった場合は履歴に残らない。
    /// </summary>
    /// <param name="description">Undo履歴に表示する編集の説明</param>
    /// <param name="edit">編集操作を登録するコールバック</param>
    void Edit(string description, Action<IEditSession> edit);

    /// <summary>
    /// 編集中の変更を履歴に残さずにプレビューとして反映する。
    /// すでにプレビュー中の変更があれば取り消してから、editの操作を即時に実行して反映する。
    /// 確定するときはEditを呼ぶ。Editは先にプレビューを取り消してから操作を適用する。
    /// editの中で例外が発生した場合は実行済みの変更を巻き戻してから例外を再スローする。
    /// editが空の場合は履歴にもプレビューにも残らない。
    /// </summary>
    /// <param name="description">プレビューの説明</param>
    /// <param name="edit">編集操作を登録するコールバック</param>
    void PreviewEdit(string description, Action<IEditSession> edit);

    /// <summary>
    /// プレビュー中の変更を取り消す。
    /// </summary>
    void CancelPreview();

    /// <summary>
    /// 編集が確定したときに発生する。<see cref="EditEventArgs.Description"/>に編集の説明を渡す。
    /// </summary>
    event EventHandler<EditEventArgs>? EditApplied;

    /// <summary>
    /// プレビューの編集が適用されたときに発生する。<see cref="EditEventArgs.Description"/>にプレビューの説明を渡す。
    /// </summary>
    event EventHandler<EditEventArgs>? PreviewApplied;

    /// <summary>
    /// Undoされたときに発生する。<see cref="EditEventArgs.Description"/>にUndoした編集の説明を渡す。
    /// </summary>
    event EventHandler<EditEventArgs>? Undone;

    /// <summary>
    /// Redoされたときに発生する。<see cref="EditEventArgs.Description"/>にRedoした編集の説明を渡す。
    /// </summary>
    event EventHandler<EditEventArgs>? Redone;

    /// <summary>
    /// UndoとRedoの履歴を消し、未保存の変更状態を解除する。
    /// </summary>
    void ClearHistory();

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

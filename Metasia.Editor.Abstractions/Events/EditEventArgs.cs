namespace Metasia.Editor.Abstractions.Events;

/// <summary>
/// 編集操作が適用されたときに渡す情報。
/// EditApplied、PreviewApplied、Undone、Redoneで使う。
/// </summary>
public sealed class EditEventArgs : EventArgs
{
    public EditEventArgs(string description)
    {
        Description = description ?? throw new ArgumentNullException(nameof(description));
    }

    /// <summary>
    /// 適用された編集の説明。UndoneとRedoneではUndoまたはRedoした履歴の編集の説明。
    /// 履歴のコマンドから説明を取得できない場合は空文字。
    /// </summary>
    public string Description { get; }
}

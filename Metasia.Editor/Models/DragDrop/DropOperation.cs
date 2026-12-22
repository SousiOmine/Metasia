using System;
using Metasia.Editor.Abstractions.Editing;

namespace Metasia.Editor.Models.DragDrop;

/// <summary>
/// ドロップ時にIEditSessionへ適用する編集内容
/// </summary>
public sealed class DropOperation
{
    public DropOperation(string description, Action<IEditSession> apply)
    {
        Description = description ?? throw new ArgumentNullException(nameof(description));
        Apply = apply ?? throw new ArgumentNullException(nameof(apply));
    }

    /// <summary>
    /// Undo履歴に表示する編集の説明
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// セッションへ適用する処理
    /// </summary>
    public Action<IEditSession> Apply { get; }
}

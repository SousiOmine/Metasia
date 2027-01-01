namespace Metasia.Editor.Abstractions.Notification;

/// <summary>
/// 画面へ通知を表示するサービス。任意のスレッドから呼べる。
/// イベントはShow、Remove、Clearを呼んだスレッドで発生するため、UIスレッドで扱う場合は購読側でディスパッチする。
/// </summary>
public interface INotificationService
{
    /// <summary>保持している通知の一覧。通知の表示が消えただけでは削除されず、RemoveかClearを呼ぶまで残る。</summary>
    IReadOnlyList<NotificationItem> Notifications { get; }

    /// <summary>通知が追加されたときに発生する。</summary>
    event EventHandler<NotificationItem>? NewNotification;
    /// <summary>通知が削除されたときに発生する。</summary>
    event EventHandler<NotificationItem>? NotificationRemoved;

    /// <summary>通知を表示する。onClickを指定すると、通知のクリック時に呼ばれる。</summary>
    void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, Action? onClick = null);
    /// <summary>情報の通知を表示する。</summary>
    void ShowInfo(string title, string message, Action? onClick = null);
    /// <summary>成功の通知を表示する。</summary>
    void ShowSuccess(string title, string message, Action? onClick = null);
    /// <summary>警告の通知を表示する。</summary>
    void ShowWarning(string title, string message, Action? onClick = null);
    /// <summary>エラーの通知を表示する。</summary>
    void ShowError(string title, string message, Action? onClick = null);
    /// <summary>指定した通知を削除する。</summary>
    void Remove(NotificationItem notification);
    /// <summary>表示中の通知をすべて削除する。</summary>
    void Clear();
}

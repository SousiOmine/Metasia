namespace Metasia.Editor.Abstractions.Notification;

/// <summary>
/// 画面に表示する通知1件分の情報。
/// </summary>
public class NotificationItem
{
    /// <summary>通知を識別するID。</summary>
    public Guid Id { get; } = Guid.NewGuid();
    /// <summary>通知の見出し。</summary>
    public string Title { get; }
    /// <summary>通知の本文。</summary>
    public string Message { get; }
    /// <summary>通知の種類。</summary>
    public NotificationSeverity Severity { get; }
    /// <summary>通知を作った日時。通知を生成したときの値。</summary>
    public DateTime Timestamp { get; } = DateTime.Now;
    /// <summary>通知がクリックされたときにUIスレッドで呼ばれる処理。設定されていない場合はnull。</summary>
    public Action? OnClick { get; }

    /// <summary>
    /// 通知を作成する。titleとmessageはnullにできない。
    /// </summary>
    public NotificationItem(string title, string message, NotificationSeverity severity, Action? onClick = null)
    {
        Title = title ?? throw new ArgumentNullException(nameof(title));
        Message = message ?? throw new ArgumentNullException(nameof(message));
        Severity = severity;
        OnClick = onClick;
    }
}

namespace Metasia.Editor.ViewModels.Dialogs;

/// <summary>
/// 確認ダイアログのボタンの押下結果。
/// </summary>
public enum ConfirmDialogResult
{
    Cancel = 0,
    Primary = 1,
    Secondary = 2,
}

/// <summary>
/// 確認ダイアログに表示する内容。
/// </summary>
/// <param name="Title">ウィンドウのタイトル</param>
/// <param name="Message">表示する本文</param>
/// <param name="PrimaryButtonText">1つ目のボタンの文字</param>
/// <param name="SecondaryButtonText">2つ目のボタンの文字</param>
/// <param name="CancelButtonText">キャンセルボタンの文字</param>
public sealed record ConfirmRequest(
    string Title,
    string Message,
    string PrimaryButtonText,
    string SecondaryButtonText,
    string CancelButtonText);

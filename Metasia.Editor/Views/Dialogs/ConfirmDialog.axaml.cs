using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Metasia.Editor.ViewModels.Dialogs;

namespace Metasia.Editor.Views.Dialogs;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
    }

    public ConfirmDialog(
        string title,
        string message,
        string primaryButtonText = "保存",
        string secondaryButtonText = "保存しない",
        string cancelButtonText = "キャンセル")
        : this()
    {
        Title = title;
        MessageText.Text = message;
        SaveButton.Content = primaryButtonText;
        DontSaveButton.Content = secondaryButtonText;
        CancelButton.Content = cancelButtonText;
    }

    /// <summary>
    /// 指定したウィンドウを親にして確認ダイアログを表示する。
    /// </summary>
    public static Task<ConfirmDialogResult> ShowAsync(Window owner, ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(request);

        var dialog = new ConfirmDialog(
            request.Title,
            request.Message,
            request.PrimaryButtonText,
            request.SecondaryButtonText,
            request.CancelButtonText);
        return dialog.ShowDialog<ConfirmDialogResult>(owner);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        Close(ConfirmDialogResult.Primary);
    }

    private void OnDontSaveClick(object? sender, RoutedEventArgs e)
    {
        Close(ConfirmDialogResult.Secondary);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(ConfirmDialogResult.Cancel);
    }
}

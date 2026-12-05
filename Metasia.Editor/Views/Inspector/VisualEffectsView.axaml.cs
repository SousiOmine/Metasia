using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Services.Logging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Metasia.Core.Objects;
using Metasia.Editor.ViewModels.Inspector;
using Metasia.Editor.Views.Dialogs;

namespace Metasia.Editor.Views.Inspector;

public partial class VisualEffectsView : UserControl
{
    private VisualEffectsViewModel? _viewModel;
    private IDisposable? _newObjectSelectHandlerDisposable;
    public VisualEffectsView()
    {
        InitializeComponent();

        this.DataContextChanged += (sender, args) =>
        {
            if (DataContext is VisualEffectsViewModel viewModel)
            {
                _viewModel = viewModel;
                _newObjectSelectHandlerDisposable?.Dispose();
                _newObjectSelectHandlerDisposable = _viewModel.NewObjectSelectInteraction.RegisterHandler(async interaction =>
                {
                    if (TopLevel.GetTopLevel(this) is not Window ownerWindow)
                    {
                        AppLogging.For<VisualEffectsView>().LogWarning("NewObjectSelectWindowを開くためのウィンドウが見つかりませんでした。");
                        interaction.SetOutput(null);
                        return;
                    }

                    var dialog = new NewObjectSelectWindow()
                    {
                        DataContext = interaction.Input
                    };
                    var result = await dialog.ShowDialog<IMetasiaObject?>(ownerWindow);
                    interaction.SetOutput(result);
                });
            }
            else
            {
                _newObjectSelectHandlerDisposable?.Dispose();
                _newObjectSelectHandlerDisposable = null;
                _viewModel = null;
            }
        };
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
    }
}

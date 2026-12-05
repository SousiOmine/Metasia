using System;
using Avalonia.Controls;
using Metasia.Editor.ViewModels.Inspector.Properties;

namespace Metasia.Editor.Views.Inspector.Properties;

public partial class MetaFontParamPropertyView : UserControl
{
    public MetaFontParamPropertyView()
    {
        InitializeComponent();
        FontComboBox.DropDownOpened += OnFontComboBoxDropDownOpened;
    }

    private void OnFontComboBoxDropDownOpened(object? sender, EventArgs e)
    {
        if (DataContext is not MetaFontParamPropertyViewModel viewModel)
        {
            return;
        }

        int selectedIndex = viewModel.RefreshFontList();
        if (selectedIndex >= 0)
        {
            FontComboBox.SelectedIndex = selectedIndex;
        }
    }
}

using Avalonia.Controls;
using Avalonia.Input;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App.Views;

public partial class FontsView : UserControl
{
    public FontsView()
    {
        this.InitializeComponent();
    }

    private void OnOptionEntered(object? sender, PointerEventArgs e) =>
        this.Preview.HighlightedFiles = ((sender as Control)?.DataContext as VariantOptionViewModel)?.WindowFiles;

    private void OnOptionExited(object? sender, PointerEventArgs e) => this.Preview.HighlightedFiles = null;
}

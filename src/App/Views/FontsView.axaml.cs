using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App.Views;

public partial class FontsView : UserControl
{
    public FontsView()
    {
        this.InitializeComponent();
    }

    private void OnScenePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (this.DataContext is not FontsViewModel viewModel || sender is not Control host)
        {
            return;
        }

        // The point is in the host's own 1920x1080 space, whatever the Viewbox scale is.
        var point = e.GetPosition(host);
        viewModel.ZoomAt(point.X, point.Y);
    }

    private void OnZoomedImagePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        (this.DataContext as FontsViewModel)?.CloseZoom();
    }

    private void OnCloseZoomClick(object? sender, RoutedEventArgs e)
    {
        (this.DataContext as FontsViewModel)?.CloseZoom();
    }
}

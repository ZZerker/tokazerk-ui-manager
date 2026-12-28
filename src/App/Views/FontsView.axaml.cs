using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App.Views;

public partial class FontsView : UserControl
{
    private readonly DispatcherTimer playTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public FontsView()
    {
        this.InitializeComponent();
        this.playTimer.Tick += this.OnPlayTick;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        this.playTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        this.playTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private async void OnPlayTick(object? sender, EventArgs e)
    {
        if (this.DataContext is FontsViewModel viewModel)
        {
            await viewModel.PlayAsync(this.playTimer.Interval);
        }
    }

    private void OnScenePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (this.DataContext is not FontsViewModel viewModel || sender is not Control host)
        {
            return;
        }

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

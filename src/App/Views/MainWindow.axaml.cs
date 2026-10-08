using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace TokaZerkUIConfig.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        this.InitializeComponent();
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            this.ToggleMaximized();
            return;
        }

        this.BeginMoveDrag(e);
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs e)
    {
        this.ToggleMaximized();
    }

    private void ToggleMaximized()
    {
        this.WindowState = this.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e)
    {
        this.WindowState = WindowState.Minimized;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        this.Close();
    }
}

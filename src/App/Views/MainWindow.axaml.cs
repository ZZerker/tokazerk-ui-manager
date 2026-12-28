using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace TokaZerkUIConfig.App.Views;

public partial class MainWindow : Window
{
    private const string DISCORD_INVITE = "https://discord.gg/trDNhkN6Qn";

    public MainWindow()
    {
        this.InitializeComponent();
    }

    private async void OnDiscordClick(object? sender, RoutedEventArgs e)
    {
        await this.Launcher.LaunchUriAsync(new Uri(DISCORD_INVITE));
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

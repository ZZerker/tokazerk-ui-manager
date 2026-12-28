using Avalonia;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        LauncherTask.IsRequested(args) ? LauncherTask.RunRequested(args) : BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}

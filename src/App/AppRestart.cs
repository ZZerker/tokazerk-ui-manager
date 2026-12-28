using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls.ApplicationLifetimes;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App;

internal static class AppRestart
{
    private const string EXECUTABLE_NAME = "TokaZerkUIManager";

    public static bool CanElevate =>
        OperatingSystem.IsWindows()
        && !Environment.IsPrivilegedProcess
        && Path.GetFileNameWithoutExtension(Environment.ProcessPath)?.StartsWith(EXECUTABLE_NAME, StringComparison.OrdinalIgnoreCase) == true;

    // Started from the debugger the running program is dotnet.exe, which an update would replace.
    public static bool IsDevelopmentBuild { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, EXECUTABLE_NAME + ".dll"));

    // Without the restart check a wrong version number would update forever.
    public static bool CanUpdateItself =>
        !IsDevelopmentBuild
        &&!Environment.GetCommandLineArgs().Contains(ISelfUpdater.RESTART_ARGUMENT);

    public static bool TryElevate()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Win32Exception)
        {
            return false;
        }

        Exit();
        return true;
    }

    // The program file is already replaced here. A normal shutdown would load more code from it and crash.
    public static void ExitAfterUpdate() => Environment.Exit(0);

    private static void Exit() =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
}

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Abstractions;
using System.Runtime.InteropServices;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

// The launcher lives in Program Files. Only this copy step runs with administrator rights, in a second process without a window.
public static class LauncherTask
{
    private const string ARGUMENT = "--launcher-maps";
    private const string EXECUTABLE_NAME = "TokaZerkUIManager";
    private const int PROBLEM_EXIT_CODE = 1000;
    private const int ERROR_CANCELLED = 1223;

    private static readonly InstallProblem[] KnownProblems =
    [
        InstallProblem.LauncherNotFound(),
        InstallProblem.LauncherRunning(),
        InstallProblem.LauncherOriginalsMissing(),
    ];

    public static bool IsRequested(string[] args) => args.Length is 2 or 4 && args[0] == ARGUMENT;

    public static int RunRequested(string[] args)
    {
        try
        {
            Execute(new FileSystem(), args[1], args.Length == 4 ? args[2] : null, args.Length == 4 ? args[3] : null);
            return 0;
        }
        catch (InstallProblemException ex)
        {
            return PROBLEM_EXIT_CODE + (int)ex.Problem.Code;
        }
        catch (Exception ex)
        {
            return ex.HResult;
        }
    }

    public static void Execute(IFileSystem fileSystem, string launcherRoot, string? sourceFolder, string? tag)
    {
        if (LauncherIsRunning())
        {
            throw new InstallProblemException(InstallProblem.LauncherRunning());
        }

        var installer = new LauncherMapInstaller(fileSystem);
        if (sourceFolder is null || tag is null)
        {
            installer.Restore(launcherRoot);
        }
        else
        {
            installer.Install(launcherRoot, sourceFolder, tag);
        }
    }

    public static bool LauncherIsRunning()
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(LauncherMapInstaller.LAUNCHER_FILE));
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

    public static async Task RunElevatedAsync(string launcherRoot, string? sourceFolder, string? tag)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        if (Path.GetFileNameWithoutExtension(start.FileName)?.StartsWith(EXECUTABLE_NAME, StringComparison.OrdinalIgnoreCase) != true)
        {
            start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        }

        foreach (var argument in sourceFolder is null || tag is null ? [ARGUMENT, launcherRoot] : new[] { ARGUMENT, launcherRoot, sourceFolder, tag })
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start) ?? throw new InvalidOperationException("The helper did not start");
            await process.WaitForExitAsync().ConfigureAwait(false);
            ThrowOnFailure(process.ExitCode);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            throw new InstallProblemException(InstallProblem.LauncherRightsDeclined(), ex);
        }
    }

    public static void ThrowOnFailure(int exitCode)
    {
        if (exitCode == 0)
        {
            return;
        }

        if (KnownProblems.FirstOrDefault(problem => PROBLEM_EXIT_CODE + (int)problem.Code == exitCode) is { } known)
        {
            throw new InstallProblemException(known);
        }

        throw Marshal.GetExceptionForHR(exitCode) ?? new InvalidOperationException($"The helper ended with {exitCode}");
    }
}

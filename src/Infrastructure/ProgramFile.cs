namespace TokaZerkUIConfig.Infrastructure;

/// <summary>The file the user started. An AppImage runs from a read-only mount, so there it is not the running executable.</summary>
public static class ProgramFile
{
    public static string Path => Find(Environment.ProcessPath, AppDir, AppImage);

    public static bool IsAppImage => RunsFromAppImage(Environment.ProcessPath, AppDir, AppImage);

    private static string? AppDir => Environment.GetEnvironmentVariable("APPDIR");

    private static string? AppImage => Environment.GetEnvironmentVariable("APPIMAGE");

    public static string Find(string? processPath, string? appDir, string? appImage) =>
        RunsFromAppImage(processPath, appDir, appImage)
            ? appImage!
            : processPath ?? throw new InvalidOperationException("The running executable path is unknown");

    // Programs started by another AppImage inherit its variables. Only the mount path proves that they are ours.
    public static bool RunsFromAppImage(string? processPath, string? appDir, string? appImage) =>
        !string.IsNullOrEmpty(appImage)
        && !string.IsNullOrEmpty(appDir)
        && processPath?.StartsWith(appDir.TrimEnd('/') + "/", StringComparison.Ordinal) == true;
}

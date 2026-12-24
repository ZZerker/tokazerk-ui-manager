using System.IO.Abstractions;

namespace TokaZerkUIConfig.Infrastructure;

public static class ConfigPaths
{
    public const string BACKUP_DIR = "tokazerk_config/backup";
    public const string SETTINGS_FILE = "tokazerk_config/settings.json";

    private const string APP_DIRECTORY_NAME = "TokaZerkUIConfig";

    public static string? ToolDirectory(IFileSystem fileSystem, LocatorEnvironment environment)
    {
        var basePath = environment.IsWindows ? environment.AppData : environment.Home;
        if (string.IsNullOrWhiteSpace(basePath))
        {
            return null;
        }

        return environment.IsWindows
            ? fileSystem.Path.Combine(basePath, APP_DIRECTORY_NAME)
            : fileSystem.Path.Combine(basePath, ".config", APP_DIRECTORY_NAME);
    }
}

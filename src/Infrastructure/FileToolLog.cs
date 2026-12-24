using System.Globalization;
using System.IO.Abstractions;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class FileToolLog(IFileSystem fileSystem, LocatorEnvironment environment) : IToolLog
{
    private const string FILE_NAME = "log.txt";
    private const long MAX_BYTES = 1024 * 1024;

    private readonly Lock writeLock = new();

    public string? FilePath => ConfigPaths.ToolDirectory(fileSystem, environment) is { } directory
        ? fileSystem.Path.Combine(directory, FILE_NAME)
        : null;

    public void Write(string message)
    {
        if (this.FilePath is not { } path)
        {
            return;
        }

        try
        {
            lock (this.writeLock)
            {
                fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(path)!);
                if (fileSystem.File.Exists(path) && fileSystem.FileInfo.New(path).Length > MAX_BYTES)
                {
                    fileSystem.File.Move(path, path + ".old", overwrite: true);
                }

                var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                fileSystem.File.AppendAllText(path, $"{time} {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

using System.Globalization;
using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ZipUiArchiveStore(IFileSystem fileSystem, IInstalledUiReader installedUiReader) : IUiArchiveStore
{
    private const string CUSTOM_PREFIX = "custom/";
    private const string BACKUPS_FOLDER = "backups";
    private const string BACKUP_PATTERN = "custom-*.zip";
    private const string OWN_BACKUP_PATTERN = "custom-tokazerk-*.zip";
    private const string STAGING_PREFIX = ".new-";
    private const string REPLACED_PREFIX = ".old-";
    private const string DOWNLOAD_PREFIX = ".download-";
    private const int SWAP_ATTEMPTS = 5;

    private static readonly string[] LeftoverPrefixes = [STAGING_PREFIX, REPLACED_PREFIX, DOWNLOAD_PREFIX, ".maps-", ".warmaps-"];
    private static readonly TimeSpan LeftoverAge = TimeSpan.FromHours(1);

    public async Task<string> ArchiveAsync(string customPath, CancellationToken ct)
    {
        var normalizedCustomPath = this.Normalize(customPath);
        if (!fileSystem.Directory.Exists(normalizedCustomPath))
        {
            throw new DirectoryNotFoundException($"Custom UI directory not found: {normalizedCustomPath}");
        }

        this.RejectLinks(normalizedCustomPath, ct);

        var installedUi = await installedUiReader.ReadAsync(normalizedCustomPath, ct).ConfigureAwait(false);
        var backupsPath = this.EnsureBackupsPath(normalizedCustomPath);
        var suffix = installedUi is { Kind: InstalledUiKind.TokaZerk, Version: not null }
            ? installedUi.Version.Value.ToString()
            : DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
        var baseName = $"custom-{installedUi.Kind.ToString().ToLowerInvariant()}-{suffix}";
        var temporaryPath = fileSystem.Path.Combine(backupsPath, $".{Guid.NewGuid():N}.tmp");

        try
        {
            await ZipFile.CreateFromDirectoryAsync(
                    normalizedCustomPath,
                    temporaryPath,
                    CompressionLevel.Optimal,
                    includeBaseDirectory: false,
                    ct)
                .ConfigureAwait(false);

            var expected = fileSystem.Directory.EnumerateFiles(normalizedCustomPath, "*", SearchOption.AllDirectories).Count();
            using (var archive = ZipFile.OpenRead(temporaryPath))
            {
                if (archive.Entries.Count(entry => !string.IsNullOrEmpty(entry.Name)) != expected)
                {
                    throw new IOException("The backup of the current UI is incomplete");
                }
            }

            for (var number = 1; ; number++)
            {
                var archivePath = fileSystem.Path.Combine(backupsPath, number == 1 ? $"{baseName}.zip" : $"{baseName}-{number}.zip");
                if (!fileSystem.File.Exists(archivePath) && !fileSystem.Directory.Exists(archivePath))
                {
                    fileSystem.File.Move(temporaryPath, archivePath);
                    return archivePath;
                }
            }
        }
        finally
        {
            if (fileSystem.File.Exists(temporaryPath))
            {
                fileSystem.File.Delete(temporaryPath);
            }
        }
    }

    public string CreateDownloadPath(string customPath) =>
        fileSystem.Path.Combine(this.EnsureBackupsPath(this.Normalize(customPath)), $"{DOWNLOAD_PREFIX}{Guid.NewGuid():N}.zip");

    public void DiscardDownload(string downloadPath)
    {
        if (fileSystem.File.Exists(downloadPath))
        {
            fileSystem.File.Delete(downloadPath);
        }
    }

    public string CreateStagingPath(string customPath)
    {
        var backupsPath = this.EnsureBackupsPath(this.Normalize(customPath));
        this.DeleteLeftovers(backupsPath);

        // The extra level keeps temporary files of the map stores inside the staging folder.
        var stagingPath = fileSystem.Path.Combine(backupsPath, $"{STAGING_PREFIX}{Guid.NewGuid():N}", "custom");
        fileSystem.Directory.CreateDirectory(stagingPath);
        return stagingPath;
    }

    public void DiscardStaging(string stagingPath)
    {
        var workspace = fileSystem.Path.GetDirectoryName(stagingPath)!;
        if (fileSystem.Directory.Exists(workspace))
        {
            fileSystem.Directory.Delete(workspace, recursive: true);
        }
    }

    public Task ExtractReleaseAsync(string zipPath, string stagingPath, CancellationToken ct) =>
        Task.Run(() => this.Extract(zipPath, stagingPath, CUSTOM_PREFIX, ct), ct);

    public Task ExtractBackupAsync(string zipPath, string stagingPath, CancellationToken ct) =>
        Task.Run(() => this.Extract(zipPath, stagingPath, string.Empty, ct), ct);

    public Task CopyMapsAsync(string customPath, string stagingPath, CancellationToken ct) =>
        Task.Run(
            () =>
            {
                var source = MapsFolder.FindAll(fileSystem, customPath).FirstOrDefault();
                if (source is null)
                {
                    return;
                }

                var target = MapsFolder.EnsureSingle(fileSystem, stagingPath);
                foreach (var file in fileSystem.Directory.GetFiles(source))
                {
                    ct.ThrowIfCancellationRequested();
                    var name = fileSystem.Path.GetFileName(file);
                    if (name == MapsFolder.MARKER_FILE || MapsFolder.IsMapFile(name))
                    {
                        fileSystem.File.Copy(file, fileSystem.Path.Combine(target, name), overwrite: true);
                    }
                }
            },
            ct);

    public Task SwapAsync(string stagingPath, string customPath) => Task.Run(() => this.Swap(stagingPath, this.Normalize(customPath)));

    public IReadOnlyList<UiBackup> ListBackups(string customPath)
    {
        var backupsPath = this.BackupsPath(this.Normalize(customPath));
        if (!fileSystem.Directory.Exists(backupsPath))
        {
            return [];
        }

        return fileSystem.Directory.GetFiles(backupsPath, BACKUP_PATTERN)
            .Select(path => fileSystem.FileInfo.New(path))
            .OrderByDescending(file => file.LastWriteTime)
            .Select(file => new UiBackup(file.FullName, file.Name, file.LastWriteTime, file.Length))
            .ToArray();
    }

    public void PruneOwnBackups(string customPath, string newestBackupPath)
    {
        foreach (var path in fileSystem.Directory.GetFiles(this.BackupsPath(this.Normalize(customPath)), OWN_BACKUP_PATTERN))
        {
            if (fileSystem.Path.GetFileName(path) != fileSystem.Path.GetFileName(newestBackupPath))
            {
                this.TryDelete(() => fileSystem.File.Delete(path));
            }
        }
    }

    private void Extract(string zipPath, string stagingPath, string prefix, CancellationToken ct)
    {
        var root = this.Normalize(stagingPath);
        var files = 0;
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"The UI archive has an entry outside '{prefix}': {entry.FullName}");
            }

            var target = fileSystem.Path.GetFullPath(fileSystem.Path.Combine(root, entry.FullName[prefix.Length..]));
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (!target.StartsWith(root + fileSystem.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"The UI archive entry is outside the custom directory: {entry.FullName}");
            }

            fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
            files++;
        }

        if (files == 0)
        {
            throw new InvalidDataException("The UI archive contains no files");
        }
    }

    private void Swap(string stagingPath, string customPath)
    {
        string? replacedPath = null;
        if (fileSystem.Directory.Exists(customPath))
        {
            replacedPath = fileSystem.Path.Combine(this.EnsureBackupsPath(customPath), $"{REPLACED_PREFIX}{Guid.NewGuid():N}");
            this.MoveWithRetry(customPath, replacedPath, customPath);
        }

        try
        {
            this.MoveWithRetry(stagingPath, customPath, customPath);
        }
        catch
        {
            if (replacedPath is not null)
            {
                this.MoveWithRetry(replacedPath, customPath, customPath);
            }

            throw;
        }

        if (replacedPath is not null)
        {
            this.TryDelete(() => this.DeleteFolder(replacedPath));
        }
    }

    // Virus scanners and the search index hold new files for a moment.
    private void MoveWithRetry(string source, string target, string shownPath)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                fileSystem.Directory.Move(source, target);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == SWAP_ATTEMPTS)
                {
                    throw new InstallProblemException(InstallProblem.FileInUse(shownPath, ex.ToString()), ex);
                }

                Thread.Sleep(200 * attempt);
            }
        }
    }

    private void DeleteLeftovers(string backupsPath)
    {
        foreach (var path in fileSystem.Directory.GetFileSystemEntries(backupsPath))
        {
            var name = fileSystem.Path.GetFileName(path);
            var isTemporary = LeftoverPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
            if (!isTemporary || fileSystem.File.GetLastWriteTimeUtc(path) > DateTime.UtcNow - LeftoverAge)
            {
                continue;
            }

            this.TryDelete(() =>
            {
                if (fileSystem.Directory.Exists(path))
                {
                    this.DeleteFolder(path);
                }
                else
                {
                    fileSystem.File.Delete(path);
                }
            });
        }
    }

    private void DeleteFolder(string path)
    {
        foreach (var file in fileSystem.Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            var attributes = fileSystem.File.GetAttributes(file);
            if (attributes.HasFlag(FileAttributes.ReadOnly))
            {
                fileSystem.File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
            }
        }

        fileSystem.Directory.Delete(path, recursive: true);
    }

    private void TryDelete(Action delete)
    {
        try
        {
            delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void RejectLinks(string customPath, CancellationToken ct)
    {
        var pending = new Stack<string>();
        pending.Push(customPath);
        while (pending.TryPop(out var path))
        {
            ct.ThrowIfCancellationRequested();
            var attributes = fileSystem.File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new InstallProblemException(InstallProblem.LinkedFolder(path));
            }

            if (attributes.HasFlag(FileAttributes.Directory))
            {
                foreach (var entry in fileSystem.Directory.EnumerateFileSystemEntries(path))
                {
                    pending.Push(entry);
                }
            }
        }
    }

    private string Normalize(string customPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customPath);
        return fileSystem.Path.GetFullPath(customPath).TrimEnd('\\', '/');
    }

    private string BackupsPath(string normalizedCustomPath)
    {
        var uiPath = fileSystem.Path.GetDirectoryName(normalizedCustomPath)
            ?? throw new ArgumentException("The custom UI path must have a parent directory", nameof(normalizedCustomPath));
        return fileSystem.Path.Combine(uiPath, BACKUPS_FOLDER);
    }

    private string EnsureBackupsPath(string normalizedCustomPath)
    {
        var backupsPath = this.BackupsPath(normalizedCustomPath);
        fileSystem.Directory.CreateDirectory(backupsPath);
        return backupsPath;
    }
}

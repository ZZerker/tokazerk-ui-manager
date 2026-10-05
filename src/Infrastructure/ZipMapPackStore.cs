using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ZipMapPackStore(IFileSystem fileSystem, IBackupStore backupStore) : IMapPackStore
{
    private const string MAPS_PREFIX = "Maps/";
    private const string MAPS_FOLDER = "Maps";
    private static readonly string[] RestorePreserve = ["Warmap", "regions.dat"];

    public async Task ApplyAsync(string customPath, string zipPath, CancellationToken ct)
    {
        var mapsPath = fileSystem.Path.GetFullPath(fileSystem.Path.Combine(customPath, MAPS_FOLDER)).TrimEnd('\\', '/');

        var targets = await Task.Run(() => Validate(zipPath, mapsPath), ct).ConfigureAwait(false);

        await backupStore.BackupOnceAsync(customPath, MAPS_FOLDER, ct).ConfigureAwait(false);

        await Task.Run(
            () =>
            {
                fileSystem.Directory.CreateDirectory(mapsPath);
                using var archive = ZipFile.OpenRead(zipPath);
                foreach (var entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    entry.ExtractToFile(targets[entry.FullName], overwrite: true);
                }
            },
            ct).ConfigureAwait(false);
    }

    public Task<bool> RestoreDefaultAsync(string customPath, CancellationToken ct) =>
        backupStore.RestoreAsync(customPath, MAPS_FOLDER, RestorePreserve, ct);

    private Dictionary<string, string> Validate(string zipPath, string mapsPath)
    {
        var targets = new Dictionary<string, string>(StringComparer.Ordinal);

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (!entry.FullName.StartsWith(MAPS_PREFIX, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"The map pack entry is not under 'Maps/': {entry.FullName}");
            }

            var relative = entry.FullName[MAPS_PREFIX.Length..];
            if (relative.Contains('/') || relative.Contains('\\'))
            {
                throw new InvalidDataException($"The map pack entry is in a subfolder: {entry.FullName}");
            }

            if (string.Equals(relative, "regions.dat", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The map pack must not contain regions.dat");
            }

            var target = fileSystem.Path.GetFullPath(fileSystem.Path.Combine(mapsPath, relative));
            if (!target.StartsWith(mapsPath + fileSystem.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"The map pack entry is outside the Maps directory: {entry.FullName}");
            }

            targets[entry.FullName] = target;
        }

        if (targets.Count == 0)
        {
            throw new InvalidDataException("The map pack contains no files");
        }

        return targets;
    }
}

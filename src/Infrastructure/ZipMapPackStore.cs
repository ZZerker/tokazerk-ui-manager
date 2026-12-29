using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ZipMapPackStore(IFileSystem fileSystem) : IMapPackStore
{
    private const string PACK_ROOT = "maps/";
    private const string BACKUP_FILE = "maps-backup.zip";
    private const string MAP_WINDOW_FILE = "map_window.xml";
    private const string MAP_DATA_TAG = "v1.4.0";
    private const string MAP_DATA_RESOURCE = "map-data-v1.4.0.zip";

    public Task<InstalledMapPack?> ReadInstalledAsync(string customPath, CancellationToken ct) =>
        Task.Run(() => MapsFolder.ReadMarker(fileSystem, customPath), ct);

    public string? FindMapsFolder(string customPath) => MapsFolder.FindAll(fileSystem, customPath).FirstOrDefault();

    public Task ApplyAsync(string customPath, string zipPath, InstalledMapPack pack, CancellationToken ct) =>
        Task.Run(() => this.Apply(customPath, zipPath, pack, ct), ct);

    public Task ApplyMapWindowAsync(string customPath, MapPack pack, CancellationToken ct) =>
        Task.Run(() => this.ApplyMapWindow(customPath, pack), ct);

    private void ApplyMapWindow(string customPath, MapPack pack)
    {
        var folder = pack.Size switch
        {
            256 => "small_maps",
            512 => "large_maps",
            1024 => "xlarge_maps",
            _ => throw new ArgumentOutOfRangeException(nameof(pack), pack.Size, "There is no map window for this map size"),
        };
        var source = fileSystem.Path.Combine(customPath, "Options", "MapWindow", folder, MAP_WINDOW_FILE);

        // Releases up to v2.0.0 have one window for all map sizes.
        if (fileSystem.File.Exists(source))
        {
            fileSystem.File.Copy(source, fileSystem.Path.Combine(customPath, MAP_WINDOW_FILE), overwrite: true);
        }
    }

    private void Apply(string customPath, string zipPath, InstalledMapPack pack, CancellationToken ct)
    {
        var normalizedCustomPath = fileSystem.Path.GetFullPath(customPath).TrimEnd('\\', '/');
        var uiPath = fileSystem.Path.GetDirectoryName(normalizedCustomPath)
            ?? throw new ArgumentException("The custom UI path must have a parent directory", nameof(customPath));
        var backupsPath = fileSystem.Path.Combine(uiPath, "backups");
        var stagingPath = fileSystem.Path.Combine(backupsPath, $".maps-{Guid.NewGuid():N}");

        try
        {
            fileSystem.Directory.CreateDirectory(stagingPath);
            this.Extract(zipPath, stagingPath, pack, ct);

            if (MapsFolder.ReadMarker(fileSystem, normalizedCustomPath) is null)
            {
                this.BackupForeignMapsOnce(normalizedCustomPath, backupsPath, ct);
            }

            ct.ThrowIfCancellationRequested();
            var mapsPath = MapsFolder.EnsureSingle(fileSystem, normalizedCustomPath);
            foreach (var file in fileSystem.Directory.GetFiles(mapsPath))
            {
                var name = fileSystem.Path.GetFileName(file);
                if (name == MapsFolder.MARKER_FILE || MapsFolder.IsMapFile(name))
                {
                    fileSystem.File.Delete(file);
                }
            }

            foreach (var file in fileSystem.Directory.GetFiles(stagingPath))
            {
                fileSystem.File.Move(file, fileSystem.Path.Combine(mapsPath, fileSystem.Path.GetFileName(file)), overwrite: true);
            }

            MapsFolder.WriteMarker(fileSystem, mapsPath, pack);
        }
        finally
        {
            if (fileSystem.Directory.Exists(stagingPath))
            {
                fileSystem.Directory.Delete(stagingPath, recursive: true);
            }
        }
    }

    private void Extract(string zipPath, string stagingPath, InstalledMapPack pack, CancellationToken ct)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (!entry.FullName.StartsWith(PACK_ROOT, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"The map pack entry is not under 'Maps/': {entry.FullName}");
            }

            var name = entry.FullName[PACK_ROOT.Length..];
            if (name.Contains('/') || name.Contains('\\') || !MapsFolder.IsMapFile(name))
            {
                throw new InvalidDataException($"The map pack contains an unexpected file: {entry.FullName}");
            }

            if (!names.Add(name))
            {
                throw new InvalidDataException($"The map pack contains a file twice: {entry.FullName}");
            }

            entry.ExtractToFile(fileSystem.Path.Combine(stagingPath, name));
        }

        if (!names.Any(MapsFolder.IsMapImage))
        {
            throw new InvalidDataException("The map pack contains no maps");
        }

        var missing = MapsFolder.DataFiles.Where(file => !names.Contains(file)).ToArray();
        if (missing.Length > 0 && !this.TryAddMapData(stagingPath, missing, pack))
        {
            throw new InvalidDataException($"The map pack is incomplete, it has no {string.Join(" and no ", missing)}");
        }
    }

    // The packs of v1.4.0 were published without these files. They fit only the maps of that release.
    private bool TryAddMapData(string stagingPath, string[] missing, InstalledMapPack pack)
    {
        if (pack.Tag != MAP_DATA_TAG || !MapPack.TryParse(pack.PackId, out var parsed))
        {
            return false;
        }

        using var stream = typeof(ZipMapPackStore).Assembly.GetManifestResourceStream(MAP_DATA_RESOURCE)
            ?? throw new InvalidOperationException($"The resource {MAP_DATA_RESOURCE} is missing");
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var file in missing)
        {
            var entry = archive.GetEntry($"{parsed.Size}/{file}");
            if (entry is null)
            {
                return false;
            }

            entry.ExtractToFile(fileSystem.Path.Combine(stagingPath, file));
        }

        return true;
    }

    private void BackupForeignMapsOnce(string customPath, string backupsPath, CancellationToken ct)
    {
        var backupPath = fileSystem.Path.Combine(backupsPath, BACKUP_FILE);
        var folders = MapsFolder.FindAll(fileSystem, customPath)
            .Where(folder => fileSystem.Directory.GetFiles(folder).Any(file => MapsFolder.IsMapImage(fileSystem.Path.GetFileName(file))))
            .ToArray();
        if (folders.Length == 0 || fileSystem.File.Exists(backupPath))
        {
            return;
        }

        var temporaryPath = fileSystem.Path.Combine(backupsPath, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var archive = ZipFile.Open(temporaryPath, ZipArchiveMode.Create))
            {
                foreach (var file in folders.SelectMany(folder => fileSystem.Directory.GetFiles(folder, "*", SearchOption.AllDirectories)))
                {
                    ct.ThrowIfCancellationRequested();
                    archive.CreateEntryFromFile(file, fileSystem.Path.GetRelativePath(customPath, file).Replace('\\', '/'));
                }
            }

            fileSystem.File.Move(temporaryPath, backupPath);
        }
        finally
        {
            if (fileSystem.File.Exists(temporaryPath))
            {
                fileSystem.File.Delete(temporaryPath);
            }
        }
    }
}

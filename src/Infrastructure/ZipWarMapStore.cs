using System.IO.Abstractions;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed partial class ZipWarMapStore(IFileSystem fileSystem) : IWarMapStore
{
    private const string FOLDER = "warmap";
    private const string MARKER_FILE = "tokazerk-warmaps.json";

    [GeneratedRegex(@"^warmap/(?<realm>agramon|alb|hib|mid)/(?<file>[a-z0-9_]+\.(dds|tga))$")]
    private static partial Regex EntryRegex();

    public Task<InstalledWarMaps?> ReadInstalledAsync(string customPath, CancellationToken ct) =>
        Task.Run(() => this.ReadMarker(customPath), ct);

    public Task ApplyAsync(string customPath, string zipPath, InstalledWarMaps warMaps, CancellationToken ct) =>
        Task.Run(() => this.Apply(customPath, zipPath, warMaps, ct), ct);

    private InstalledWarMaps? ReadMarker(string customPath)
    {
        var markerPath = fileSystem.Path.Combine(customPath, FOLDER, MARKER_FILE);
        if (!fileSystem.File.Exists(markerPath))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(fileSystem.File.ReadAllText(markerPath), MapMarkerJsonContext.Default.InstalledWarMaps);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Apply(string customPath, string zipPath, InstalledWarMaps warMaps, CancellationToken ct)
    {
        var normalizedCustomPath = fileSystem.Path.GetFullPath(customPath).TrimEnd('\\', '/');
        var uiPath = fileSystem.Path.GetDirectoryName(normalizedCustomPath)
            ?? throw new ArgumentException("The custom UI path must have a parent directory", nameof(customPath));
        var stagingPath = fileSystem.Path.Combine(uiPath, "backups", $".warmaps-{Guid.NewGuid():N}");

        try
        {
            fileSystem.Directory.CreateDirectory(stagingPath);
            var files = this.Extract(zipPath, stagingPath, ct);

            ct.ThrowIfCancellationRequested();
            var targetPath = fileSystem.Path.Combine(normalizedCustomPath, FOLDER);
            var markerPath = fileSystem.Path.Combine(targetPath, MARKER_FILE);
            if (fileSystem.File.Exists(markerPath))
            {
                fileSystem.File.Delete(markerPath);
            }

            foreach (var file in files)
            {
                var destination = fileSystem.Path.Combine(targetPath, file);
                fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(destination)!);
                fileSystem.File.Move(fileSystem.Path.Combine(stagingPath, file), destination, overwrite: true);
            }

            fileSystem.File.WriteAllText(markerPath, JsonSerializer.Serialize(warMaps, MapMarkerJsonContext.Default.InstalledWarMaps));
        }
        finally
        {
            if (fileSystem.Directory.Exists(stagingPath))
            {
                fileSystem.Directory.Delete(stagingPath, recursive: true);
            }
        }
    }

    private List<string> Extract(string zipPath, string stagingPath, CancellationToken ct)
    {
        var files = new List<string>();
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
        {
            ct.ThrowIfCancellationRequested();
            var match = EntryRegex().Match(entry.FullName);
            if (!match.Success)
            {
                throw new InvalidDataException($"The war map archive contains an unexpected file: {entry.FullName}");
            }

            var file = fileSystem.Path.Combine(match.Groups["realm"].Value, match.Groups["file"].Value);
            var staged = fileSystem.Path.Combine(stagingPath, file);
            fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(staged)!);
            entry.ExtractToFile(staged);
            files.Add(file);
        }

        if (files.Count == 0)
        {
            throw new InvalidDataException("The war map archive is empty");
        }

        return files;
    }
}

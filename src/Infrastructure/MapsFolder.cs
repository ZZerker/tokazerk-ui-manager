using System.IO.Abstractions;
using System.Text.Json;
using System.Text.RegularExpressions;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

internal static partial class MapsFolder
{
    public const string NAME = "maps";
    public const string MARKER_FILE = "tokazerk-maps.json";

    public static readonly IReadOnlyList<string> DataFiles = ["areas.dat", "regions.dat"];

    [GeneratedRegex(@"^[zr]\d.*\.dds$", RegexOptions.IgnoreCase)]
    private static partial Regex MapImageRegex();

    public static bool IsMapImage(string fileName) => MapImageRegex().IsMatch(fileName);

    public static bool IsMapFile(string fileName) =>
        IsMapImage(fileName) || DataFiles.Contains(fileName, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> FindAll(IFileSystem fileSystem, string customPath)
    {
        if (!fileSystem.Directory.Exists(customPath))
        {
            return [];
        }

        return fileSystem.Directory.GetDirectories(customPath)
            .Where(path => string.Equals(fileSystem.Path.GetFileName(path), NAME, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(path => string.Equals(fileSystem.Path.GetFileName(path), NAME, StringComparison.Ordinal))
            .ToArray();
    }

    public static InstalledMapPack? ReadMarker(IFileSystem fileSystem, string customPath)
    {
        var folder = FindAll(fileSystem, customPath).FirstOrDefault();
        if (folder is null)
        {
            return null;
        }

        var markerPath = fileSystem.Path.Combine(folder, MARKER_FILE);
        if (!fileSystem.File.Exists(markerPath))
        {
            return null;
        }

        try
        {
            var marker = JsonSerializer.Deserialize(fileSystem.File.ReadAllText(markerPath), MapMarkerJsonContext.Default.InstalledMapPack);
            return string.IsNullOrEmpty(marker?.PackId) ? null : marker;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void WriteMarker(IFileSystem fileSystem, string mapsPath, InstalledMapPack pack) =>
        fileSystem.File.WriteAllText(
            fileSystem.Path.Combine(mapsPath, MARKER_FILE),
            JsonSerializer.Serialize(pack, MapMarkerJsonContext.Default.InstalledMapPack));

    public static string EnsureSingle(IFileSystem fileSystem, string customPath)
    {
        var target = fileSystem.Path.Combine(customPath, NAME);
        foreach (var folder in FindAll(fileSystem, customPath))
        {
            if (string.Equals(fileSystem.Path.GetFileName(folder), NAME, StringComparison.Ordinal))
            {
                continue;
            }

            // "Maps" and "maps" are the same path on Windows.
            var temporary = fileSystem.Path.Combine(customPath, $".maps-{Guid.NewGuid():N}");
            fileSystem.Directory.Move(folder, temporary);
            if (!fileSystem.Directory.Exists(target))
            {
                fileSystem.Directory.Move(temporary, target);
                continue;
            }

            foreach (var file in fileSystem.Directory.GetFiles(temporary, "*", SearchOption.AllDirectories))
            {
                var destination = fileSystem.Path.Combine(target, fileSystem.Path.GetRelativePath(temporary, file));
                if (!fileSystem.File.Exists(destination))
                {
                    fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(destination)!);
                    fileSystem.File.Move(file, destination);
                }
            }

            fileSystem.Directory.Delete(temporary, recursive: true);
        }

        fileSystem.Directory.CreateDirectory(target);
        return target;
    }
}

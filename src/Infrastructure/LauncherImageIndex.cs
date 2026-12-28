using System.Buffers.Binary;
using System.IO.Abstractions;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokaZerkUIConfig.Infrastructure;

public sealed record LauncherImage(long Size, string Sha256);

// app.asar describes the original zone images: 16 bytes of sizes, then a JSON tree.
public static partial class LauncherImageIndex
{
    private const int HEADER_BYTES = 16;
    private const int JSON_SIZE_OFFSET = 12;
    private const int MAX_JSON_BYTES = 64 * 1024 * 1024;

    private static readonly string[] ZonesPath = ["out", "renderer", "zones"];

    [GeneratedRegex(@"^(strip/)?zone\d{3}\.jpg$")]
    public static partial Regex ImageName();

    public static IReadOnlyDictionary<string, LauncherImage> Read(IFileSystem fileSystem, string asarPath)
    {
        using var stream = fileSystem.File.OpenRead(asarPath);
        var header = new byte[HEADER_BYTES];
        stream.ReadExactly(header);
        var jsonSize = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(JSON_SIZE_OFFSET));
        if (jsonSize is <= 0 or > MAX_JSON_BYTES)
        {
            throw new InvalidOperationException($"{asarPath} has an unknown format");
        }

        var json = new byte[jsonSize];
        stream.ReadExactly(json);
        using var document = JsonDocument.Parse(json);
        var zones = document.RootElement.GetProperty("files");
        foreach (var folder in ZonesPath)
        {
            zones = zones.GetProperty(folder).GetProperty("files");
        }

        var images = new Dictionary<string, LauncherImage>(StringComparer.Ordinal);
        AddImages(zones, string.Empty, images);
        if (zones.TryGetProperty("strip", out var strip))
        {
            AddImages(strip.GetProperty("files"), "strip/", images);
        }

        return images;
    }

    private static void AddImages(JsonElement folder, string prefix, Dictionary<string, LauncherImage> images)
    {
        foreach (var entry in folder.EnumerateObject())
        {
            var name = prefix + entry.Name;
            if (ImageName().IsMatch(name))
            {
                images[name] = new LauncherImage(
                    entry.Value.GetProperty("size").GetInt64(),
                    entry.Value.GetProperty("integrity").GetProperty("hash").GetString()!);
            }
        }
    }
}

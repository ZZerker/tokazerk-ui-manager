using System.Globalization;
using System.IO.Abstractions;
using System.Text;
using System.Text.Json;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class TokazerkJsonReader(IFileSystem fileSystem) : IInstalledUiReader
{
    private const string MARKER_FILE_NAME = "tokazerk.json";
    private const string TOKAZERK_UI_NAME = "TokaZerkUI";
    private const string LEGACY_FILE_NAME = "versioninfo.txt";
    private const string LEGACY_TITLE = "Tokajer's and Zerkers DAOC UI";
    private const string ASSETS_FILE_NAME = "assets.xml";

    private static readonly string[] GameUiFolders = ["atlantis", "isles"];

    public Task<InstalledUi> ReadAsync(string customPath, CancellationToken ct) => Task.Run(() => this.ReadAsyncCore(customPath, ct), ct);

    private async Task<InstalledUi> ReadAsyncCore(string customPath, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(customPath)
            || !fileSystem.Directory.Exists(customPath)
            || !fileSystem.Directory.EnumerateFileSystemEntries(customPath).Any())
        {
            return new InstalledUi(InstalledUiKind.None, null);
        }

        if (fileSystem.File.Exists(fileSystem.Path.Combine(customPath, MARKER_FILE_NAME)))
        {
            var marker = await this.ReadMarkerAsync(customPath, ct).ConfigureAwait(false) with { Size = UiSizeReader.Read(fileSystem, customPath) };
            return marker.Kind == InstalledUiKind.TokaZerk && !fileSystem.File.Exists(fileSystem.Path.Combine(customPath, ASSETS_FILE_NAME))
                ? marker with { Kind = InstalledUiKind.DamagedTokaZerk }
                : marker;
        }

        var legacyPath = fileSystem.Path.Combine(customPath, LEGACY_FILE_NAME);
        if (fileSystem.File.Exists(legacyPath))
        {
            var text = await fileSystem.File.ReadAllTextAsync(legacyPath, Encoding.Latin1, ct).ConfigureAwait(false);
            var title = text.TrimStart().Split('\n')[0];
            if (title.Contains(LEGACY_TITLE, StringComparison.OrdinalIgnoreCase))
            {
                return new InstalledUi(InstalledUiKind.LegacyTokaZerk, SemVer.FindInText(title));
            }
        }

        return new InstalledUi(this.IsGameDefault(customPath, ct) ? InstalledUiKind.GameDefault : InstalledUiKind.Other, null);
    }

    private async Task<InstalledUi> ReadMarkerAsync(string customPath, CancellationToken ct)
    {
        try
        {
            var json = await fileSystem.File.ReadAllTextAsync(fileSystem.Path.Combine(customPath, MARKER_FILE_NAME), ct).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("name", out var nameElement)
                && nameElement.ValueKind == JsonValueKind.String
                && nameElement.GetString() != TOKAZERK_UI_NAME)
            {
                return new InstalledUi(InstalledUiKind.Other, null);
            }

            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("name", out _)
                && root.TryGetProperty("version", out var versionElement)
                && versionElement.ValueKind == JsonValueKind.String
                && SemVer.TryParse(versionElement.GetString(), out var version)
                && root.TryGetProperty("built", out var builtElement)
                && builtElement.ValueKind == JsonValueKind.String
                && DateOnly.TryParseExact(
                    builtElement.GetString(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out _))
            {
                return new InstalledUi(InstalledUiKind.TokaZerk, version);
            }
        }
        catch (JsonException)
        {
        }

        return new InstalledUi(InstalledUiKind.DamagedTokaZerk, null);
    }

    private bool IsGameDefault(string customPath, CancellationToken ct)
    {
        var uiPath = fileSystem.Path.GetDirectoryName(fileSystem.Path.GetFullPath(customPath).TrimEnd('\\', '/'));
        if (uiPath is null)
        {
            return false;
        }

        var hasFiles = false;
        foreach (var file in fileSystem.Directory.EnumerateFiles(customPath, "*", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            hasFiles = true;
            var relative = fileSystem.Path.GetRelativePath(customPath, file);
            if (!GameUiFolders.Any(folder => this.HasSameContent(file, fileSystem.Path.Combine(uiPath, folder, relative))))
            {
                return false;
            }
        }

        return hasFiles;
    }

    private bool HasSameContent(string first, string second) =>
        fileSystem.File.Exists(second)
        && fileSystem.FileInfo.New(first).Length == fileSystem.FileInfo.New(second).Length
        && fileSystem.File.ReadAllBytes(first).AsSpan().SequenceEqual(fileSystem.File.ReadAllBytes(second));
}

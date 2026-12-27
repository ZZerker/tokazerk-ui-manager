using System.IO.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

public sealed record InstalledLauncherMaps(string Tag, long LauncherSize, DateTime LauncherTime);

public sealed class LauncherMapInstaller(IFileSystem fileSystem)
{
    public const string LAUNCHER_FILE = "Eden Launcher.exe";

    private const string MARKER_FILE = "tokazerk-maps.json";
    private const string BACKUP_FOLDER = "zones-original-maps";
    private const string TEMPORARY_SUFFIX = ".tokazerk-new";

    // The launcher's war map reads these images only up to the size of the original, so a larger one shows cut off.
    private static readonly HashSet<string> SizeLimitedZones =
    [
        "163", "164", "165", "167", "168", "169", "170", "171", "172", "173", "174", "175",
        "176", "177", "178", "234", "235", "236", "237", "238", "239", "240", "241", "254",
    ];

    public bool IsLauncher(string root) =>
        fileSystem.File.Exists(fileSystem.Path.Combine(root, LAUNCHER_FILE))
        && fileSystem.File.Exists(this.AsarPath(root))
        && fileSystem.Directory.Exists(this.ZonesPath(root));

    public string? ReadInstalledTag(string root)
    {
        var path = fileSystem.Path.Combine(this.ZonesPath(root), MARKER_FILE);
        if (!fileSystem.File.Exists(path))
        {
            return null;
        }

        try
        {
            var marker = JsonSerializer.Deserialize(fileSystem.File.ReadAllText(path), MapMarkerJsonContext.Default.InstalledLauncherMaps);
            return marker == this.CreateMarker(root, marker?.Tag ?? string.Empty) ? marker.Tag : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public bool HasSavedOriginals(string root) => fileSystem.Directory.Exists(this.BackupPath(root));

    public string ZonesPath(string root) =>
        fileSystem.Path.Combine(root, "resources", "app.asar.unpacked", "out", "renderer", "zones");

    public void Install(string root, string sourceFolder, string tag)
    {
        this.EnsureLauncher(root);
        var originals = LauncherImageIndex.Read(fileSystem, this.AsarPath(root));
        this.DeleteMarker(root);

        foreach (var (name, original) in originals)
        {
            var source = this.PathOf(sourceFolder, name);
            var target = this.PathOf(this.ZonesPath(root), name);
            if (!fileSystem.File.Exists(source) || !fileSystem.File.Exists(target))
            {
                continue;
            }

            var backup = this.PathOf(this.BackupPath(root), name);
            if (this.IsOriginal(target, original))
            {
                this.Write(backup, fileSystem.File.ReadAllBytes(target));
            }

            var image = fileSystem.File.ReadAllBytes(source);
            if (!SizeLimitedZones.Contains(fileSystem.Path.GetFileNameWithoutExtension(name)[^3..]))
            {
                this.Write(target, image);
            }
            else if (image.Length <= original.Size)
            {
                Array.Resize(ref image, (int)original.Size);
                this.Write(target, image);
            }
            else if (this.IsOriginal(backup, original))
            {
                this.Write(target, fileSystem.File.ReadAllBytes(backup));
            }
        }

        fileSystem.File.WriteAllText(
            fileSystem.Path.Combine(this.ZonesPath(root), MARKER_FILE),
            JsonSerializer.Serialize(this.CreateMarker(root, tag), MapMarkerJsonContext.Default.InstalledLauncherMaps));
    }

    public void Restore(string root)
    {
        this.EnsureLauncher(root);
        var isComplete = true;
        foreach (var (name, original) in LauncherImageIndex.Read(fileSystem, this.AsarPath(root)))
        {
            var target = this.PathOf(this.ZonesPath(root), name);
            if (this.IsOriginal(target, original))
            {
                continue;
            }

            var backup = this.PathOf(this.BackupPath(root), name);
            if (this.IsOriginal(backup, original))
            {
                this.Write(target, fileSystem.File.ReadAllBytes(backup));
            }
            else
            {
                isComplete = false;
            }
        }

        this.DeleteMarker(root);
        if (fileSystem.Directory.Exists(this.BackupPath(root)))
        {
            fileSystem.Directory.Delete(this.BackupPath(root), recursive: true);
        }

        if (!isComplete)
        {
            throw new InstallProblemException(InstallProblem.LauncherOriginalsMissing());
        }
    }

    private void Write(string target, byte[] content)
    {
        fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(target)!);
        var temporary = target + TEMPORARY_SUFFIX;
        fileSystem.File.WriteAllBytes(temporary, content);
        fileSystem.File.Move(temporary, target, overwrite: true);
    }

    private bool IsOriginal(string path, LauncherImage original) =>
        fileSystem.File.Exists(path)
        && fileSystem.FileInfo.New(path).Length == original.Size
        && Convert.ToHexStringLower(SHA256.HashData(fileSystem.File.ReadAllBytes(path))) == original.Sha256;

    private InstalledLauncherMaps CreateMarker(string root, string tag)
    {
        var launcher = fileSystem.FileInfo.New(this.AsarPath(root));
        return new InstalledLauncherMaps(tag, launcher.Length, launcher.LastWriteTimeUtc);
    }

    private void DeleteMarker(string root)
    {
        var path = fileSystem.Path.Combine(this.ZonesPath(root), MARKER_FILE);
        if (fileSystem.File.Exists(path))
        {
            fileSystem.File.Delete(path);
        }
    }

    private void EnsureLauncher(string root)
    {
        if (!fileSystem.Path.IsPathFullyQualified(root) || !this.IsLauncher(root))
        {
            throw new InstallProblemException(InstallProblem.LauncherNotFound());
        }

        foreach (var folder in new[] { this.ZonesPath(root), this.PathOf(this.ZonesPath(root), "strip"), this.BackupPath(root) })
        {
            if (fileSystem.Directory.Exists(folder) && fileSystem.File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
            {
                throw new InstallProblemException(InstallProblem.LinkedFolder(folder));
            }
        }
    }

    private string AsarPath(string root) => fileSystem.Path.Combine(root, "resources", "app.asar");

    private string BackupPath(string root) =>
        fileSystem.Path.Combine(fileSystem.Path.GetDirectoryName(this.ZonesPath(root))!, BACKUP_FOLDER);

    private string PathOf(string folder, string name) =>
        fileSystem.Path.Combine(folder, name.Replace('/', fileSystem.Path.DirectorySeparatorChar));
}

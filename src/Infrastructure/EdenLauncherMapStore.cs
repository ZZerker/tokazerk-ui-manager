using System.IO.Abstractions;
using System.IO.Compression;
using System.Runtime.Versioning;
using Microsoft.Win32;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class EdenLauncherMapStore(IFileSystem fileSystem, LocatorEnvironment environment, Func<bool> isLauncherRunning) : ILauncherMapStore
{
    private const string FOLDER = "launcher-maps";
    private const string DOWNLOAD_SUFFIX = ".download";
    private const string UNPACKED_PREFIX = "unpacked-";
    private const string UNINSTALL_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\7c5342a9-2e78-5d93-8888-8629d14a2148";

    private readonly LauncherMapInstaller installer = new(fileSystem);

    public EdenLauncherMapStore(IFileSystem fileSystem, LocatorEnvironment environment)
        : this(fileSystem, environment, LauncherTask.LauncherIsRunning)
    {
    }

    public LauncherMaps? Find()
    {
        var root = this.Candidates().FirstOrDefault(candidate => candidate is not null && this.installer.IsLauncher(candidate));
        return root is null ? null : new LauncherMaps(root, this.installer.ReadInstalledTag(root), this.installer.HasSavedOriginals(root));
    }

    public void EnsureLauncherClosed()
    {
        if (isLauncherRunning())
        {
            throw new InstallProblemException(InstallProblem.LauncherRunning());
        }
    }

    public bool HasDownload(string tag) => fileSystem.File.Exists(this.PackPath(tag));

    public string CreateDownloadPath() => fileSystem.Path.Combine(this.EnsureFolder(), $"{Guid.NewGuid():N}{DOWNLOAD_SUFFIX}");

    public void KeepDownload(string downloadPath, string tag)
    {
        foreach (var file in fileSystem.Directory.GetFiles(this.EnsureFolder()).Where(file => file != downloadPath))
        {
            fileSystem.File.Delete(file);
        }

        fileSystem.File.Move(downloadPath, this.PackPath(tag));
    }

    public Task InstallAsync(string launcherRoot, string tag, CancellationToken ct) => Task.Run(
        async () =>
        {
            var unpacked = fileSystem.Path.Combine(this.EnsureFolder(), $"{UNPACKED_PREFIX}{Guid.NewGuid():N}");
            try
            {
                this.Unpack(this.PackPath(tag), unpacked, ct);
                await this.RunAsync(launcherRoot, unpacked, tag).ConfigureAwait(false);
            }
            catch (InvalidDataException)
            {
                fileSystem.File.Delete(this.PackPath(tag));
                throw;
            }
            finally
            {
                if (fileSystem.Directory.Exists(unpacked))
                {
                    fileSystem.Directory.Delete(unpacked, recursive: true);
                }
            }
        },
        ct);

    public Task RestoreAsync(string launcherRoot, CancellationToken ct) => Task.Run(() => this.RunAsync(launcherRoot, null, null), ct);

    private Task RunAsync(string launcherRoot, string? sourceFolder, string? tag)
    {
        if (!this.CanWrite(launcherRoot))
        {
            return LauncherTask.RunElevatedAsync(launcherRoot, sourceFolder, tag);
        }

        this.EnsureLauncherClosed();
        if (sourceFolder is null || tag is null)
        {
            this.installer.Restore(launcherRoot);
        }
        else
        {
            this.installer.Install(launcherRoot, sourceFolder, tag);
        }

        return Task.CompletedTask;
    }

    private bool CanWrite(string launcherRoot)
    {
        var probe = fileSystem.Path.Combine(this.installer.ZonesPath(launcherRoot), $".tokazerk-{Guid.NewGuid():N}");
        try
        {
            fileSystem.File.WriteAllText(probe, string.Empty);
            fileSystem.File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void Unpack(string zipPath, string folder, CancellationToken ct)
    {
        var count = 0;
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries.Where(entry => LauncherImageIndex.ImageName().IsMatch(entry.FullName)))
        {
            ct.ThrowIfCancellationRequested();
            var target = fileSystem.Path.Combine(folder, entry.FullName.Replace('/', fileSystem.Path.DirectorySeparatorChar));
            fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target);
            count++;
        }

        if (count == 0)
        {
            throw new InvalidDataException("The launcher map pack contains no maps");
        }
    }

    private IEnumerable<string?> Candidates()
    {
        if (!environment.IsWindows)
        {
            yield break;
        }

        if (!string.IsNullOrEmpty(environment.ProgramFiles))
        {
            yield return fileSystem.Path.Combine(environment.ProgramFiles, "Eden Launcher");
        }

        if (OperatingSystem.IsWindows())
        {
            yield return this.RegisteredFolder(Registry.LocalMachine);
            yield return this.RegisteredFolder(Registry.CurrentUser);
        }
    }

    [SupportedOSPlatform("windows")]
    private string? RegisteredFolder(RegistryKey hive)
    {
        using var key = hive.OpenSubKey(UNINSTALL_KEY);
        var iconPath = (key?.GetValue("DisplayIcon") as string)?.Split(',')[0].Trim('"');
        return string.IsNullOrEmpty(iconPath) ? null : fileSystem.Path.GetDirectoryName(iconPath);
    }

    private string PackPath(string tag) => fileSystem.Path.Combine(this.Folder(), $"{fileSystem.Path.GetFileName(tag)}.zip");

    private string EnsureFolder()
    {
        var folder = this.Folder();
        fileSystem.Directory.CreateDirectory(folder);
        return folder;
    }

    private string Folder() => fileSystem.Path.Combine(
        ConfigPaths.ToolDirectory(fileSystem, environment) ?? throw new InvalidOperationException("The user configuration directory is unavailable"),
        FOLDER);
}

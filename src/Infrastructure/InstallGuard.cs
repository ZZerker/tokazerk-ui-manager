using System.Diagnostics;
using System.IO.Abstractions;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class InstallGuard(IFileSystem fileSystem, Func<bool> isGameRunning) : IInstallGuard
{
    private const long DOWNLOAD_RESERVE_BYTES = 700L * 1024 * 1024;

    // Under Wine the process name keeps its extension.
    private static readonly string[] GameProcesses = ["camelot", "camelot.exe", "game.dll"];

    public InstallGuard(IFileSystem fileSystem)
        : this(fileSystem, FindGameProcess)
    {
    }

    public Task EnsureReadyAsync(UiInstall install, CancellationToken ct) => Task.Run(() => this.EnsureReady(install, ct), ct);

    private void EnsureReady(UiInstall install, CancellationToken ct)
    {
        if (install.Server == ServerKind.Blackthorn && !install.IsRiskAccepted)
        {
            throw new InstallProblemException(InstallProblem.ServerNotSupported());
        }

        var uiPath = fileSystem.Path.Combine(install.GameRoot, "ui");
        if (!fileSystem.File.Exists(fileSystem.Path.Combine(install.GameRoot, "camelot.exe")) || !fileSystem.Directory.Exists(uiPath))
        {
            throw new InstallProblemException(InstallProblem.NotAGameFolder());
        }

        if (isGameRunning())
        {
            throw new InstallProblemException(InstallProblem.GameRunning());
        }

        var gitPath = fileSystem.Path.Combine(install.CustomPath, ".git");
        if (fileSystem.Directory.Exists(gitPath) || fileSystem.File.Exists(gitPath))
        {
            throw new InstallProblemException(InstallProblem.GitCheckout(install.CustomPath));
        }

        this.EnsureWritable(uiPath);

        var installedBytes = fileSystem.Directory.Exists(install.CustomPath) ? this.MeasureWithoutLinks(install.CustomPath, ct) : 0;
        this.EnsureSpace(uiPath, installedBytes + DOWNLOAD_RESERVE_BYTES);
    }

    private void EnsureWritable(string uiPath)
    {
        var probe = fileSystem.Path.Combine(uiPath, $".tokazerk-{Guid.NewGuid():N}");
        try
        {
            fileSystem.Directory.CreateDirectory(probe);
            fileSystem.Directory.Delete(probe);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InstallProblemException(InstallProblem.NoWriteAccess(uiPath, ex.ToString()), ex);
        }
    }

    private long MeasureWithoutLinks(string folder, CancellationToken ct)
    {
        long bytes = 0;
        var pending = new Stack<string>();
        pending.Push(folder);
        while (pending.TryPop(out var current))
        {
            ct.ThrowIfCancellationRequested();
            var directory = fileSystem.DirectoryInfo.New(current);
            this.RejectLink(directory);
            foreach (var child in directory.EnumerateDirectories())
            {
                pending.Push(child.FullName);
            }

            foreach (var file in directory.EnumerateFiles())
            {
                this.RejectLink(file);
                bytes += file.Length;
            }
        }

        return bytes;
    }

    private void RejectLink(IFileSystemInfo entry)
    {
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InstallProblemException(InstallProblem.LinkedFolder(entry.FullName));
        }
    }

    private void EnsureSpace(string uiPath, long neededBytes)
    {
        var root = fileSystem.Path.GetPathRoot(fileSystem.Path.GetFullPath(uiPath));
        if (string.IsNullOrEmpty(root) || !OperatingSystem.IsWindows() || root.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return;
        }

        var drive = fileSystem.DriveInfo.New(root);
        if (drive.AvailableFreeSpace < neededBytes)
        {
            throw new InstallProblemException(InstallProblem.DiskFull(root, neededBytes, drive.AvailableFreeSpace));
        }
    }

    private static bool FindGameProcess()
    {
        var running = false;
        foreach (var process in GameProcesses.SelectMany(Process.GetProcessesByName))
        {
            running = true;
            process.Dispose();
        }

        return running;
    }
}

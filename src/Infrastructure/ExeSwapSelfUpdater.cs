using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.Reflection;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ExeSwapSelfUpdater(IFileSystem fileSystem) : ISelfUpdater
{
    public string DownloadPath =>
        (Environment.ProcessPath ?? throw new InvalidOperationException("The running executable path is unknown")) + ".new";

    public Task<bool> ApplyAsync(string downloadedFile, CancellationToken ct)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("The running executable path is unknown");
        var old = exe + ".old";
        var moved1 = false;
        var moved2 = false;

        // The assemblies are inside the exe. None can be loaded from it any more once it is replaced.
        LoadAllAssemblies();

        try
        {
            if (fileSystem.File.Exists(old))
            {
                fileSystem.File.Delete(old);
            }

            // Windows does not overwrite a running exe, but it allows renaming it.
            fileSystem.File.Move(exe, old);
            moved1 = true;
            fileSystem.File.Move(downloadedFile, exe);
            moved2 = true;

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    exe,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            }

            using var process = Process.Start(new ProcessStartInfo(exe, ISelfUpdater.RESTART_ARGUMENT) { UseShellExecute = false });
            if (process is null)
            {
                this.RollBack(moved1, moved2, exe, old, downloadedFile);
                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }
        catch
        {
            this.RollBack(moved1, moved2, exe, old, downloadedFile);
            throw;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "References to trimmed assemblies are skipped.")]
    private static void LoadAllAssemblies()
    {
        var pending = new Queue<Assembly>(AppDomain.CurrentDomain.GetAssemblies());
        var seen = pending.Select(assembly => assembly.GetName().Name).ToHashSet();
        while (pending.TryDequeue(out var assembly))
        {
            foreach (var reference in assembly.GetReferencedAssemblies().Where(reference => seen.Add(reference.Name)))
            {
                try
                {
                    pending.Enqueue(Assembly.Load(reference));
                }
                // Assemblies that the release build trimmed away.
                catch (Exception ex) when (ex is FileNotFoundException or FileLoadException)
                {
                }
            }
        }
    }

    private void RollBack(bool moved1, bool moved2, string exe, string old, string downloadedFile)
    {
        if (moved2)
        {
            fileSystem.File.Move(exe, downloadedFile);
        }

        if (moved1)
        {
            fileSystem.File.Move(old, exe);
        }
    }

    public void CleanupOnStart()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("The running executable path is unknown");
        foreach (var leftover in new[] { exe + ".old", this.DownloadPath })
        {
            try
            {
                if (fileSystem.File.Exists(leftover))
                {
                    fileSystem.File.Delete(leftover);
                }
            }
            // After an update the previous program can still be closing. Windows then refuses to delete its file.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}

using System.IO.Abstractions;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class FolderBackupStore(IFileSystem fileSystem) : IBackupStore
{
    public Task BackupAsync(string customPath, string relativePath, CancellationToken ct) =>
        Task.Run(() => this.CopyIfExists(fileSystem.Path.Combine(customPath, relativePath), this.BackupPath(customPath, relativePath)), ct);

    public Task<bool> RestoreAsync(string customPath, string relativePath, CancellationToken ct) =>
        Task.Run(() => this.CopyIfExists(this.BackupPath(customPath, relativePath), fileSystem.Path.Combine(customPath, relativePath)), ct);

    public Task ClearAsync(string customPath, CancellationToken ct)
    {
        var backupRoot = fileSystem.Path.Combine(customPath, ConfigPaths.BACKUP_DIR);
        return Task.Run(
            () =>
            {
                if (fileSystem.Directory.Exists(backupRoot))
                {
                    fileSystem.Directory.Delete(backupRoot, recursive: true);
                }
            },
            ct);
    }

    private bool CopyIfExists(string source, string target)
    {
        if (!fileSystem.File.Exists(source))
        {
            return false;
        }

        fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(target)!);
        fileSystem.File.Copy(source, target, overwrite: true);
        return true;
    }

    private string BackupPath(string customPath, string relativePath) => fileSystem.Path.Combine(customPath, ConfigPaths.BACKUP_DIR, relativePath);
}

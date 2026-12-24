namespace TokaZerkUIConfig.Domain.Ports;

public interface IBackupStore
{
    Task BackupAsync(string customPath, string relativePath, CancellationToken ct);

    Task<bool> RestoreAsync(string customPath, string relativePath, CancellationToken ct);

    Task ClearAsync(string customPath, CancellationToken ct);
}

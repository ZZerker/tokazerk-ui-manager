namespace TokaZerkUIConfig.Domain.Ports;

public interface IUiArchiveStore
{
    Task<string> ArchiveAsync(string customPath, CancellationToken ct);

    string CreateDownloadPath(string customPath);

    void DiscardDownload(string downloadPath);

    string CreateStagingPath(string customPath);

    void DiscardStaging(string stagingPath);

    Task ExtractReleaseAsync(string zipPath, string stagingPath, CancellationToken ct);

    Task ExtractBackupAsync(string zipPath, string stagingPath, CancellationToken ct);

    Task CopyMapsAsync(string customPath, string stagingPath, CancellationToken ct);

    Task SwapAsync(string stagingPath, string customPath);

    IReadOnlyList<UiBackup> ListBackups(string customPath);

    void PruneOwnBackups(string customPath, string newestBackupPath);
}

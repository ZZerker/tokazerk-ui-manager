namespace TokaZerkUIConfig.Domain.Ports;

public interface ILauncherMapStore
{
    LauncherMaps? Find();

    void EnsureLauncherClosed();

    bool HasDownload(string tag);

    string CreateDownloadPath();

    void KeepDownload(string downloadPath, string tag);

    Task InstallAsync(string launcherRoot, string tag, CancellationToken ct);

    Task RestoreAsync(string launcherRoot, CancellationToken ct);
}

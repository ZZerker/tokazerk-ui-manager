namespace TokaZerkUIConfig.Domain.Ports;

public interface IMapPackStore
{
    Task<InstalledMapPack?> ReadInstalledAsync(string customPath, CancellationToken ct);

    Task ApplyAsync(string customPath, string zipPath, InstalledMapPack pack, CancellationToken ct);

    Task ApplyMapWindowAsync(string customPath, MapPack pack, CancellationToken ct);

    string? FindMapsFolder(string customPath);
}

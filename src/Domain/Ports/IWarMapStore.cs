namespace TokaZerkUIConfig.Domain.Ports;

public interface IWarMapStore
{
    Task<InstalledWarMaps?> ReadInstalledAsync(string customPath, CancellationToken ct);

    Task ApplyAsync(string customPath, string zipPath, InstalledWarMaps warMaps, CancellationToken ct);
}

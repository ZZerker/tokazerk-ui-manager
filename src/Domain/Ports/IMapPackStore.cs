namespace TokaZerkUIConfig.Domain.Ports;

public interface IMapPackStore
{
    Task ApplyAsync(string customPath, string zipPath, CancellationToken ct);

    Task<bool> RestoreDefaultAsync(string customPath, CancellationToken ct);
}

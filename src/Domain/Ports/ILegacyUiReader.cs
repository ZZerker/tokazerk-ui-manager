namespace TokaZerkUIConfig.Domain.Ports;

public interface ILegacyUiReader
{
    Task<UiSettings> ReadChoicesAsync(string customPath, CancellationToken ct);
}

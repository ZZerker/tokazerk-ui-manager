namespace TokaZerkUIConfig.Domain.Ports;

public interface IMapPreviewSource
{
    Task<IReadOnlyDictionary<string, byte[]>> LoadAsync(ServerKind server, CancellationToken ct);
}

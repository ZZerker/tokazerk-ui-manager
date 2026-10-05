namespace TokaZerkUIConfig.Domain.Ports;

public interface IMapPreviewSource
{
    // PNG bytes per map pack id.
    Task<IReadOnlyDictionary<string, byte[]>> LoadAsync(CancellationToken ct);
}

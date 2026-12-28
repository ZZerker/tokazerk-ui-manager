namespace TokaZerkUIConfig.Domain.Ports;

public interface IUiPreviewRenderer
{
    Task<PreviewImage> RenderAsync(string customPath, string windowId, FontSettings settings, VariantSelection variants, CancellationToken ct);

    Task<ScenePreview> RenderSceneAsync(string customPath, FontSettings fonts, VariantSelection variants, CancellationToken ct);

    // Moves the sample values on. Null when the last scene still looks the same.
    Task<SceneFrame?> PlaySceneAsync(TimeSpan elapsed, CancellationToken ct);

    void Invalidate();
}

public sealed class PreviewWindowNotFoundException(string windowId) : Exception($"Preview window not found: {windowId}")
{
    public string WindowId { get; } = windowId;
}

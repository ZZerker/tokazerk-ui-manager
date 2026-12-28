namespace TokaZerkUIConfig.Domain;

public sealed record SceneWindowBounds(string WindowId, int X, int Y, int Width, int Height, IReadOnlyList<FontTier> Fonts);

public sealed record ScenePreview(
    byte[] PngBytes,
    int Width,
    int Height,
    IReadOnlyList<SceneWindowBounds> Windows,
    int FailureCount);

public sealed record SceneFrame(byte[] PremultipliedBgra, int Width, int Height);

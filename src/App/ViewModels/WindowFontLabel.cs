using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed record WindowFontLabel(int X, int Y, int Width, int Height, string Text)
{
    public static IReadOnlyList<WindowFontLabel> For(IReadOnlyList<SceneWindowBounds> windows, FontSettings fonts) =>
    [
        .. windows
            .Where(window => window.Fonts.Count > 0)
            .Select(window => new WindowFontLabel(
                window.X,
                window.Y,
                window.Width,
                window.Height,
                string.Join(", ", window.Fonts.Select(tier => $"{tier}\u00A0{fonts.Get(tier)}")))),
    ];
}

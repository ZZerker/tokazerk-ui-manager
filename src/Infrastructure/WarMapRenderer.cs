using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

public sealed record WarMapPage(string Name, byte[] Png, int Width);

public sealed class WarMapRenderer(GameViewLoader loader)
{
    private static readonly IReadOnlyList<(string Name, string WindowId)> Pages =
    [
        ("Albion", "realmwar_alb"),
        ("Midgard", "realmwar_mid"),
        ("Hibernia", "realmwar_hib"),
        ("Agramon", "realmwar_agramon"),
    ];

    /// <param name="otherWarMaps">War maps that are not installed, by path in the UI.</param>
    /// <returns>The pages with the installed war maps, and those with the other ones if there are any.</returns>
    public async Task<(IReadOnlyList<WarMapPage> Installed, IReadOnlyList<WarMapPage> Other)> RenderAsync(
        string customPath,
        FontSettings fonts,
        VariantSelection variants,
        IReadOnlyDictionary<string, byte[]>? otherWarMaps,
        CancellationToken ct)
    {
        using var context = await loader.LoadAsync(customPath, fonts, variants, ct).ConfigureAwait(false);
        var installed = Render(context, ct);
        if (otherWarMaps is null)
        {
            return (installed, []);
        }

        foreach (var (path, bytes) in otherWarMaps)
        {
            context.Package.Files[FileResolver.NormPath(path)] = bytes;
        }

        // The first context keeps the pictures it has read.
        using var otherContext = PreviewPackage.CreateContext(context.Package);
        return (installed, Render(otherContext, ct));
    }

    private static List<WarMapPage> Render(RenderContext context, CancellationToken ct)
    {
        var pages = new List<WarMapPage>();
        foreach (var (name, windowId) in Pages)
        {
            ct.ThrowIfCancellationRequested();
            var window = context.Package.Windows.Find(window => window.Id.Equals(windowId, StringComparison.OrdinalIgnoreCase));
            if (window is null)
            {
                continue;
            }

            using var rendered = WindowRenderer.Render(context, window);
            using var png = rendered.Bitmap.Encode(SKEncodedImageFormat.Png, 100);
            pages.Add(new WarMapPage(name, png.ToArray(), rendered.Bitmap.Width));
        }

        return pages;
    }
}

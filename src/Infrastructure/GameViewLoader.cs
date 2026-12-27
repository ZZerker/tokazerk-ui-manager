using DaocUiForge.Core.Render;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class GameViewLoader
{
    // Always a new context, so that the open view can keep drawing with the old one until this one is ready.
    public Task<RenderContext> LoadAsync(string customPath, FontSettings fonts, VariantSelection variants, CancellationToken ct) =>
        Task.Run(
            () =>
            {
                var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(customPath));
                var package = PreviewPackage.Load(path);
                ct.ThrowIfCancellationRequested();
                PreviewPackage.ApplyVariants(package, path, variants);
                PreviewPackage.ApplyFontSettings(package, fonts);
                ct.ThrowIfCancellationRequested();
                return PreviewPackage.CreateContext(package);
            },
            ct);
}

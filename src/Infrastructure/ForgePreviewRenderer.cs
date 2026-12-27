using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ForgePreviewRenderer : IUiPreviewRenderer, IDisposable
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly SemaphoreSlim gate = new(1, 1);

    private string? cachedPath;
    private RenderContext? context;
    private Package? package;
    private VariantSelection? appliedVariants;

    public async Task<PreviewImage> RenderAsync(
        string customPath,
        string windowId,
        FontSettings settings,
        VariantSelection variants,
        CancellationToken ct)
    {
        var normalizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(customPath));

        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var context = await this.EnsureContextAsync(normalizedPath, variants, ct).ConfigureAwait(false);
            PreviewPackage.ApplyFontSettings(context.Package, settings);

            var window = context.Package.Windows.Find(w => string.Equals(w.Id, windowId, StringComparison.OrdinalIgnoreCase));
            if (window is null)
            {
                throw new PreviewWindowNotFoundException(windowId);
            }

            return await Task.Run(
                () =>
                {
                    using var rendered = WindowRenderer.Render(context, window.Node);
                    using var image = SKImage.FromBitmap(rendered.Bitmap);
                    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                    return new PreviewImage(data.ToArray(), rendered.Bitmap.Width, rendered.Bitmap.Height, rendered.Failures.Count);
                },
                ct).ConfigureAwait(false);
        }
        finally
        {
            this.gate.Release();
        }
    }

    public void Invalidate()
    {
        this.gate.Wait();
        try
        {
            this.Clear();
        }
        finally
        {
            this.gate.Release();
        }
    }

    public void Dispose()
    {
        this.gate.Wait();
        try
        {
            this.Clear();
        }
        finally
        {
            this.gate.Release();
        }

        this.gate.Dispose();
    }

    private void Clear()
    {
        this.context?.Dispose();
        this.context = null;
        this.package = null;
        this.cachedPath = null;
        this.appliedVariants = null;
    }

    private async Task<RenderContext> EnsureContextAsync(string normalizedPath, VariantSelection variants, CancellationToken ct)
    {
        if (this.package is null || !string.Equals(this.cachedPath, normalizedPath, PathComparison))
        {
            this.Clear();
            this.package = await Task.Run(
                () => PreviewPackage.Load(normalizedPath),
                ct).ConfigureAwait(false);
            this.cachedPath = normalizedPath;
        }

        if (this.context is null || this.appliedVariants != variants)
        {
            // The textures and templates of the previous choice are cached in the context.
            this.context?.Dispose();
            this.context = null;
            var loaded = this.package;
            this.context = await Task.Run(
                () =>
                {
                    PreviewPackage.ApplyVariants(loaded, normalizedPath, variants);
                    return PreviewPackage.CreateContext(loaded);
                },
                CancellationToken.None).ConfigureAwait(false);
            this.appliedVariants = variants;
        }

        ct.ThrowIfCancellationRequested();
        return this.context;
    }
}

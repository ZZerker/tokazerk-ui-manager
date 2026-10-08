using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ForgePreviewRenderer : IUiPreviewRenderer, IDisposable
{
    private static readonly IReadOnlyList<string> SkippedFolders =
        ["Maps", "Maps_large", "Maps_small", "Options", "warmap", "tokazerk_config"];

    // Windows paths are case-insensitive, Linux paths are not.
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string, XElement?> overrideCache = new(StringComparer.OrdinalIgnoreCase);

    private string? cachedPath;
    private RenderContext? context;

    public async Task<PreviewImage> RenderAsync(
        string customPath,
        string windowId,
        FontSettings settings,
        VariantSelection variants,
        CancellationToken ct)
    {
        var normalizedPath = Path.GetFullPath(customPath);

        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var context = await this.EnsureContextAsync(normalizedPath, ct).ConfigureAwait(false);
            ApplyFontSettings(context.Package, settings);

            var window = context.Package.Windows.Find(w => string.Equals(w.Id, windowId, StringComparison.OrdinalIgnoreCase));
            if (window is null)
            {
                throw new PreviewWindowNotFoundException(windowId);
            }

            return await Task.Run(
                () =>
                {
                    var overrides = this.ResolveOverrides(normalizedPath, variants);
                    using var rendered = RenderWindow(context, window, overrides);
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

    public async Task<ScenePreview> RenderSceneAsync(
        string customPath,
        FontSettings fonts,
        VariantSelection variants,
        CancellationToken ct)
    {
        var normalizedPath = Path.GetFullPath(customPath);

        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var context = await this.EnsureContextAsync(normalizedPath, ct).ConfigureAwait(false);
            ApplyFontSettings(context.Package, fonts);

            // Cancellation is checked by flag inside the worker and thrown here, where the caller's catch
            // is on the stack; a throw inside Task.Run makes the debugger break on every superseded render.
            var scenePreview = await Task.Run(
                () =>
                {
                    var overrides = this.ResolveOverrides(normalizedPath, variants);
                    using var scene = new SKBitmap(SceneLayout.WIDTH, SceneLayout.HEIGHT);
                    using var canvas = new SKCanvas(scene);
                    canvas.Clear(SKColors.Transparent);

                    var bounds = new List<SceneWindowBounds>();
                    var failures = 0;

                    // SHORTCUT: every scene render redraws all windows, even when only one font tier or variant changed.
                    foreach (var placed in SceneLayout.Windows)
                    {
                        if (ct.IsCancellationRequested)
                        {
                            return null;
                        }

                        var window = context.Package.Windows.Find(w => string.Equals(w.Id, placed.WindowId, StringComparison.OrdinalIgnoreCase));
                        if (window is null)
                        {
                            continue;
                        }

                        using var rendered = RenderWindow(context, window, overrides, placed);
                        canvas.DrawBitmap(rendered.Bitmap, placed.X, placed.Y);
                        bounds.Add(new SceneWindowBounds(placed.WindowId, placed.X, placed.Y, rendered.Bitmap.Width, rendered.Bitmap.Height));
                        failures += rendered.Failures.Count;
                    }

                    canvas.Flush();
                    using var image = SKImage.FromBitmap(scene);
                    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                    return new ScenePreview(data.ToArray(), scene.Width, scene.Height, bounds, failures);
                },
                CancellationToken.None).ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();
            return scenePreview!;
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
            this.context?.Dispose();
            this.context = null;
            this.cachedPath = null;
            this.overrideCache.Clear();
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
            this.context?.Dispose();
            this.context = null;
        }
        finally
        {
            this.gate.Release();
        }

        this.gate.Dispose();
    }

    private async Task<RenderContext> EnsureContextAsync(string normalizedPath, CancellationToken ct)
    {
        if (this.context is not null && string.Equals(this.cachedPath, normalizedPath, PathComparison))
        {
            return this.context;
        }

        this.context?.Dispose();
        this.context = null;
        this.cachedPath = null;
        this.overrideCache.Clear();

        // PackageLoader reads directly from System.IO, not IFileSystem: it belongs to the
        // external DaocUiForge.Core dependency and is not something this repo owns.
        var package = await Task.Run(() => PackageLoader.LoadFromDirectory(normalizedPath, SkippedFolders), ct).ConfigureAwait(false);
        // The preview shows the window as the game draws it, not as the editor annotates it.
        var created = new RenderContext(package, new RenderOptions { MarkMissing = false, ShowEditorHints = false });
        this.context = created;
        this.cachedPath = normalizedPath;
        ct.ThrowIfCancellationRequested();
        return created;
    }

    private static RenderedWindow RenderWindow(RenderContext context, WindowDef window, IReadOnlyDictionary<string, XElement> overrides)
    {
        if (overrides.TryGetValue(Path.GetFileName(window.File), out var node))
        {
            return WindowRenderer.Render(context, node);
        }

        return WindowRenderer.Render(context, window);
    }

    // Resizable windows (chat) are drawn at the scene size from a copy of the node, so the package stays untouched.
    // Forge grows elements only by content overflow, so the user resize is emulated here: GrowWidth/GrowHeight
    // elements gain the size difference, and the chat log fills the extra height as it does in game.
    private static RenderedWindow RenderWindow(RenderContext context, WindowDef window, IReadOnlyDictionary<string, XElement> overrides, SceneWindow placed)
    {
        if (placed.Width is null && placed.Height is null)
        {
            return RenderWindow(context, window, overrides);
        }

        var node = new XElement(overrides.TryGetValue(Path.GetFileName(window.File), out var overridden) ? overridden : window.Node);
        var growX = Resize(node, "Width", placed.Width);
        var growY = Resize(node, "Height", placed.Height);

        foreach (var element in node.Elements().Where(e => e.Name.LocalName.EndsWith("Def", StringComparison.Ordinal)))
        {
            var alignment = element.Element("Alignment");
            if (IsFlagSet(alignment, "GrowWidth"))
            {
                Grow(element, "Width", growX);
            }

            if (IsFlagSet(alignment, "GrowHeight") || element.Name.LocalName == "ChatControlDef")
            {
                Grow(element, "Height", growY);
            }
        }

        return WindowRenderer.Render(context, node);
    }

    private static int Resize(XElement node, string axis, int? size)
    {
        if (size is not { } target || !int.TryParse(node.Element(axis)?.Value, out var declared))
        {
            return 0;
        }

        node.SetElementValue(axis, target);
        return target - declared;
    }

    private static void Grow(XElement element, string axis, int delta)
    {
        if (delta != 0 && int.TryParse(element.Element(axis)?.Value, out var size))
        {
            element.SetElementValue(axis, size + delta);
        }
    }

    private static bool IsFlagSet(XElement? alignment, string flag)
    {
        return string.Equals(alignment?.Element(flag)?.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

    // Maps a window file name to the WindowTemplate of the selected variant. The Options/ choice
    // files are outside the package, so they are read directly and never written to disk.
    private Dictionary<string, XElement> ResolveOverrides(string customPath, VariantSelection variants)
    {
        var result = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);

        foreach (var variant in VariantTable.All)
        {
            var selectedId = variants.Get(variant.Kind);
            var choice = variant.Choices.FirstOrDefault(c => c.Id == selectedId)
                ?? variant.Choices.First(c => c.Id == VariantChoice.DEFAULT_ID);

            var node = this.LoadOverride(ChoiceSourcePath(customPath, variant, choice));
            if (node is not null)
            {
                result[Path.GetFileName(variant.TargetPath)] = node;
            }
        }

        return result;
    }

    private static string ChoiceSourcePath(string customPath, Variant variant, VariantChoice choice)
    {
        if (choice.SourcePath is not null)
        {
            return Path.Combine(customPath, choice.SourcePath);
        }

        var backup = Path.Combine(customPath, ConfigPaths.BACKUP_DIR, variant.TargetPath);
        if (File.Exists(backup))
        {
            return backup;
        }

        return Path.Combine(customPath, variant.TargetPath);
    }

    private XElement? LoadOverride(string sourcePath)
    {
        if (this.overrideCache.TryGetValue(sourcePath, out var cached))
        {
            return cached;
        }

        XElement? node = null;
        if (File.Exists(sourcePath))
        {
            var bytes = File.ReadAllBytes(sourcePath);
            var text = PackageLoader.XmlEncodingOf(bytes).GetString(bytes);
            node = XDocument.Parse(text).Descendants().FirstOrDefault(e => e.Name.LocalName == "WindowTemplate");
        }

        this.overrideCache[sourcePath] = node;
        return node;
    }

    private static void ApplyFontSettings(Package package, FontSettings settings)
    {
        foreach (var tier in Enum.GetValues<FontTier>())
        {
            foreach (var name in FontTierInfo.DefinitionNames(tier))
            {
                if (package.Fonts.TryGetValue(name, out var font))
                {
                    font.Height = settings.Get(tier);
                }
            }
        }
    }
}

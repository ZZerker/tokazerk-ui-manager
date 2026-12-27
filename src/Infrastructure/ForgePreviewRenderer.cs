using System.IO.Abstractions;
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
        ["maps", "Options", "warmap", "tokazerk_config"];

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static readonly FileSystem PreviewFiles = new();

    private readonly SemaphoreSlim gate = new(1, 1);

    private string? cachedPath;
    private Package? package;
    private RenderContext? context;
    private Dictionary<string, string> shownSources = [];

    public async Task<PreviewImage> RenderAsync(
        string customPath,
        string windowId,
        FontSettings settings,
        VariantSelection variants,
        CancellationToken ct)
    {
        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(
                () =>
                {
                    var context = this.PrepareContext(Path.GetFullPath(customPath), settings, variants);
                    var window = FindWindow(context, windowId) ?? throw new PreviewWindowNotFoundException(windowId);

                    using var rendered = WindowRenderer.Render(context, window);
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
        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var scenePreview = await Task.Run(
                () =>
                {
                    var context = this.PrepareContext(Path.GetFullPath(customPath), fonts, variants);
                    using var scene = new SKBitmap(SceneLayout.WIDTH, SceneLayout.HEIGHT);
                    using var canvas = new SKCanvas(scene);
                    canvas.Clear(SKColors.Transparent);

                    var bounds = new List<SceneWindowBounds>();
                    var failures = 0;

                    foreach (var placed in SceneLayout.For(variants))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            return null;
                        }

                        var window = FindWindow(context, placed.WindowId);
                        if (window is null)
                        {
                            continue;
                        }

                        using var rendered = RenderPlacedWindow(context, window, placed);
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
            this.Clear();
        }
        finally
        {
            this.gate.Release();
        }
    }

    public void Dispose()
    {
        this.Invalidate();
        this.gate.Dispose();
    }

    private void Clear()
    {
        this.context?.Dispose();
        this.context = null;
        this.package = null;
        this.cachedPath = null;
        this.shownSources = [];
    }

    private RenderContext PrepareContext(string customPath, FontSettings fonts, VariantSelection variants)
    {
        if (this.package is null || !string.Equals(this.cachedPath, customPath, PathComparison))
        {
            this.Clear();
            this.package = PackageLoader.LoadFromDirectory(customPath, SkippedFolders);
            this.cachedPath = customPath;
        }

        this.ShowVariants(this.package, customPath, variants);
        ApplyFontSettings(this.package, fonts);
        return this.context ??= new RenderContext(this.package, new RenderOptions { MarkMissing = false, ShowEditorHints = false });
    }

    private void ShowVariants(Package package, string customPath, VariantSelection variants)
    {
        var sources = FindSources(customPath, variants);
        if (this.context is not null && sources.All(source => this.shownSources.GetValueOrDefault(source.Key) == source.Value))
        {
            return;
        }

        this.context?.Dispose();
        this.context = null;

        foreach (var (file, source) in sources)
        {
            var key = FileResolver.NormPath(file);
            var bytes = File.ReadAllBytes(source);
            package.Files[key] = bytes;
            if (key.EndsWith(".xml", StringComparison.Ordinal))
            {
                package.Docs[key] = XDocument.Parse(PackageLoader.XmlEncodingOf(bytes).GetString(bytes), LoadOptions.PreserveWhitespace);
            }
        }

        PackageLoader.Reindex(package);
        AddTexturesOutsideThePackage(package, customPath);
        this.shownSources = sources;
    }

    private static Dictionary<string, string> FindSources(string customPath, VariantSelection variants)
    {
        var sources = new Dictionary<string, string>();
        foreach (var variant in VariantTable.All)
        {
            var choice = VariantTable.Resolve(variant, variants);
            foreach (var file in variant.TargetFiles)
            {
                var source = ChoiceSourcePath(customPath, variant, choice, file);
                source = File.Exists(source) ? source : Path.Combine(customPath, file);
                if (File.Exists(source))
                {
                    sources[file] = source;
                }
            }
        }

        return sources;
    }

    private static string ChoiceSourcePath(string customPath, Variant variant, VariantChoice choice, string file)
    {
        if (choice.SourceFolder is not null)
        {
            return Path.Combine(customPath, choice.SourceFolder, file);
        }

        var backup = Path.Combine(customPath, ConfigPaths.BACKUP_DIR, file);
        return File.Exists(backup) && VariantFiles.IsChoiceInstalled(PreviewFiles, customPath, variant, file)
            ? backup
            : Path.Combine(customPath, file);
    }

    private static void AddTexturesOutsideThePackage(Package package, string customPath)
    {
        if (Path.GetDirectoryName(customPath) is not { } uiPath)
        {
            return;
        }

        foreach (var texture in package.Textures.Values)
        {
            var key = FileResolver.NormPath(texture);
            var relativePath = texture.Replace('\\', '/').TrimStart('/');
            var path = key.StartsWith("custom/", StringComparison.Ordinal)
                ? Path.Combine(customPath, relativePath["custom/".Length..])
                : Path.Combine(uiPath, relativePath);
            if (!package.GameFiles.ContainsKey(key) && FileResolver.Find(package.Files, texture) is null && File.Exists(path))
            {
                package.GameFiles[key] = path;
            }
        }
    }

    private static WindowDef? FindWindow(RenderContext context, string windowId) =>
        context.Package.Windows.Find(window => string.Equals(window.Id, windowId, StringComparison.OrdinalIgnoreCase));

    private static RenderedWindow RenderPlacedWindow(RenderContext context, WindowDef window, SceneWindow placed)
    {
        if (placed.Width is null && placed.Height is null)
        {
            return WindowRenderer.Render(context, window);
        }

        var node = new XElement(window.Node);
        var growX = Resize(node, "Width", placed.Width);
        var growY = Resize(node, "Height", placed.Height);

        foreach (var element in node.Elements().Where(e => e.Name.LocalName.EndsWith("Def", StringComparison.Ordinal)))
        {
            var alignment = element.Element("Alignment");
            if (IsFlagSet(alignment, "GrowWidth"))
            {
                Grow(element, "Width", growX);
            }

            if (IsFlagSet(alignment, "GrowHeight"))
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

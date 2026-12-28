using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class ForgePreviewRenderer : IUiPreviewRenderer, IDisposable
{
    private const string PLAYER_TEMPLATE = "player_location2";

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Simulation simulation = new(PreviewValues.Samples);
    private readonly List<DrawnWindow> sceneWindows = [];

    private string? cachedPath;
    private Package? package;
    private RenderContext? context;
    private VariantSelection? shownVariants;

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
                    this.ClearScene();
                    var bounds = new List<SceneWindowBounds>();
                    var failures = 0;

                    foreach (var placed in SceneLayout.For(variants))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            this.ClearScene();
                            return null;
                        }

                        var window = FindWindow(context, placed.WindowId);
                        if (window is null)
                        {
                            continue;
                        }

                        var rendered = RenderPlacedWindow(context, window, placed);
                        this.sceneWindows.Add(new DrawnWindow(window, placed, PreviewValues.FindAdapters(window.Node), rendered));
                        var usedFonts = WindowFonts.Find(context.Package, window.Node);
                        bounds.Add(new SceneWindowBounds(placed.WindowId, placed.X, placed.Y, rendered.Bitmap.Width, rendered.Bitmap.Height, usedFonts));
                        failures += rendered.Failures.Count;
                    }

                    using var scene = this.ComposeScene();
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

    public async Task<SceneFrame?> PlaySceneAsync(TimeSpan elapsed, CancellationToken ct)
    {
        await this.gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => this.PlayScene(elapsed), ct).ConfigureAwait(false);
        }
        finally
        {
            this.gate.Release();
        }
    }

    private SceneFrame? PlayScene(TimeSpan elapsed)
    {
        if (this.context is null || this.sceneWindows.Count == 0)
        {
            return null;
        }

        var changed = this.simulation.Step(elapsed.TotalSeconds);
        this.context.Reference = this.simulation.Apply();

        var redrawn = false;
        for (var i = 0; i < this.sceneWindows.Count; i++)
        {
            var drawn = this.sceneWindows[i];
            if (!drawn.Adapters.Overlaps(changed))
            {
                continue;
            }

            var picture = RenderPlacedWindow(this.context, drawn.Window, drawn.Placed);
            drawn.Picture.Dispose();
            this.sceneWindows[i] = drawn with { Picture = picture };
            redrawn = true;
        }

        if (!redrawn)
        {
            return null;
        }

        using var scene = this.ComposeScene();
        return new SceneFrame(scene.Bytes, scene.Width, scene.Height);
    }

    private SKBitmap ComposeScene()
    {
        var scene = new SKBitmap(new SKImageInfo(SceneLayout.WIDTH, SceneLayout.HEIGHT, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(scene);
        canvas.Clear(SKColors.Transparent);
        foreach (var drawn in this.sceneWindows)
        {
            canvas.DrawBitmap(drawn.Picture.Bitmap, drawn.Placed.X, drawn.Placed.Y);
        }

        canvas.Flush();
        return scene;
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

    private void ClearScene()
    {
        foreach (var drawn in this.sceneWindows)
        {
            drawn.Picture.Dispose();
        }

        this.sceneWindows.Clear();
    }

    private void Clear()
    {
        this.ClearScene();
        this.context?.Dispose();
        this.context = null;
        this.package = null;
        this.cachedPath = null;
        this.shownVariants = null;
    }

    private RenderContext PrepareContext(string customPath, FontSettings fonts, VariantSelection variants)
    {
        if (this.package is null || !string.Equals(this.cachedPath, customPath, PathComparison))
        {
            this.Clear();
            this.package = PreviewPackage.Load(customPath);
            this.cachedPath = customPath;
        }

        if (this.context is null || this.shownVariants != variants)
        {
            this.ClearScene();
            this.context?.Dispose();
            this.context = null;
            PreviewPackage.ApplyVariants(this.package, customPath, variants);
            this.context = PreviewPackage.CreateContext(this.package);
            this.context.Reference = this.simulation.Apply();
            this.shownVariants = variants;
        }

        PreviewPackage.ApplyFontSettings(this.package, fonts);
        return this.context;
    }

    private static WindowDef? FindWindow(RenderContext context, string windowId) =>
        context.Package.Windows.Find(window => string.Equals(window.Id, windowId, StringComparison.OrdinalIgnoreCase));

    private static RenderedWindow RenderPlacedWindow(RenderContext context, WindowDef window, SceneWindow placed)
    {
        if (placed.Width is null && placed.Height is null && placed.Player is null)
        {
            return WindowRenderer.Render(context, window);
        }

        var node = new XElement(window.Node);
        if (placed.Player is { } player)
        {
            node.Add(PlayerPosition(player));
        }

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

    private static XElement PlayerPosition(ScenePlayer player) =>
        new(
            "ImageAreaDef",
            new XElement("Position", new XElement("X", player.X), new XElement("Y", player.Y)),
            new XElement("TemplateName", PLAYER_TEMPLATE));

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

    private sealed record DrawnWindow(WindowDef Window, SceneWindow Placed, IReadOnlySet<string> Adapters, RenderedWindow Picture);
}

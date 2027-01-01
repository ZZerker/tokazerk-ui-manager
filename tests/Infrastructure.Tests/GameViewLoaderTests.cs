using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

internal static class RealPackageLocator
{
    public const string SKIP_REASON = "Set TOKAZERK_UI_PACKAGE to a TokaZerk UI folder, in the environment or in .env (see .env.example)";

    private const string VARIABLE = "TOKAZERK_UI_PACKAGE";

    public static string ResolvePath()
    {
        var fromEnv = Environment.GetEnvironmentVariable(VARIABLE);
        return string.IsNullOrEmpty(fromEnv) ? ReadEnvFile() : fromEnv;
    }

    public static bool IsAvailable()
    {
        return File.Exists(Path.Combine(ResolvePath(), "assets.xml"));
    }

    private static string ReadEnvFile()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var file = Path.Combine(folder.FullName, ".env");
            if (File.Exists(file))
            {
                var line = File.ReadLines(file).FirstOrDefault(l => l.StartsWith(VARIABLE + "=", StringComparison.Ordinal));
                return line?[(VARIABLE.Length + 1)..].Trim() ?? "";
            }
        }

        return "";
    }
}

public sealed class RealPackageFactAttribute : FactAttribute
{
    public RealPackageFactAttribute()
    {
        if (!RealPackageLocator.IsAvailable())
        {
            this.Skip = RealPackageLocator.SKIP_REASON;
        }
    }
}

public sealed class RealPackageTheoryAttribute : TheoryAttribute
{
    public RealPackageTheoryAttribute()
    {
        if (!RealPackageLocator.IsAvailable())
        {
            this.Skip = RealPackageLocator.SKIP_REASON;
        }
    }
}

public class GameViewLoaderTests
{
    private readonly GameViewLoader loader = new();

    [RealPackageTheory]
    [InlineData("stats_group", FontTier.Small, 10, 14)]
    [InlineData("custom15_window", FontTier.Large, 12, 16)]
    public async Task ApplyFonts_TierChanged_LooksDifferentWithoutLoadingAgain(string windowId, FontTier tier, int firstPx, int secondPx)
    {
        using var context = await this.LoadAsync(new VariantSelection());

        this.loader.ApplyFonts(context, FontSettings.Default.With(tier, firstPx));
        var first = Draw(context, windowId);
        this.loader.ApplyFonts(context, FontSettings.Default.With(tier, secondPx));

        Assert.NotEqual(first, Draw(context, windowId));
    }

    [RealPackageTheory]
    [InlineData("chat", FontTier.Small, FontTier.Large)]
    [InlineData("performance", FontTier.Small)]
    [InlineData("custom2_window", FontTier.Large)]
    public async Task WindowFonts_Find_ReportsTheFontsOfAWindow(string windowId, params FontTier[] expected)
    {
        using var context = await this.LoadAsync(new VariantSelection());

        Assert.Equal(expected, WindowFonts.Find(context.Package, Find(context, windowId).Node));
    }

    [RealPackageTheory]
    [InlineData(VariantChoice.DEFAULT_ID)]
    [InlineData(VariantTable.OLD_FRONTIERS_ID)]
    public async Task LoadAsync_PointerChanged_ShowsThePlayerOnTheWarMap(string warMap)
    {
        var selection = new VariantSelection().With(VariantKind.WarMap, warMap);
        using var pink = await this.LoadAsync(selection);
        using var red = await this.LoadAsync(selection.With(VariantKind.MapPointer, VariantTable.RED_POINTER_ID));

        Assert.NotEqual(PlayerPixels(pink), PlayerPixels(red));
    }

    [RealPackageFact]
    public async Task LoadAsync_EveryWindowChoice_LooksDifferentFromTheDefault()
    {
        using var defaults = await this.LoadAsync(new VariantSelection());
        var original = DrawLayout(defaults);

        foreach (var variant in VariantTable.All)
        {
            foreach (var choice in variant.Choices.Where(c => c.Id != VariantChoice.DEFAULT_ID))
            {
                using var changed = await this.LoadAsync(new VariantSelection().With(variant.Kind, choice.Id));
                Assert.False(original.SequenceEqual(DrawLayout(changed)), $"{variant.Label}: {choice.Label} looks like the default");
            }
        }
    }

    [RealPackageTheory]
    [InlineData(VariantChoice.DEFAULT_ID)]
    [InlineData(VariantTable.OLD_FRONTIERS_ID)]
    public async Task WarMapRenderer_RenderAsync_DrawsADifferentPageForEachRealm(string warMap)
    {
        var (pages, other) = await new WarMapRenderer(this.loader).RenderAsync(
            RealPackageLocator.ResolvePath(), FontSettings.Default, new VariantSelection(WarMap: warMap), null, CancellationToken.None);

        Assert.Empty(other);
        Assert.Equal(["Albion", "Midgard", "Hibernia", "Agramon"], pages.Select(page => page.Name));
        Assert.Equal(pages.Count, pages.Select(page => Convert.ToHexString(page.Png)).Distinct().Count());
    }

    [RealPackageTheory]
    [InlineData("new_group_window")]
    [InlineData("custom4_window")]
    [InlineData("custom10_window")]
    public async Task LoadAsync_Group_ShowsEveryStatusSymbolOnce(string windowId)
    {
        using var context = await this.LoadAsync(new VariantSelection());
        using var rendered = WindowRenderer.Render(context, Find(context, windowId));

        var shown = rendered.Elements
            .Where(element => element.Visible && (element.Def.Element("AdapterName")?.Value.StartsWith("group_status", StringComparison.Ordinal) ?? false))
            .Select(element => element.Def.Element("TemplateName")!.Value.Split('_')[^1])
            .Order(StringComparer.Ordinal);

        Assert.Equal(["diz", "mez", "ns", "psn", "root", "stun"], shown);
    }

    [RealPackageFact]
    public async Task EveryWindowOption_BelongsToAWindowOfTheGameView()
    {
        using var context = await this.LoadAsync(new VariantSelection());
        var shown = SceneLayout.Windows
            .Where(placed => ClientWindows.Find(context.Package, placed.WindowId) is null)
            .Select(placed => Path.GetFileName(Find(context, placed.WindowId).File))
            .ToList();

        Assert.All(VariantTable.Selectable, variant => Assert.NotEmpty(variant.WindowFiles.Intersect(shown, StringComparer.OrdinalIgnoreCase)));
    }

    [RealPackageFact]
    public async Task WarMapRenderer_RenderAsync_DrawsTheOtherWarMapsWithoutInstallingThem()
    {
        // The map of another realm is as good as one without names.
        var path = RealPackageLocator.ResolvePath();
        var otherWarMaps = new Dictionary<string, byte[]>
        {
            ["warmap/alb/nf_albmap.tga"] = await File.ReadAllBytesAsync(Path.Combine(path, "warmap", "hib", "nf_hibmap.tga")),
        };

        var (installed, other) = await new WarMapRenderer(this.loader).RenderAsync(
            path, FontSettings.Default, new VariantSelection(), otherWarMaps, CancellationToken.None);

        Assert.NotEqual(installed[0].Png, other[0].Png);
        Assert.Equal(installed[1].Png, other[1].Png);
    }

    private Task<RenderContext> LoadAsync(VariantSelection variants) =>
        this.loader.LoadAsync(RealPackageLocator.ResolvePath(), FontSettings.Default, variants, CancellationToken.None);

    private static DaocUiForge.Core.Model.WindowDef Find(RenderContext context, string windowId) =>
        context.Package.Windows.Single(window => window.Id.Equals(windowId, StringComparison.OrdinalIgnoreCase));

    private static byte[] Draw(RenderContext context, string windowId)
    {
        using var rendered = WindowRenderer.Render(context, Find(context, windowId));
        Assert.Empty(rendered.Failures);
        return rendered.Bitmap.Bytes;
    }

    private static byte[] DrawLayout(RenderContext context) =>
        [.. SceneLayout.Windows
            .Where(placed => ClientWindows.Find(context.Package, placed.WindowId) is null)
            .SelectMany(placed => Draw(context, placed.WindowId))];

    private static SKColor[] PlayerPixels(RenderContext context)
    {
        var placed = SceneLayout.Windows.Single(window => window.Player is not null);
        using var rendered = WindowRenderer.Render(context, Find(context, placed.WindowId));
        return Enumerable.Range(0, 19 * 19)
            .Select(i => rendered.Bitmap.GetPixel(placed.Player!.X + i % 19, placed.Player.Y + i / 19))
            .ToArray();
    }
}

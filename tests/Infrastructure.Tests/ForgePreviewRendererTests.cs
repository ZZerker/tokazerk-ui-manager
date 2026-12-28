using SkiaSharp;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

internal static class RealPackageLocator
{
    public static string ResolvePath()
    {
        var fromEnv = Environment.GetEnvironmentVariable("TOKAZERK_UI_PACKAGE");
        return string.IsNullOrEmpty(fromEnv) ? @"D:\PrivatProjects\TokaZerk_UI_Projects\tokajerui-refactor" : fromEnv;
    }

    public static bool IsAvailable()
    {
        return File.Exists(Path.Combine(ResolvePath(), "assets.xml"));
    }
}

public sealed class RealPackageFactAttribute : FactAttribute
{
    public RealPackageFactAttribute()
    {
        if (!RealPackageLocator.IsAvailable())
        {
            this.Skip = "Set TOKAZERK_UI_PACKAGE to a TokaZerk UI folder";
        }
    }
}

public sealed class RealPackageTheoryAttribute : TheoryAttribute
{
    public RealPackageTheoryAttribute()
    {
        if (!RealPackageLocator.IsAvailable())
        {
            this.Skip = "Set TOKAZERK_UI_PACKAGE to a TokaZerk UI folder";
        }
    }
}

public class ForgePreviewRendererTests
{
    [RealPackageTheory]
    [InlineData("stats_group", FontTier.Small, 10, 14)]
    [InlineData("custom15_window", FontTier.Large, 12, 16)]
    public async Task RenderAsync_TierChanged_ProducesDifferentPngsWithoutFailures(string windowId, FontTier tier, int firstPx, int secondPx)
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        var first = await renderer.RenderAsync(path, windowId, FontSettings.Default.With(tier, firstPx), new VariantSelection(), CancellationToken.None);
        var second = await renderer.RenderAsync(path, windowId, FontSettings.Default.With(tier, secondPx), new VariantSelection(), CancellationToken.None);

        Assert.Equal(0, first.FailureCount);
        Assert.Equal(0, second.FailureCount);
        Assert.True(first.Width > 0);
        Assert.True(second.Width > 0);
        Assert.NotEqual(first.PngBytes, second.PngBytes);
    }

    [RealPackageFact]
    public async Task RenderAsync_UnknownWindow_Throws()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        await Assert.ThrowsAsync<PreviewWindowNotFoundException>(
            () => renderer.RenderAsync(path, "does_not_exist", FontSettings.Default, new VariantSelection(), CancellationToken.None));
    }

    [RealPackageFact]
    public async Task RenderSceneAsync_ReturnsBoundsOnlyForWindowsInPackage()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        var scene = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);

        Assert.Equal(SceneLayout.WIDTH, scene.Width);
        Assert.Equal(SceneLayout.HEIGHT, scene.Height);
        Assert.NotEmpty(scene.Windows);
        Assert.All(scene.Windows, bounds =>
        {
            Assert.Contains(SceneLayout.Windows, placed => placed.WindowId == bounds.WindowId && placed.X == bounds.X && placed.Y == bounds.Y);
            Assert.True(bounds.Width > 0);
            Assert.True(bounds.Height > 0);
        });
    }

    [RealPackageTheory]
    [InlineData("chat", FontTier.Small, FontTier.Large)]
    [InlineData("performance", FontTier.Small)]
    [InlineData("custom2_window", FontTier.Large)]
    public async Task RenderSceneAsync_ReportsTheFontsOfAWindow(string windowId, params FontTier[] expected)
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        var scene = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);

        Assert.Equal(expected, scene.Windows.Single(window => window.WindowId == windowId).Fonts);
    }

    [RealPackageFact]
    public async Task PlaySceneAsync_ValuesMoveOnAndStayAfterAFontChange()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();
        Assert.Null(await renderer.PlaySceneAsync(TimeSpan.FromSeconds(1), CancellationToken.None));

        var start = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);
        var first = await renderer.PlaySceneAsync(TimeSpan.FromSeconds(12), CancellationToken.None);
        var second = await renderer.PlaySceneAsync(TimeSpan.FromSeconds(3), CancellationToken.None);
        var again = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);

        Assert.Equal(SceneLayout.WIDTH * SceneLayout.HEIGHT * 4, first!.PremultipliedBgra.Length);
        Assert.NotEqual(first.PremultipliedBgra, second!.PremultipliedBgra);
        Assert.NotEqual(start.PngBytes, again.PngBytes);
        using var restored = SKBitmap.Decode(again.PngBytes, new SKImageInfo(again.Width, again.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.Equal(CountPainted(second.PremultipliedBgra), CountPainted(restored.Bytes));
    }

    private static int CountPainted(byte[] bgra) => Enumerable.Range(0, bgra.Length / 4).Count(pixel => bgra[(pixel * 4) + 3] != 0);

    [RealPackageFact]
    public async Task RenderSceneAsync_FontTierChanged_ProducesDifferentPng()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        var first = await renderer.RenderSceneAsync(path, FontSettings.Default.With(FontTier.Small, 10), new VariantSelection(), CancellationToken.None);
        var second = await renderer.RenderSceneAsync(path, FontSettings.Default.With(FontTier.Small, 14), new VariantSelection(), CancellationToken.None);

        Assert.NotEqual(first.PngBytes, second.PngBytes);
    }

    [RealPackageTheory]
    [InlineData(VariantChoice.DEFAULT_ID)]
    [InlineData(VariantTable.OLD_FRONTIERS_ID)]
    public async Task RenderSceneAsync_PointerChanged_ShowsThePlayerOnTheWarMap(string warMap)
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();
        var selection = new VariantSelection().With(VariantKind.WarMap, warMap);

        var pink = await renderer.RenderSceneAsync(path, FontSettings.Default, selection, CancellationToken.None);
        var red = await renderer.RenderSceneAsync(path, FontSettings.Default, selection.With(VariantKind.MapPointer, VariantTable.RED_POINTER_ID), CancellationToken.None);

        var placed = SceneLayout.Windows.Single(window => window.Player is not null);
        Assert.NotEqual(PlayerPixels(pink, placed), PlayerPixels(red, placed));
    }

    private static SKColor[] PlayerPixels(ScenePreview scene, SceneWindow placed)
    {
        using var picture = SKBitmap.Decode(scene.PngBytes);
        var left = placed.X + placed.Player!.X;
        var top = placed.Y + placed.Player.Y;
        return Enumerable.Range(0, 19 * 19).Select(i => picture.GetPixel(left + i % 19, top + i / 19)).ToArray();
    }

    [RealPackageFact]
    public async Task RenderSceneAsync_EveryWindowChoice_LooksDifferentAndSwitchesBack()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();
        var original = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);

        foreach (var variant in VariantTable.All)
        {
            foreach (var choice in variant.Choices.Where(c => c.Id != VariantChoice.DEFAULT_ID))
            {
                var selection = new VariantSelection().With(variant.Kind, choice.Id);
                var changed = await renderer.RenderSceneAsync(path, FontSettings.Default, selection, CancellationToken.None);

                Assert.Equal(0, changed.FailureCount);
                Assert.False(original.PngBytes.AsSpan().SequenceEqual(changed.PngBytes), $"{variant.Label}: {choice.Label} looks like the default");
            }
        }

        var restored = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);
        Assert.Equal(original.PngBytes, restored.PngBytes);
    }
}

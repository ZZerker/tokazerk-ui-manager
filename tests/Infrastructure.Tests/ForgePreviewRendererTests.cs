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
        return string.IsNullOrEmpty(fromEnv) ? @"D:\PrivatProjects\tokajerui.git" : fromEnv;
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
    // stats_group draws with TokaSmall only and chat with TokaLarge only, so each tier is
    // checked on a window that actually uses it.
    [RealPackageTheory]
    [InlineData("stats_group", FontTier.Small, 10, 14)]
    [InlineData("chat", FontTier.Large, 12, 16)]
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

    [RealPackageFact]
    public async Task RenderSceneAsync_FontTierChanged_ProducesDifferentPng()
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();

        var first = await renderer.RenderSceneAsync(path, FontSettings.Default.With(FontTier.Small, 10), new VariantSelection(), CancellationToken.None);
        var second = await renderer.RenderSceneAsync(path, FontSettings.Default.With(FontTier.Small, 14), new VariantSelection(), CancellationToken.None);

        Assert.NotEqual(first.PngBytes, second.PngBytes);
    }

    [RealPackageFact]
    public async Task RenderSceneAsync_PurpleTargetWindow_ChangesPng()
    {
        var path = RealPackageLocator.ResolvePath();
        var purpleFile = Path.Combine(path, "Options", "TargetWindow", "purple", "custom2_window.xml");
        Assert.True(File.Exists(purpleFile), "The package must contain the purple target window choice");
        using var renderer = new ForgePreviewRenderer();

        var blue = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(), CancellationToken.None);
        var purple = await renderer.RenderSceneAsync(path, FontSettings.Default, new VariantSelection(TargetWindow: "purple"), CancellationToken.None);

        Assert.NotEqual(blue.PngBytes, purple.PngBytes);
    }
}

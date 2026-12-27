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
    [InlineData("custom6_window", FontTier.Large, 12, 16)]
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

    [RealPackageTheory]
    [InlineData(VariantKind.TargetWindow, "purple", "custom2_window")]
    [InlineData(VariantKind.Performance, "signal", "performance")]
    [InlineData(VariantKind.NewSummaryWindow, "hud", "new_summary_window")]
    [InlineData(VariantKind.RealmWar, "of", "realmwar_alb")]
    [InlineData(VariantKind.RealmWarSymbols, "classic", "realmwar_alb")]
    [InlineData(VariantKind.MapPointer, "red_classic", "map_window")]
    [InlineData(VariantKind.MapPointer, "red", "map_window")]
    public async Task RenderAsync_Option_ChangesPngAndBack(VariantKind kind, string choiceId, string windowId)
    {
        var path = RealPackageLocator.ResolvePath();
        using var renderer = new ForgePreviewRenderer();
        var selection = new VariantSelection();

        var before = await renderer.RenderAsync(path, windowId, FontSettings.Default, selection, CancellationToken.None);
        var changed = await renderer.RenderAsync(path, windowId, FontSettings.Default, selection.With(kind, choiceId), CancellationToken.None);
        var after = await renderer.RenderAsync(path, windowId, FontSettings.Default, selection, CancellationToken.None);

        Assert.Equal(0, changed.FailureCount);
        Assert.NotEqual(before.PngBytes, changed.PngBytes);
        Assert.Equal(before.PngBytes, after.PngBytes);
    }
}

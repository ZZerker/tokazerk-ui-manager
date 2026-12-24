using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class UpdateUiTests
{
    private static readonly ReleaseInfo Release = new(new SemVer(1, 0, 13), "v1.0.13", "TokaZerkUI-v1.0.13.zip", "https://example.test/asset.zip", "");

    private static InstallUi BuildInstallUi(StubSettingsRepository settingsRepository) =>
        new(
            new StubReleaseSource(),
            new StubUiArchiveStore(),
            new StubInstalledUiReader { InstalledUi = new InstalledUi(InstalledUiKind.Other, null) },
            settingsRepository,
            new StubPreviewRenderer());

    private static StubReleaseSource BuildMapReleases() =>
        new()
        {
            ReleaseByRepo = { [ReleaseRepositories.MAPS_REPO] = new ReleaseInfo(new SemVer(1, 0, 0), "v1.0.0", "daoc-ui-maps-256-labels.zip", "https://example.test/maps.zip", "") },
        };

    private static ApplyMapPack BuildApplyMapPack(StubSettingsRepository settingsRepository, StubMapPackStore mapPackStore) =>
        new(BuildMapReleases(), new StubUiArchiveStore(), mapPackStore, settingsRepository);

    private static ApplyWarMaps BuildApplyWarMaps(StubSettingsRepository settingsRepository, StubWarMapStore warMapStore) =>
        new(BuildMapReleases(), new StubUiArchiveStore(), warMapStore, settingsRepository);

    [Fact]
    public async Task ReappliesSavedFontsAndVariantsAndClearsBackupFirst()
    {
        var savedSettings = UiSettings.Default with
        {
            Fonts = FontSettings.Default.With(FontTier.Large, FontTierInfo.DefaultPx(FontTier.Large) + 4),
            Variants = new VariantSelection(TargetWindow: "purple", MapSize: "256-labels", WarMapZoneNames: true),
        };
        var settingsRepository = new StubSettingsRepository { Stored = savedSettings };
        var fontDefinitionStore = new StubFontDefinitionStore();
        var variantStore = new StubVariantStore();
        var backupStore = new StubBackupStore();
        var mapPackStore = new StubMapPackStore();
        var warMapStore = new StubWarMapStore();
        var useCase = new UpdateUi(BuildInstallUi(settingsRepository), fontDefinitionStore, variantStore, settingsRepository, backupStore, BuildApplyMapPack(settingsRepository, mapPackStore), BuildApplyWarMaps(settingsRepository, warMapStore));

        var result = await useCase.ExecuteAsync("custom", ServerKind.Eden, Release, null, CancellationToken.None);

        Assert.True(result.Install.Success);
        Assert.True(backupStore.Cleared);
        Assert.Contains("Fonts", result.Reapplied);
        Assert.Contains("TargetWindow", result.Reapplied);
        Assert.Contains("Maps", result.Reapplied);
        Assert.Equal(1, mapPackStore.Applied.Count);
        Assert.Contains("War maps", result.Reapplied);
        Assert.Equal("labels", warMapStore.Installed?.SetId);
        Assert.Equal(savedSettings.Fonts, fontDefinitionStore.LastWritten);
        Assert.Single(variantStore.Applied);
        Assert.Equal("purple", variantStore.Applied[0].Choice.Id);
    }

    [Fact]
    public async Task SquareBarsAreReappliedWithTheirTargetWindow()
    {
        var settingsRepository = new StubSettingsRepository { Stored = UiSettings.Default with { Variants = new VariantSelection(FloatingBars: "square") } };
        var variantStore = new StubVariantStore();
        var useCase = new UpdateUi(BuildInstallUi(settingsRepository), new StubFontDefinitionStore(), variantStore, settingsRepository, new StubBackupStore(), BuildApplyMapPack(settingsRepository, new StubMapPackStore()), BuildApplyWarMaps(settingsRepository, new StubWarMapStore()));

        await useCase.ExecuteAsync("custom", ServerKind.Eden, Release, null, CancellationToken.None);

        Assert.Equal([VariantKind.FloatingBars, VariantKind.TargetWindow], variantStore.Applied.Select(a => a.Variant.Kind));
        Assert.All(variantStore.Applied, a => Assert.Equal("Options/FloatingBars/square", a.Choice.SourceFolder));
    }

    [Fact]
    public async Task VariantStoreFailureIsReportedWithoutStoppingFontReapply()
    {
        var savedSettings = UiSettings.Default with
        {
            Fonts = FontSettings.Default.With(FontTier.Large, FontTierInfo.DefaultPx(FontTier.Large) + 4),
            Variants = new VariantSelection(TargetWindow: "purple", MapSize: "256-labels"),
        };
        var settingsRepository = new StubSettingsRepository { Stored = savedSettings };
        var fontDefinitionStore = new StubFontDefinitionStore();
        var variantStore = new ThrowingVariantStore();
        var backupStore = new StubBackupStore();
        var mapPackStore = new StubMapPackStore();
        var useCase = new UpdateUi(BuildInstallUi(settingsRepository), fontDefinitionStore, variantStore, settingsRepository, backupStore, BuildApplyMapPack(settingsRepository, mapPackStore), BuildApplyWarMaps(settingsRepository, new StubWarMapStore()));

        var result = await useCase.ExecuteAsync("custom", ServerKind.Eden, Release, null, CancellationToken.None);

        Assert.Contains("Fonts", result.Reapplied);
        Assert.Contains(result.Failed, f => f.StartsWith("TargetWindow", StringComparison.Ordinal));
    }

    private sealed class ThrowingVariantStore : IVariantStore
    {
        public Task ApplyAsync(string customPath, Variant variant, VariantChoice choice, CancellationToken ct) =>
            throw new IOException("Could not write variant");
    }
}

using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class ResetAllTests
{
    [Fact]
    public async Task WritesDefaultFonts_AndDefaultVariants_AndDefaultSettings()
    {
        var fontStore = new StubFontDefinitionStore { Stored = FontSettings.Default with { Large = 20 } };
        var variantStore = new StubVariantStore();
        var mapPackStore = new StubMapPackStore();
        var settingsRepository = new StubSettingsRepository
        {
            Stored = new UiSettings(FontSettings.Default with { Large = 20 }, new VariantSelection(MapSize: "512-nolabels")),
        };
        var releaseSource = new StubReleaseSource
        {
            ReleaseByRepo = { [ReleaseRepositories.MAPS_REPO] = new ReleaseInfo(new SemVer(1, 0, 0), "v1.0.0", "daoc-ui-maps-512-labels.zip", "https://example.test/maps.zip", "") },
        };
        var applyMapPack = new ApplyMapPack(releaseSource, new StubUiArchiveStore(), mapPackStore, settingsRepository, new StubInstalledUiReader());
        var warMapStore = new StubWarMapStore();
        var applyWarMaps = new ApplyWarMaps(releaseSource, new StubUiArchiveStore(), warMapStore, settingsRepository);
        var useCase = new ResetAll(fontStore, variantStore, applyMapPack, applyWarMaps, settingsRepository);

        var result = await useCase.ExecuteAsync("custom", ServerKind.Eden, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(FontSettings.Default, fontStore.LastWritten);
        Assert.Equal(VariantTable.All.Count, variantStore.Applied.Count);
        Assert.All(variantStore.Applied, a => Assert.Equal("default", a.Choice.Id));
        Assert.Equal(new InstalledMapPack("512-labels", "v1.0.0"), mapPackStore.Installed);
        Assert.Equal(new InstalledWarMaps("labels", "v1.0.0"), warMapStore.Installed);
        Assert.Equal(UiSettings.Default, settingsRepository.Stored);
    }
}

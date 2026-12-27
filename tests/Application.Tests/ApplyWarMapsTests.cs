using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class ApplyWarMapsTests
{
    private readonly StubReleaseSource releaseSource = new();
    private readonly StubUiArchiveStore archiveStore = new();
    private readonly StubWarMapStore warMapStore = new();
    private readonly StubSettingsRepository settingsRepository = new();

    private ApplyWarMaps CreateUseCase() => new(this.releaseSource, this.archiveStore, this.warMapStore, this.settingsRepository);

    private void Publish() =>
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] =
            new ReleaseInfo(new SemVer(1, 5, 0), "v1.5.0", "warmaps.zip", "https://example.test/warmaps.zip", string.Empty);

    [Theory]
    [InlineData(true, ServerKind.Eden, "daoc-ui-maps-warmaps-labels.zip")]
    [InlineData(false, ServerKind.Eden, "daoc-ui-maps-warmaps-nolabels.zip")]
    public async Task InstallsTheChosenSetAndSavesTheChoice(bool zoneNames, ServerKind server, string assetName)
    {
        this.Publish();
        var warMaps = new WarMapSet(zoneNames);

        var result = await this.CreateUseCase().ExecuteAsync("custom", server, warMaps, null, CancellationToken.None);

        Assert.True(result.Success);
        var filter = Assert.Single(this.releaseSource.Filters);
        Assert.True(filter(assetName));
        Assert.False(filter(new WarMapSet(!zoneNames).AssetName(server)));
        Assert.Equal(new InstalledWarMaps(warMaps.Id, "v1.5.0"), this.warMapStore.Installed);
        Assert.Equal(zoneNames, this.settingsRepository.Stored?.Variants.WarMapZoneNames);
        Assert.Equal(["DiscardDownload"], this.archiveStore.Calls);
    }

    [Fact]
    public async Task BlackthornKeepsTheWarMapOfTheUi()
    {
        this.Publish();
        this.warMapStore.Installed = new InstalledWarMaps("labels", "v1.4.0");

        Assert.True((await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Blackthorn, new WarMapSet(false), null, CancellationToken.None)).Success);

        Assert.Null(await this.CreateUseCase().FindUpdateAsync("custom", ServerKind.Blackthorn, CancellationToken.None));
        Assert.Equal(0, this.warMapStore.ApplyCalls);
    }

    [Fact]
    public async Task InstalledSetIsNotDownloadedAgain()
    {
        this.warMapStore.Installed = new InstalledWarMaps("nolabels", "v1.5.0");

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, new WarMapSet(false), null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Empty(this.releaseSource.Downloads);
        Assert.Equal(0, this.warMapStore.ApplyCalls);
    }

    [Fact]
    public async Task MissingReleaseFailsAndKeepsTheSavedChoice()
    {
        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, new WarMapSet(true), null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Eden", result.Error);
        Assert.Null(this.settingsRepository.Stored);
    }
}

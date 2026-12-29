using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class ApplyMapPackTests
{
    private static readonly MapPack Pack = new(1024, false);

    private readonly StubReleaseSource releaseSource = new();
    private readonly StubUiArchiveStore archiveStore = new();
    private readonly StubMapPackStore mapPackStore = new();
    private readonly StubSettingsRepository settingsRepository = new();

    private readonly StubInstalledUiReader installedUiReader = new();

    private ApplyMapPack CreateUseCase() => new(this.releaseSource, this.archiveStore, this.mapPackStore, this.settingsRepository, this.installedUiReader);

    [Fact]
    public async Task FourKUiGetsTheLargestMapsAndRemembersTheChosenSize()
    {
        this.Publish();
        this.installedUiReader.InstalledUi = new InstalledUi(InstalledUiKind.TokaZerk, new SemVer(2, 1, 0), UiSize.FourK);

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, new MapPack(256, false), null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("1024-nolabels", this.mapPackStore.Installed?.PackId);
        Assert.Equal([new MapPack(1024, false)], this.mapPackStore.MapWindows);
        Assert.Equal("256-nolabels", this.settingsRepository.Stored?.Variants.MapSize);
    }

    private void Publish() =>
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] =
            new ReleaseInfo(new SemVer(1, 0, 0), "v1.0.0", Pack.AssetName(ServerKind.Eden), "https://example.test/pack.zip", string.Empty);

    [Fact]
    public async Task InstalledPackIsNotDownloadedAgain()
    {
        this.mapPackStore.Installed = new InstalledMapPack(Pack.Id, "v1.0.0");

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, Pack, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Empty(this.releaseSource.Filters);
        Assert.Empty(this.mapPackStore.Applied);
        Assert.Equal([Pack], this.mapPackStore.MapWindows);
        Assert.Equal(Pack.Id, this.settingsRepository.Stored?.Variants.MapSize);
    }

    [Fact]
    public async Task DefaultPackIsDownloadedToo()
    {
        this.Publish();

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, MapPack.Default, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(new InstalledMapPack(MapPack.DEFAULT_ID, "v1.0.0"), this.mapPackStore.Installed);
    }

    [Fact]
    public async Task PackDownloadsAppliesSavesAndDiscards()
    {
        this.Publish();

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, Pack, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(["download.zip"], this.mapPackStore.Applied);
        Assert.Equal(["DiscardDownload"], this.archiveStore.Calls);
        Assert.Equal(Pack.Id, this.settingsRepository.Stored?.Variants.MapSize);
        var filter = Assert.Single(this.releaseSource.Filters);
        Assert.True(filter(Pack.AssetName(ServerKind.Eden)));
        Assert.False(filter(MapPack.Default.AssetName(ServerKind.Eden)));
        Assert.Empty(this.releaseSource.IncludePreReleaseRequests);
    }

    [Theory]
    [InlineData("512-labels")]
    [InlineData("512-nolabels")]
    public async Task EdenMapsOnBlackthornAreReplacedOnce(string installedPack)
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] =
            new ReleaseInfo(new SemVer(1, 4, 0), "v1.4.0-blackthorn", "pack.zip", "https://example.test/pack.zip", string.Empty);
        this.mapPackStore.Installed = new InstalledMapPack(installedPack, "v1.5.0");
        Assert.NotNull(await this.CreateUseCase().FindUpdateAsync("custom", ServerKind.Blackthorn, CancellationToken.None));

        Assert.True((await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Blackthorn, MapPack.Default, null, CancellationToken.None)).Success);
        Assert.True((await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Blackthorn, MapPack.Default, null, CancellationToken.None)).Success);

        Assert.Single(this.mapPackStore.Applied);
        Assert.All(this.releaseSource.Filters, filter => Assert.True(filter("blackthorn-ui-maps-512-nolabels.zip")));
        Assert.Equal(new InstalledMapPack("512-nolabels", "v1.4.0-blackthorn"), this.mapPackStore.Installed);
        Assert.Null(await this.CreateUseCase().FindUpdateAsync("custom", ServerKind.Blackthorn, CancellationToken.None));
    }

    [Fact]
    public async Task MissingReleaseFailsWithoutTouchingMaps()
    {
        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Blackthorn, Pack, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains(Pack.Id, result.Error);
        Assert.Contains("Blackthorn", result.Error);
        Assert.Empty(this.mapPackStore.Applied);
        Assert.Null(this.settingsRepository.Stored);
    }

    [Fact]
    public async Task DownloadFailureFailsAndDiscardsDownload()
    {
        this.Publish();
        this.releaseSource.DownloadException = new HttpRequestException("network down");

        var result = await this.CreateUseCase().ExecuteAsync("custom", ServerKind.Eden, Pack, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("GitHub cannot be reached", result.Error);
        Assert.Empty(this.mapPackStore.Applied);
        Assert.Equal(["DiscardDownload"], this.archiveStore.Calls);
        Assert.Null(this.settingsRepository.Stored);
    }
}

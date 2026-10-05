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

    private ApplyMapPack CreateUseCase() => new(this.releaseSource, this.archiveStore, this.mapPackStore, this.settingsRepository);

    private void Publish() =>
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] =
            new ReleaseInfo(new SemVer(1, 0, 0), "v1.0.0", Pack.AssetName, "https://example.test/pack.zip", string.Empty);

    [Fact]
    public async Task DefaultPackRestoresAndNeverCallsReleaseSource()
    {
        var result = await this.CreateUseCase().ExecuteAsync("custom", MapPack.Default, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, this.mapPackStore.RestoreCalls);
        Assert.Empty(this.releaseSource.Filters);
        Assert.Equal(MapPack.Default.Id, this.settingsRepository.Stored?.Variants.MapSize);
    }

    [Fact]
    public async Task NonDefaultPackDownloadsAppliesSavesAndDiscards()
    {
        this.Publish();

        var result = await this.CreateUseCase().ExecuteAsync("custom", Pack, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(["download.zip"], this.mapPackStore.Applied);
        Assert.Equal(["DiscardDownload"], this.archiveStore.Calls);
        Assert.Equal(Pack.Id, this.settingsRepository.Stored?.Variants.MapSize);
        var filter = Assert.Single(this.releaseSource.Filters);
        Assert.True(filter(Pack.AssetName));
        Assert.False(filter(MapPack.Default.AssetName));
        Assert.Equal([false], this.releaseSource.IncludePreReleaseRequests);
    }

    [Fact]
    public async Task MissingReleaseFailsWithoutTouchingMaps()
    {
        var result = await this.CreateUseCase().ExecuteAsync("custom", Pack, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains(Pack.Id, result.Error);
        Assert.Empty(this.mapPackStore.Applied);
        Assert.Null(this.settingsRepository.Stored);
    }

    [Fact]
    public async Task DownloadFailureFailsAndDiscardsDownload()
    {
        this.Publish();
        this.releaseSource.DownloadException = new IOException("network down");

        var result = await this.CreateUseCase().ExecuteAsync("custom", Pack, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("network down", result.Error);
        Assert.Empty(this.mapPackStore.Applied);
        Assert.Equal(["DiscardDownload"], this.archiveStore.Calls);
        Assert.Null(this.settingsRepository.Stored);
    }
}

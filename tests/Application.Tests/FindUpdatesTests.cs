using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class FindUpdatesTests
{
    private static readonly UiInstall Install = new("game", "custom", InstallSource.Manual, ServerKind.Eden);
    private static readonly ReleaseInfo NewUi = Release(new SemVer(2, 0, 0));

    private readonly StubReleaseSource releaseSource = new();
    private readonly StubUiArchiveStore archiveStore = new();
    private readonly StubSettingsRepository settingsRepository = new();
    private readonly StubInstalledUiReader installedUiReader = new();
    private readonly StubMapPackStore mapPackStore = new() { Installed = new InstalledMapPack("256-nolabels", "v1.4.0") };
    private readonly StubWarMapStore warMapStore = new() { Installed = new InstalledWarMaps("nolabels", "v1.4.0") };

    private ApplyMapPack MapPacks => new(this.releaseSource, this.archiveStore, this.mapPackStore, this.settingsRepository, this.installedUiReader);

    private ApplyWarMaps WarMaps => new(this.releaseSource, this.archiveStore, this.warMapStore, this.settingsRepository);

    private static ReleaseInfo Release(SemVer version) => new(version, $"v{version}", "file.zip", "https://example.test/file.zip", "");

    private Task<AvailableUpdates> FindAsync(ReleaseInfo? uiRelease, ReleaseInfo? fourKRelease = null)
    {
        var releases = new Dictionary<UiSize, UiReleases>
        {
            [UiSize.Normal] = new(uiRelease, null),
            [UiSize.FourK] = new(fourKRelease, null),
        };
        return new FindUpdates(this.installedUiReader, this.MapPacks, this.WarMaps, new StubToolLog())
            .ExecuteAsync(Install, new UpdateCheck(releases, null, new SemVer(1, 0, 0)), CancellationToken.None);
    }

    [Fact]
    public async Task AFourKUiIsOnlyOfferedTheFourKRelease()
    {
        this.installedUiReader.InstalledUi = new InstalledUi(InstalledUiKind.TokaZerk, new SemVer(1, 0, 12), UiSize.FourK);

        Assert.Null((await this.FindAsync(NewUi)).Ui);
        var updates = await this.FindAsync(null, NewUi);
        Assert.Equal(NewUi, updates.Ui);
        Assert.Contains("TokaZerk UI 4K 2.0.0", updates.Text);
    }

    [Fact]
    public async Task NothingIsReportedWhenEverythingIsCurrent()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] = Release(new SemVer(1, 4, 0));

        Assert.False((await this.FindAsync(Release(new SemVer(1, 0, 12)))).Any);
        Assert.False((await this.FindAsync(null)).Any);
    }

    [Fact]
    public async Task NewerUiAndMapsAreReported()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] = Release(new SemVer(1, 5, 0));

        var updates = await this.FindAsync(NewUi);

        Assert.Equal(NewUi, updates.Ui);
        Assert.Equal("v1.5.0", updates.Maps?.Tag);
        Assert.Equal("v1.5.0", updates.WarMaps?.Tag);
        Assert.Contains("2.0.0 is available, you have 1.0.12", updates.Text);
        Assert.Contains("v1.5.0", updates.Text);
    }

    [Theory]
    [InlineData(InstalledUiKind.LegacyTokaZerk, true)]
    [InlineData(InstalledUiKind.Other, false)]
    [InlineData(InstalledUiKind.None, false)]
    public async Task OnlyATokaZerkUiIsOfferedAnUpdate(InstalledUiKind kind, bool expected)
    {
        this.installedUiReader.InstalledUi = new InstalledUi(kind, null);

        Assert.Equal(expected, (await this.FindAsync(NewUi)).Any);
    }

    [Fact]
    public async Task MapsOfUnknownOriginAreLeftAlone()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] = Release(new SemVer(1, 5, 0));
        this.mapPackStore.Installed = null;
        this.warMapStore.Installed = null;

        Assert.False((await this.FindAsync(null)).Any);
    }

    [Fact]
    public async Task UpdatingMapsKeepsTheChosenPack()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] = Release(new SemVer(1, 5, 0));
        var updates = await this.FindAsync(null);

        var result = await new UpdateMaps(new StubInstallGuard(), this.MapPacks, this.WarMaps, new StubToolLog())
            .ExecuteAsync(Install, updates, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(new InstalledMapPack("256-nolabels", "v1.5.0"), this.mapPackStore.Installed);
        Assert.Equal(new InstalledWarMaps("nolabels", "v1.5.0"), this.warMapStore.Installed);
        Assert.False((await this.FindAsync(null)).Any);
    }

    private sealed class StubInstallGuard : IInstallGuard
    {
        public Task EnsureReadyAsync(UiInstall install, CancellationToken ct) => Task.CompletedTask;
    }
}

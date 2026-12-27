using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class ApplyLauncherMapsTests
{
    private readonly StubReleaseSource releaseSource = new();
    private readonly StubLauncherMapStore store = new();

    public ApplyLauncherMapsTests() => this.Publish(new SemVer(1, 4, 0));

    private ApplyLauncherMaps CreateUseCase() => new(this.releaseSource, this.store, new StubToolLog());

    private void Publish(SemVer version) =>
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.MAPS_REPO] = new ReleaseInfo(version, $"v{version}", "launcher.zip", "https://example.test/launcher.zip", "");

    [Fact]
    public async Task InstallsOnceAndUsesTheKeptDownloadAfterALauncherUpdate()
    {
        Assert.True((await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None)).Success);
        Assert.True((await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None)).Success);
        Assert.Equal(["Install v1.4.0"], this.store.Calls);

        this.store.Launcher = this.store.Launcher! with { InstalledTag = null };
        Assert.True((await this.CreateUseCase().FindUpdateAsync(CancellationToken.None))?.WasOverwritten);
        Assert.True((await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None)).Success);

        Assert.Equal(["Install v1.4.0", "Install v1.4.0"], this.store.Calls);
        Assert.Single(this.releaseSource.Downloads);
        Assert.Null(await this.CreateUseCase().FindUpdateAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ANewerPackIsOfferedAndInstalled()
    {
        await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None);
        this.Publish(new SemVer(1, 5, 0));

        var update = await this.CreateUseCase().FindUpdateAsync(CancellationToken.None);
        await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None);

        Assert.Equal("v1.5.0", update?.Release.Tag);
        Assert.False(update?.WasOverwritten);
        Assert.Equal("v1.5.0", this.store.Launcher?.InstalledTag);
    }

    [Fact]
    public async Task SwitchingItOffRestoresOnlyWhatWasInstalled()
    {
        await this.CreateUseCase().ExecuteAsync(false, null, CancellationToken.None);
        Assert.Empty(this.store.Calls);

        await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None);
        await this.CreateUseCase().ExecuteAsync(false, null, CancellationToken.None);

        Assert.Equal(["Install v1.4.0", "Restore"], this.store.Calls);
    }

    [Fact]
    public async Task ARunningLauncherStopsBeforeTheDownload()
    {
        this.store.IsRunning = true;

        var result = await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None);

        Assert.Contains("running", result.Error);
        Assert.Empty(this.releaseSource.Downloads);
    }

    [Fact]
    public async Task AMissingLauncherIsReported()
    {
        this.store.Launcher = null;

        Assert.Contains("not found", (await this.CreateUseCase().ExecuteAsync(true, null, CancellationToken.None)).Error);
        Assert.Null(await this.CreateUseCase().FindUpdateAsync(CancellationToken.None));
    }

    private sealed class StubLauncherMapStore : ILauncherMapStore
    {
        private string? keptTag;

        public LauncherMaps? Launcher { get; set; } = new("launcher", null, false);

        public bool IsRunning { get; set; }

        public List<string> Calls { get; } = [];

        public LauncherMaps? Find() => this.Launcher;

        public void EnsureLauncherClosed()
        {
            if (this.IsRunning)
            {
                throw new InstallProblemException(InstallProblem.LauncherRunning());
            }
        }

        public bool HasDownload(string tag) => this.keptTag == tag;

        public string CreateDownloadPath() => "launcher.download";

        public void KeepDownload(string downloadPath, string tag) => this.keptTag = tag;

        public Task InstallAsync(string launcherRoot, string tag, CancellationToken ct)
        {
            this.Calls.Add($"Install {tag}");
            this.Launcher = new LauncherMaps(launcherRoot, tag, true);
            return Task.CompletedTask;
        }

        public Task RestoreAsync(string launcherRoot, CancellationToken ct)
        {
            this.Calls.Add("Restore");
            this.Launcher = new LauncherMaps(launcherRoot, null, false);
            return Task.CompletedTask;
        }
    }
}

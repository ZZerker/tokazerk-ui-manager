using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class CheckForUpdatesTests
{
    private readonly StubReleaseSource releaseSource = new();

    private Task<UpdateCheck> CheckAsync(bool includeBeta) =>
        new CheckForUpdates(this.releaseSource, new StubToolLog()).ExecuteAsync(includeBeta, new SemVer(1, 0, 0), "win-x64", CancellationToken.None);

    [Fact]
    public async Task BetaChannelRequestsPreReleases()
    {
        await this.CheckAsync(includeBeta: true);

        Assert.Equal([true, true], this.releaseSource.IncludePreReleaseRequests);
    }

    [Fact]
    public async Task ABetaToolLooksForNewerBetasOfItself()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.UI_REPO] =
            new ReleaseInfo(new SemVer(2, 0, 0), "v2.0.0", "ui.zip", "https://example.test/ui.zip", "");

        await new CheckForUpdates(this.releaseSource, new StubToolLog())
            .ExecuteAsync(includeBeta: false, new SemVer(1, 0, 0, 0, 3), "win-x64", CancellationToken.None);

        Assert.Equal([false, true], this.releaseSource.IncludePreReleaseRequests);
    }

    [Fact]
    public async Task MissingStableReleaseLooksForABeta()
    {
        var beta = new ReleaseInfo(new SemVer(2, 0, 0, 0, 7), "v2.0.0-beta.7", "ui.zip", "https://example.test/ui.zip", "");
        this.releaseSource.BetaByRepo[ReleaseRepositories.UI_REPO] = beta;

        var check = await this.CheckAsync(includeBeta: false);

        Assert.Null(check.UiRelease);
        Assert.Equal(beta, check.UiBetaRelease);
    }

    [Fact]
    public async Task ToolUpdateAvailableComparesReleaseAgainstToolVersion()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.TOOL_REPO] =
            new ReleaseInfo(new SemVer(2, 0, 0), "v2.0.0", "TokaZerkUIManager-win-x64.exe", "https://example.test/tool.exe", "");

        Assert.True((await this.CheckAsync(includeBeta: false)).ToolUpdateAvailable);
    }
}

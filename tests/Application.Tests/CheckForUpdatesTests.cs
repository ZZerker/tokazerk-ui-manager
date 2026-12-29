using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class CheckForUpdatesTests
{
    private readonly StubReleaseSource releaseSource = new();

    private Task<UpdateCheck> CheckAsync(bool includeBeta, bool includeToolBetas = false) =>
        new CheckForUpdates(this.releaseSource, new StubToolLog()).ExecuteAsync(includeBeta, includeToolBetas, new SemVer(1, 0, 0), "win-x64", CancellationToken.None);

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task UiAndToolHaveTheirOwnBetaOption(bool includeUiBetas, bool includeToolBetas)
    {
        await this.CheckAsync(includeUiBetas, includeToolBetas);

        Assert.Equal([includeUiBetas, includeUiBetas, includeToolBetas], this.releaseSource.IncludePreReleaseRequests);
    }

    [Fact]
    public async Task ABetaToolFollowsTheOptionToo()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.UI_REPO] =
            new ReleaseInfo(new SemVer(2, 0, 0), "v2.0.0", "ui.zip", "https://example.test/ui.zip", "");

        await new CheckForUpdates(this.releaseSource, new StubToolLog())
            .ExecuteAsync(includeUiBetas: false, includeToolBetas: false, new SemVer(1, 0, 0, 0, 3), "win-x64", CancellationToken.None);

        Assert.Equal([false, false, false], this.releaseSource.IncludePreReleaseRequests);
    }

    [Fact]
    public async Task MissingStableReleaseLooksForABeta()
    {
        var beta = new ReleaseInfo(new SemVer(2, 0, 0, 0, 7), "v2.0.0-beta.7", "ui.zip", "https://example.test/ui.zip", "");
        this.releaseSource.BetaByRepo[ReleaseRepositories.UI_REPO] = beta;

        var check = await this.CheckAsync(includeBeta: false);

        Assert.All(check.Ui.Values, releases => Assert.Equal(new UiReleases(null, beta), releases));
    }

    [Fact]
    public async Task EachSizeHasItsOwnPackage()
    {
        await this.CheckAsync(includeBeta: true);

        Assert.True(this.releaseSource.Filters[0]("TokaZerkUI-nomaps-v2.1.0.zip"));
        Assert.True(this.releaseSource.Filters[1]("TokaZerkUI-4K-nomaps-v2.1.0.zip"));
    }

    [Fact]
    public async Task ToolUpdateAvailableComparesReleaseAgainstToolVersion()
    {
        this.releaseSource.ReleaseByRepo[ReleaseRepositories.TOOL_REPO] =
            new ReleaseInfo(new SemVer(2, 0, 0), "v2.0.0", "TokaZerkUIManager-win-x64.exe", "https://example.test/tool.exe", "");

        Assert.True((await this.CheckAsync(includeBeta: false)).ToolUpdateAvailable);
    }
}

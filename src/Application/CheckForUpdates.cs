using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class CheckForUpdates(IReleaseSource releaseSource, IToolLog log)
{
    public async Task<UpdateCheck> ExecuteAsync(bool includeBeta, SemVer toolVersion, string rid, CancellationToken ct)
    {
        var uiRelease = await this.FindUiAsync(includeBeta, ct).ConfigureAwait(false);
        var betaRelease = uiRelease is null && !includeBeta ? await this.FindUiAsync(true, ct).ConfigureAwait(false) : null;

        ReleaseInfo? toolRelease = null;
        try
        {
            toolRelease = await releaseSource.GetLatestAsync(
                    ReleaseRepositories.TOOL_OWNER,
                    ReleaseRepositories.TOOL_REPO,
                    includeBeta || toolVersion.PreRelease is not null,
                    name => ReleaseRepositories.IsToolAsset(name, rid),
                    ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.Write($"No update check for the tool: {ex.Message}");
        }

        return new UpdateCheck(uiRelease, betaRelease, toolRelease, toolVersion);
    }

    private Task<ReleaseInfo?> FindUiAsync(bool includeBeta, CancellationToken ct) =>
        releaseSource.GetLatestAsync(ReleaseRepositories.UI_OWNER, ReleaseRepositories.UI_REPO, includeBeta, ReleaseRepositories.IsUiAsset, ct);
}

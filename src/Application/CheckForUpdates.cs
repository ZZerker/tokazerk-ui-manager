using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class CheckForUpdates(IReleaseSource releaseSource, IToolLog log)
{
    public async Task<UpdateCheck> ExecuteAsync(bool includeBeta, SemVer toolVersion, string rid, CancellationToken ct)
    {
        var ui = new Dictionary<UiSize, UiReleases>();
        foreach (var size in Enum.GetValues<UiSize>())
        {
            var release = await this.FindUiAsync(size, includeBeta, ct).ConfigureAwait(false);
            var beta = release is null && !includeBeta ? await this.FindUiAsync(size, true, ct).ConfigureAwait(false) : null;
            ui[size] = new UiReleases(release, beta);
        }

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

        return new UpdateCheck(ui, toolRelease, toolVersion);
    }

    private Task<ReleaseInfo?> FindUiAsync(UiSize size, bool includeBeta, CancellationToken ct) =>
        releaseSource.GetLatestAsync(ReleaseRepositories.UI_OWNER, ReleaseRepositories.UI_REPO, includeBeta, name => ReleaseRepositories.IsUiAsset(name, size), ct);
}

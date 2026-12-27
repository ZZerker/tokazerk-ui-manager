using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class ApplyWarMaps(
    IReleaseSource releaseSource,
    IUiArchiveStore archiveStore,
    IWarMapStore warMapStore,
    ISettingsRepository settingsRepository)
{
    public async Task<ApplyResult> ExecuteAsync(string customPath, ServerKind server, WarMapSet warMaps, CancellationToken ct)
    {
        try
        {
            var installed = await warMapStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
            if (installed?.SetId != warMaps.Id)
            {
                var release = await this.FindAsync(warMaps, server, ct).ConfigureAwait(false);
                if (release is not null)
                {
                    await this.DownloadAsync(customPath, warMaps.Id, release, ct).ConfigureAwait(false);
                }
                else if (server != ServerKind.Blackthorn || installed is not null || warMaps.ZoneNames != UiSettings.Default.Variants.WarMapZoneNames)
                {
                    // Without a release for Blackthorn, the default means the war maps of the UI itself.
                    return ApplyResult.Fail($"War maps are not published for {server} yet.");
                }
            }

            var existing = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;
            var updated = existing with { Variants = existing.Variants with { WarMapZoneNames = warMaps.ZoneNames } };
            await settingsRepository.SaveAsync(customPath, updated, ct).ConfigureAwait(false);

            return ApplyResult.Ok();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ApplyResult.Fail(ex.Message);
        }
    }

    public async Task<ReleaseInfo?> FindUpdateAsync(string customPath, ServerKind server, CancellationToken ct)
    {
        var installed = await warMapStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed is null)
        {
            return null;
        }

        var newest = await this.FindAsync(new WarMapSet(installed.SetId == new WarMapSet(true).Id), server, ct).ConfigureAwait(false);
        return newest?.Tag == installed.Tag ? null : newest;
    }

    internal async Task UpdateAsync(string customPath, ReleaseInfo release, CancellationToken ct)
    {
        var installed = await warMapStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed is not null)
        {
            await this.DownloadAsync(customPath, installed.SetId, release, ct).ConfigureAwait(false);
        }
    }

    private async Task DownloadAsync(string customPath, string setId, ReleaseInfo release, CancellationToken ct)
    {
        var downloadPath = archiveStore.CreateDownloadPath(customPath);
        try
        {
            await releaseSource.DownloadAsync(release.AssetUrl, downloadPath, null, ct).ConfigureAwait(false);
            await warMapStore.ApplyAsync(customPath, downloadPath, new InstalledWarMaps(setId, release.Tag), ct).ConfigureAwait(false);
        }
        finally
        {
            archiveStore.DiscardDownload(downloadPath);
        }
    }

    private Task<ReleaseInfo?> FindAsync(WarMapSet warMaps, ServerKind server, CancellationToken ct)
    {
        var assetName = warMaps.AssetName(server);
        return releaseSource.GetNewestWithAssetAsync(
            ReleaseRepositories.MAPS_OWNER,
            ReleaseRepositories.MAPS_REPO,
            name => name.Equals(assetName, StringComparison.OrdinalIgnoreCase),
            ct);
    }
}

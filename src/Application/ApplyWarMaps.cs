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
                var assetName = warMaps.AssetName(server);
                var release = await releaseSource
                    .GetNewestWithAssetAsync(ReleaseRepositories.MAPS_OWNER, ReleaseRepositories.MAPS_REPO, name => name.Equals(assetName, StringComparison.OrdinalIgnoreCase), ct)
                    .ConfigureAwait(false);
                if (release is null)
                {
                    return ApplyResult.Fail($"War maps are not published for {server} yet.");
                }

                var downloadPath = archiveStore.CreateDownloadPath(customPath);
                try
                {
                    await releaseSource.DownloadAsync(release.AssetUrl, downloadPath, null, ct).ConfigureAwait(false);
                    await warMapStore.ApplyAsync(customPath, downloadPath, new InstalledWarMaps(warMaps.Id, release.Tag), ct).ConfigureAwait(false);
                }
                finally
                {
                    archiveStore.DiscardDownload(downloadPath);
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
}

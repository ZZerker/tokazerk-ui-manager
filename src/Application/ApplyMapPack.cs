using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class ApplyMapPack(
    IReleaseSource releaseSource,
    IUiArchiveStore archiveStore,
    IMapPackStore mapPackStore,
    ISettingsRepository settingsRepository)
{
    public async Task<ApplyResult> ExecuteAsync(string customPath, MapPack pack, IProgress<double>? progress, CancellationToken ct)
    {
        try
        {
            if (pack == MapPack.Default)
            {
                await mapPackStore.RestoreDefaultAsync(customPath, ct).ConfigureAwait(false);
            }
            else
            {
                var release = await releaseSource
                    .GetLatestAsync(ReleaseRepositories.MAPS_OWNER, ReleaseRepositories.MAPS_REPO, false, name => ReleaseRepositories.IsMapPackAsset(name, pack), ct)
                    .ConfigureAwait(false);
                if (release is null)
                {
                    return ApplyResult.Fail($"Map pack {pack.Id} is not published yet.");
                }

                var downloadPath = archiveStore.CreateDownloadPath(customPath);
                try
                {
                    await releaseSource.DownloadAsync(release.AssetUrl, downloadPath, progress, ct).ConfigureAwait(false);
                    await mapPackStore.ApplyAsync(customPath, downloadPath, ct).ConfigureAwait(false);
                }
                finally
                {
                    archiveStore.DiscardDownload(downloadPath);
                }
            }

            var existing = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;
            var updated = existing with { Variants = existing.Variants with { MapSize = pack.Id } };
            await settingsRepository.SaveAsync(customPath, updated, ct).ConfigureAwait(false);

            return ApplyResult.Ok();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ApplyResult.Fail(ex.Message);
        }
    }
}

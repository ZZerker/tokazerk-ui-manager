using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class ApplyMapPack(
    IReleaseSource releaseSource,
    IUiArchiveStore archiveStore,
    IMapPackStore mapPackStore,
    ISettingsRepository settingsRepository)
{
    public async Task<ApplyResult> ExecuteAsync(string customPath, ServerKind server, MapPack pack, IProgress<double>? progress, CancellationToken ct)
    {
        try
        {
            await this.ApplyAsync(customPath, server, pack, progress, ct).ConfigureAwait(false);
            return ApplyResult.Ok();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var problem = InstallProblems.From(ex, customPath);
            return ApplyResult.Fail($"{problem.What}. {problem.WhatToDo}");
        }
    }

    public async Task<bool> IsNewestAsync(InstalledMapPack installed, ServerKind server, CancellationToken ct) =>
        MapPack.TryParse(installed.PackId, out var pack)
        && (await this.FindAsync(pack, server, ct).ConfigureAwait(false))?.Tag == installed.Tag;

    public async Task<ReleaseInfo?> FindUpdateAsync(string customPath, ServerKind server, CancellationToken ct)
    {
        var installed = await mapPackStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed is null || !MapPack.TryParse(installed.PackId, out var pack))
        {
            return null;
        }

        var newest = await this.FindAsync(pack, server, ct).ConfigureAwait(false);
        return newest?.Tag == installed.Tag ? null : newest;
    }

    // Blackthorn has maps without labels only.
    internal async Task<MapPack> FindPublishedAsync(MapPack pack, ServerKind server, CancellationToken ct)
    {
        if (server != ServerKind.Blackthorn || !pack.Labels || await this.FindAsync(pack, server, ct).ConfigureAwait(false) is not null)
        {
            return pack;
        }

        var withoutLabels = pack with { Labels = false };
        return await this.FindAsync(withoutLabels, server, ct).ConfigureAwait(false) is null ? pack : withoutLabels;
    }

    internal async Task ApplyAsync(string customPath, ServerKind server, MapPack pack, IProgress<double>? progress, CancellationToken ct)
    {
        var installed = await mapPackStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed?.PackId != pack.Id)
        {
            var release = await this.FindAsync(pack, server, ct).ConfigureAwait(false)
                ?? throw new InstallProblemException(new InstallProblem(InstallProblemCode.NoRelease, $"The map pack {pack.Id} is not published for {server} yet", "Choose another map size, or maps with or without labels."));
            await this.DownloadAsync(customPath, pack.Id, release, progress, ct).ConfigureAwait(false);
        }

        var existing = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;
        await settingsRepository.SaveAsync(customPath, existing with { Variants = existing.Variants with { MapSize = pack.Id } }, ct).ConfigureAwait(false);
    }

    internal async Task UpdateAsync(string customPath, ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        var installed = await mapPackStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed is not null)
        {
            await this.DownloadAsync(customPath, installed.PackId, release, progress, ct).ConfigureAwait(false);
        }
    }

    private async Task DownloadAsync(string customPath, string packId, ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        var downloadPath = archiveStore.CreateDownloadPath(customPath);
        try
        {
            await releaseSource.DownloadAsync(release.AssetUrl, downloadPath, progress, ct).ConfigureAwait(false);
            await mapPackStore.ApplyAsync(customPath, downloadPath, new InstalledMapPack(packId, release.Tag), ct).ConfigureAwait(false);
        }
        finally
        {
            archiveStore.DiscardDownload(downloadPath);
        }
    }

    private Task<ReleaseInfo?> FindAsync(MapPack pack, ServerKind server, CancellationToken ct) =>
        releaseSource.GetNewestWithAssetAsync(ReleaseRepositories.MAPS_OWNER, ReleaseRepositories.MAPS_REPO, name => ReleaseRepositories.IsMapPackAsset(name, pack, server), ct);
}

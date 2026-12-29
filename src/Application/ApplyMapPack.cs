using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class ApplyMapPack(
    IReleaseSource releaseSource,
    IUiArchiveStore archiveStore,
    IMapPackStore mapPackStore,
    ISettingsRepository settingsRepository,
    IInstalledUiReader installedUiReader)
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

        var newest = await this.FindAsync(pack.For(server), server, ct).ConfigureAwait(false);
        return newest?.Tag == installed.Tag ? null : newest;
    }

    internal async Task ApplyAsync(string customPath, ServerKind server, MapPack pack, IProgress<double>? progress, CancellationToken ct)
    {
        var chosen = pack.For(server);
        pack = await this.FitAsync(customPath, server, pack, ct).ConfigureAwait(false);
        var installed = await mapPackStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed?.PackId != pack.Id || !installed.IsFor(server))
        {
            progress?.Report(0);
            var release = await this.FindAsync(pack, server, ct).ConfigureAwait(false)
                ?? throw new InstallProblemException(new InstallProblem(InstallProblemCode.NoRelease, $"The map pack {pack.Id} is not published for {server} yet", "Choose another map size."));
            await this.DownloadAsync(customPath, pack.Id, release, progress, ct).ConfigureAwait(false);
        }

        await mapPackStore.ApplyMapWindowAsync(customPath, pack, ct).ConfigureAwait(false);

        var existing = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;
        await settingsRepository.SaveAsync(customPath, existing with { Variants = existing.Variants with { MapSize = chosen.Id } }, ct).ConfigureAwait(false);
    }

    internal async Task<MapPack> FitAsync(string customPath, ServerKind server, MapPack pack, CancellationToken ct) =>
        pack.For(server).For((await installedUiReader.ReadAsync(customPath, ct).ConfigureAwait(false)).Size);

    internal async Task UpdateAsync(string customPath, ServerKind server, ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        var installed = await mapPackStore.ReadInstalledAsync(customPath, ct).ConfigureAwait(false);
        if (installed is not null && MapPack.TryParse(installed.PackId, out var pack))
        {
            await this.DownloadAsync(customPath, pack.For(server).Id, release, progress, ct).ConfigureAwait(false);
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

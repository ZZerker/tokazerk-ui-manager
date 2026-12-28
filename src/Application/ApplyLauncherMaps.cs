using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed record LauncherMapsUpdate(ReleaseInfo Release, bool WasOverwritten);

public sealed class ApplyLauncherMaps(IReleaseSource releaseSource, ILauncherMapStore store, IToolLog log)
{
    public Task<LauncherMaps?> FindLauncherAsync(CancellationToken ct) => Task.Run(store.Find, ct);

    public async Task<ApplyResult> ExecuteAsync(bool useOurMaps, IProgress<double>? progress, CancellationToken ct)
    {
        try
        {
            var launcher = await this.FindLauncherAsync(ct).ConfigureAwait(false);
            if (useOurMaps)
            {
                await this.InstallAsync(launcher ?? throw new InstallProblemException(InstallProblem.LauncherNotFound()), progress, ct).ConfigureAwait(false);
            }
            else if (launcher is not null && (launcher.InstalledTag is not null || launcher.HasSavedOriginals))
            {
                store.EnsureLauncherClosed();
                progress?.Report(1);
                log.Write($"Restore the original maps in {launcher.LauncherRoot}");
                await store.RestoreAsync(launcher.LauncherRoot, ct).ConfigureAwait(false);
            }

            return ApplyResult.Ok();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var problem = InstallProblems.From(ex, "the Eden launcher");
            log.Write($"Launcher maps: {problem.Code}{Environment.NewLine}{ex}");
            return ApplyResult.Fail($"{problem.What}. {problem.WhatToDo}");
        }
    }

    public async Task<LauncherMapsUpdate?> FindUpdateAsync(CancellationToken ct)
    {
        try
        {
            var launcher = await this.FindLauncherAsync(ct).ConfigureAwait(false);
            if (launcher is null)
            {
                return null;
            }

            var newest = await this.FindReleaseAsync(ct).ConfigureAwait(false);
            return newest is null || newest.Tag == launcher.InstalledTag
                ? null
                : new LauncherMapsUpdate(newest, launcher.InstalledTag is null);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.Write($"No update check for the launcher maps: {ex.Message}");
            return null;
        }
    }

    private async Task InstallAsync(LauncherMaps launcher, IProgress<double>? progress, CancellationToken ct)
    {
        // An installed pack stays usable without a connection. The start check offers newer ones.
        if (launcher.InstalledTag is not null && !await this.IsNewerAvailableAsync(launcher.InstalledTag, ct).ConfigureAwait(false))
        {
            return;
        }

        store.EnsureLauncherClosed();
        progress?.Report(0);
        var release = await this.FindReleaseAsync(ct).ConfigureAwait(false) ?? throw new InstallProblemException(
            new InstallProblem(InstallProblemCode.NoRelease, "The launcher maps are not published yet", "Try again later."));
        if (!store.HasDownload(release.Tag))
        {
            var downloadPath = store.CreateDownloadPath();
            await releaseSource.DownloadAsync(release.AssetUrl, downloadPath, progress, ct).ConfigureAwait(false);
            store.KeepDownload(downloadPath, release.Tag);
        }

        progress?.Report(1);
        log.Write($"Install the launcher maps {release.Tag} into {launcher.LauncherRoot}");
        await store.InstallAsync(launcher.LauncherRoot, release.Tag, ct).ConfigureAwait(false);
    }

    private async Task<bool> IsNewerAvailableAsync(string installedTag, CancellationToken ct)
    {
        try
        {
            return (await this.FindReleaseAsync(ct).ConfigureAwait(false))?.Tag is { } newest && newest != installedTag;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.Write($"No update check for the launcher maps: {ex.Message}");
            return false;
        }
    }

    private Task<ReleaseInfo?> FindReleaseAsync(CancellationToken ct) => releaseSource.GetNewestWithAssetAsync(
        ReleaseRepositories.MAPS_OWNER,
        ReleaseRepositories.MAPS_REPO,
        name => name.Equals(ReleaseRepositories.LAUNCHER_MAPS_ASSET, StringComparison.OrdinalIgnoreCase),
        ct);
}

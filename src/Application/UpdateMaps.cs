using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class UpdateMaps(IInstallGuard guard, ApplyMapPack applyMapPack, ApplyWarMaps applyWarMaps, IToolLog log)
{
    public async Task<InstallResult> ExecuteAsync(UiInstall install, AvailableUpdates updates, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        progress?.Report(new InstallProgress(InstallStep.Checking));
        await guard.EnsureReadyAsync(install, ct).ConfigureAwait(false);

        progress?.Report(new InstallProgress(InstallStep.InstallingMaps, 0));
        if (updates.Maps is not null)
        {
            log.Write($"Update the maps in {install.CustomPath} to {updates.Maps.Tag}");
            await applyMapPack.UpdateAsync(install.CustomPath, install.Server, updates.Maps, InstallUi.Forward(progress, InstallStep.InstallingMaps), ct).ConfigureAwait(false);
        }

        if (updates.WarMaps is null)
        {
            return InstallResult.Ok(null, []);
        }

        try
        {
            log.Write($"Update the war maps in {install.CustomPath} to {updates.WarMaps.Tag}");
            await applyWarMaps.UpdateAsync(install.CustomPath, updates.WarMaps, ct).ConfigureAwait(false);
            return InstallResult.Ok(null, []);
        }
        catch (Exception ex) when (updates.Maps is not null && !ct.IsCancellationRequested)
        {
            log.Write($"War maps: {ex}");
            return InstallResult.Ok(null, ["The war maps could not be updated, the previous ones are still there."]);
        }
    }
}

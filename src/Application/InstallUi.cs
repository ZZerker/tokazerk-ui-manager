using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class InstallUi(
    IInstallGuard guard,
    IReleaseSource releaseSource,
    IUiArchiveStore archiveStore,
    IInstalledUiReader installedUiReader,
    ILegacyUiReader legacyUiReader,
    ISettingsRepository settingsRepository,
    IFontDefinitionStore fontDefinitionStore,
    IVariantStore variantStore,
    IMapPackStore mapPackStore,
    ApplyMapPack applyMapPack,
    ApplyWarMaps applyWarMaps,
    IToolLog log)
{
    public async Task<InstallResult> ExecuteAsync(UiInstall install, ReleaseInfo release, bool withoutNewMaps, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        var customPath = install.CustomPath;
        string? download = null;
        string? staging = null;
        log.Write($"Install {release.AssetName} into {customPath}, without new maps: {withoutNewMaps}");
        try
        {
            progress?.Report(new InstallProgress(InstallStep.Checking));
            await guard.EnsureReadyAsync(install, ct).ConfigureAwait(false);
            var installed = await installedUiReader.ReadAsync(customPath, ct).ConfigureAwait(false);
            log.Write($"Found {installed.Kind} {installed.Version}");
            var isFirstInstall = installed.Kind is InstalledUiKind.None or InstalledUiKind.GameDefault or InstalledUiKind.Other;
            if (install is { Server: ServerKind.Blackthorn, IsRiskAccepted: false } && isFirstInstall)
            {
                throw new InstallProblemException(InstallProblem.MadeForEden());
            }

            var settings = await this.ReadSettingsAsync(customPath, installed, ct).ConfigureAwait(false);
            settings = settings with { Variants = settings.Variants.For(install.Server) };

            progress?.Report(new InstallProgress(InstallStep.DownloadingUi, 0));
            download = archiveStore.CreateDownloadPath(customPath);
            await releaseSource.DownloadAsync(release.AssetUrl, download, Forward(progress, InstallStep.DownloadingUi), ct).ConfigureAwait(false);

            progress?.Report(new InstallProgress(InstallStep.Preparing));
            staging = archiveStore.CreateStagingPath(customPath);
            await archiveStore.ExtractReleaseAsync(download, staging, ct).ConfigureAwait(false);

            var warnings = new List<string>();
            settings = await this.ApplySettingsAsync(staging, settings, warnings, ct).ConfigureAwait(false);

            progress?.Report(new InstallProgress(InstallStep.InstallingMaps, 0));
            await this.InstallMapsAsync(install, installed, release, staging, settings, withoutNewMaps, warnings, Forward(progress, InstallStep.InstallingMaps), ct).ConfigureAwait(false);

            if ((await installedUiReader.ReadAsync(staging, ct).ConfigureAwait(false)).Kind != InstalledUiKind.TokaZerk)
            {
                throw new InvalidDataException("The prepared UI is incomplete");
            }

            var backupPath = await this.ReplaceAsync(customPath, staging, installed, progress, ct).ConfigureAwait(false);
            log.Write($"Installed {release.Tag}, backup: {backupPath ?? "none"}, warnings: {string.Join(" | ", warnings)}");
            return InstallResult.Ok(backupPath, warnings);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            log.Write("Cancelled by the user");
            return InstallResult.Cancel();
        }
        catch (Exception ex)
        {
            var problem = InstallProblems.From(ex, customPath);
            log.Write($"Failed: {problem.Code}{Environment.NewLine}{ex}");
            return InstallResult.Fail(problem);
        }
        finally
        {
            this.CleanUp(download, staging);
        }
    }

    public async Task<InstallResult> RestoreAsync(UiInstall install, UiBackup backup, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        var customPath = install.CustomPath;
        string? staging = null;
        log.Write($"Restore {backup.Path} into {customPath}");
        try
        {
            progress?.Report(new InstallProgress(InstallStep.Checking));
            await guard.EnsureReadyAsync(install, ct).ConfigureAwait(false);
            var installed = await installedUiReader.ReadAsync(customPath, ct).ConfigureAwait(false);

            progress?.Report(new InstallProgress(InstallStep.Preparing));
            staging = archiveStore.CreateStagingPath(customPath);
            await archiveStore.ExtractBackupAsync(backup.Path, staging, ct).ConfigureAwait(false);

            var backupPath = await this.ReplaceAsync(customPath, staging, installed, progress, ct).ConfigureAwait(false);
            log.Write($"Restored, backup of the replaced UI: {backupPath ?? "none"}");
            return InstallResult.Ok(backupPath, []);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            log.Write("Cancelled by the user");
            return InstallResult.Cancel();
        }
        catch (Exception ex)
        {
            var problem = InstallProblems.From(ex, customPath);
            log.Write($"Failed: {problem.Code}{Environment.NewLine}{ex}");
            return InstallResult.Fail(problem);
        }
        finally
        {
            this.CleanUp(null, staging);
        }
    }

    internal static IProgress<double>? Forward(IProgress<InstallProgress>? progress, InstallStep step) =>
        progress is null ? null : new StepProgress(progress, step);

    private async Task<UiSettings> ReadSettingsAsync(string customPath, InstalledUi installed, CancellationToken ct) => installed.Kind switch
    {
        InstalledUiKind.TokaZerk or InstalledUiKind.DamagedTokaZerk =>
            await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default,
        InstalledUiKind.LegacyTokaZerk => await legacyUiReader.ReadChoicesAsync(customPath, ct).ConfigureAwait(false),
        _ => UiSettings.Default,
    };

    private async Task<UiSettings> ApplySettingsAsync(string staging, UiSettings settings, List<string> warnings, CancellationToken ct)
    {
        if (settings.Fonts != FontSettings.Default)
        {
            try
            {
                await fontDefinitionStore.WriteAsync(staging, settings.Fonts, ct).ConfigureAwait(false);
            }
            catch (FontDefinitionsNotFoundException ex)
            {
                settings = settings with { Fonts = FontSettings.Default };
                warnings.Add($"Your font sizes could not be kept: {ex.Message}");
            }
        }

        foreach (var variant in VariantTable.All)
        {
            var choice = VariantTable.Resolve(variant, settings.Variants);
            while (choice != variant.Default)
            {
                try
                {
                    await variantStore.ApplyAsync(staging, variant, choice, ct).ConfigureAwait(false);
                    break;
                }
                catch (FileNotFoundException)
                {
                    warnings.Add($"This release does not include \"{choice.Label}\", the default is used instead.");
                    if (choice.Id == VariantChoice.DEFAULT_ID)
                    {
                        break;
                    }

                    // The default can still need files of another option, such as the square bars.
                    settings = settings with { Variants = settings.Variants.With(variant.Kind, VariantChoice.DEFAULT_ID) };
                    choice = VariantTable.Resolve(variant, settings.Variants);
                }
            }
        }

        await settingsRepository.SaveAsync(staging, settings, ct).ConfigureAwait(false);
        return settings;
    }

    private async Task InstallMapsAsync(
        UiInstall install,
        InstalledUi installed,
        ReleaseInfo release,
        string staging,
        UiSettings settings,
        bool withoutNewMaps,
        List<string> warnings,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        var chosenPack = MapPack.FromSetting(settings.Variants.MapSize);
        var installedPack = await mapPackStore.ReadInstalledAsync(install.CustomPath, ct).ConfigureAwait(false);
        if (withoutNewMaps)
        {
            await archiveStore.CopyMapsAsync(install.CustomPath, staging, ct).ConfigureAwait(false);
            var keptPack = MapPack.TryParse(installedPack?.PackId, out var kept) ? kept : chosenPack;
            await mapPackStore.ApplyMapWindowAsync(staging, keptPack, ct).ConfigureAwait(false);
            warnings.Add("The maps were not updated. Install again later to get them.");
            return;
        }

        var pack = await applyMapPack.FitAsync(staging, install.Server, chosenPack, ct).ConfigureAwait(false);
        var isUpdate = installed.Kind == InstalledUiKind.TokaZerk && installed.Version != release.Version;
        try
        {
            if (isUpdate && installedPack?.PackId == pack.Id && await applyMapPack.IsNewestAsync(installedPack, install.Server, ct).ConfigureAwait(false))
            {
                await archiveStore.CopyMapsAsync(install.CustomPath, staging, ct).ConfigureAwait(false);
            }

            await applyMapPack.ApplyAsync(staging, install.Server, chosenPack, progress, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw new InstallProblemException(InstallProblem.MapsFailed(InstallProblems.From(ex, install.CustomPath)), ex);
        }

        var warMaps = await applyWarMaps.ExecuteAsync(staging, install.Server, new WarMapSet(settings.Variants.WarMapZoneNames), null, ct).ConfigureAwait(false);
        if (!warMaps.Success)
        {
            log.Write($"War maps: {warMaps.Error}");
            warnings.Add("The war maps could not be downloaded, those of the UI release are used.");
        }
    }

    private async Task<string?> ReplaceAsync(string customPath, string staging, InstalledUi installed, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        string? backupPath = null;
        if (installed.Kind != InstalledUiKind.None)
        {
            progress?.Report(new InstallProgress(InstallStep.BackingUp));
            backupPath = await archiveStore.ArchiveAsync(customPath, ct).ConfigureAwait(false);
        }

        ct.ThrowIfCancellationRequested();
        progress?.Report(new InstallProgress(InstallStep.Replacing));
        await archiveStore.SwapAsync(staging, customPath).ConfigureAwait(false);

        if (backupPath is not null && installed.Kind == InstalledUiKind.TokaZerk)
        {
            archiveStore.PruneOwnBackups(customPath, backupPath);
        }

        return backupPath;
    }

    private void CleanUp(string? download, string? staging)
    {
        try
        {
            if (download is not null)
            {
                archiveStore.DiscardDownload(download);
            }

            if (staging is not null)
            {
                archiveStore.DiscardStaging(staging);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"Temporary files stay until the next installation: {ex.Message}");
        }
    }

    private sealed class StepProgress(IProgress<InstallProgress> target, InstallStep step) : IProgress<double>
    {
        public void Report(double value) => target.Report(new InstallProgress(step, value));
    }
}

using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class UpdateUi(InstallUi installUi, IFontDefinitionStore fontDefinitionStore, IVariantStore variantStore, ISettingsRepository settingsRepository, IBackupStore backupStore, ApplyMapPack applyMapPack, ApplyWarMaps applyWarMaps)
{
    public async Task<UpdateUiResult> ExecuteAsync(string customPath, ServerKind server, ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        var install = await installUi.ExecuteAsync(customPath, release, progress, ct).ConfigureAwait(false);
        if (!install.Success)
        {
            return new UpdateUiResult(install, [], []);
        }

        var settings = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;

        await backupStore.ClearAsync(customPath, ct).ConfigureAwait(false);

        var reapplied = new List<string>();
        var failed = new List<string>();

        if (settings.Fonts != FontSettings.Default)
        {
            try
            {
                await fontDefinitionStore.WriteAsync(customPath, settings.Fonts, ct).ConfigureAwait(false);
                reapplied.Add("Fonts");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed.Add($"Fonts: {ex.Message}");
            }
        }

        foreach (var variant in VariantTable.All)
        {
            var choiceId = settings.Variants.Get(variant.Kind);
            if (choiceId == VariantChoice.DEFAULT_ID)
            {
                continue;
            }

            var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId);
            if (choice is null)
            {
                continue;
            }

            try
            {
                await variantStore.ApplyAsync(customPath, variant, choice, ct).ConfigureAwait(false);
                reapplied.Add(variant.Kind.ToString());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed.Add($"{variant.Kind}: {ex.Message}");
            }
        }

        var mapPack = MapPack.FromSetting(settings.Variants.MapSize);
        var mapResult = await applyMapPack.ExecuteAsync(customPath, server, mapPack, progress, ct).ConfigureAwait(false);
        if (mapResult.Success)
        {
            reapplied.Add("Maps");
        }
        else
        {
            failed.Add($"Maps: {mapResult.Error}");
        }

        var warMapResult = await applyWarMaps.ExecuteAsync(customPath, server, new WarMapSet(settings.Variants.WarMapZoneNames), ct).ConfigureAwait(false);
        if (warMapResult.Success)
        {
            reapplied.Add("War maps");
        }
        else
        {
            failed.Add($"War maps: {warMapResult.Error}");
        }

        return new UpdateUiResult(install, reapplied, failed);
    }
}

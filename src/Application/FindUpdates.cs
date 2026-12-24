using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed record AvailableUpdates(InstalledUi Installed, ReleaseInfo? Ui, ReleaseInfo? Maps, ReleaseInfo? WarMaps)
{
    public bool Any => this.Ui is not null || this.Maps is not null || this.WarMaps is not null;

    public string Text
    {
        get
        {
            var lines = new List<string>();
            if (this.Ui is not null)
            {
                lines.Add(this.Installed.Version is null
                    ? $"TokaZerk UI {this.Ui.Version} is available."
                    : $"TokaZerk UI {this.Ui.Version} is available, you have {this.Installed.Version}.");
            }

            if ((this.Maps ?? this.WarMaps) is { } maps)
            {
                lines.Add($"New maps are available ({maps.Tag}).");
            }

            return string.Join(Environment.NewLine, lines);
        }
    }
}

public sealed class FindUpdates(IInstalledUiReader installedUiReader, ApplyMapPack applyMapPack, ApplyWarMaps applyWarMaps, IToolLog log)
{
    public async Task<AvailableUpdates> ExecuteAsync(UiInstall install, ReleaseInfo? uiRelease, CancellationToken ct)
    {
        var installed = await installedUiReader.ReadAsync(install.CustomPath, ct).ConfigureAwait(false);
        if (installed.Kind == InstalledUiKind.LegacyTokaZerk)
        {
            return new AvailableUpdates(installed, uiRelease, null, null);
        }

        if (installed.Kind != InstalledUiKind.TokaZerk)
        {
            return new AvailableUpdates(installed, null, null, null);
        }

        var ui = uiRelease?.Version > installed.Version ? uiRelease : null;
        try
        {
            var maps = await applyMapPack.FindUpdateAsync(install.CustomPath, install.Server, ct).ConfigureAwait(false);
            var warMaps = await applyWarMaps.FindUpdateAsync(install.CustomPath, install.Server, ct).ConfigureAwait(false);
            return new AvailableUpdates(installed, ui, maps, warMaps);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.Write($"No update check for the maps: {ex.Message}");
            return new AvailableUpdates(installed, ui, null, null);
        }
    }
}

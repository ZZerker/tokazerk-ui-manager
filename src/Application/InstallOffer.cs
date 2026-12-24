using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public sealed record InstallOffer(string InstalledText, string ButtonText, string Explanation)
{
    private const string BACKUP_NOTE = "The current UI is saved as a zip in ui/backups first.";

    public static InstallOffer For(InstalledUi installed, SemVer? available)
    {
        var target = available is null ? "TokaZerk UI" : $"TokaZerk UI {available}";
        return installed.Kind switch
        {
            InstalledUiKind.None => new("No custom UI is installed", $"Install {target}", "Installs the UI and its maps."),
            InstalledUiKind.GameDefault => new("The game's own default UI is installed as custom UI", $"Install {target}", BACKUP_NOTE),
            InstalledUiKind.Other => new("Another UI is installed", $"Replace it with {target}", BACKUP_NOTE),
            InstalledUiKind.LegacyTokaZerk => new(
                installed.Version is null ? "An old TokaZerk UI is installed" : $"An old TokaZerk UI is installed, about version {installed.Version}",
                $"Upgrade to {target}",
                $"Your map size and target window colour are kept. {BACKUP_NOTE}"),
            InstalledUiKind.DamagedTokaZerk => new("A TokaZerk UI is installed, but files are missing or damaged", $"Repair with {target}", $"Your settings are kept if they can be read. {BACKUP_NOTE}"),
            _ => ForCurrent(installed.Version, available),
        };
    }

    private static InstallOffer ForCurrent(SemVer? installed, SemVer? available)
    {
        var installedText = installed is null ? "TokaZerk UI" : $"TokaZerk UI {installed}";
        var explanation = $"Your fonts, windows and maps are kept. {BACKUP_NOTE}";
        if (installed is null || available is null || installed == available)
        {
            return new(installedText, installed is null || available is null ? "Reinstall TokaZerk UI" : $"Reinstall TokaZerk UI {available}", explanation);
        }

        return installed < available
            ? new(installedText, $"Update to {available}", explanation)
            : new(installedText, $"Go back to {available} (older)", explanation);
    }
}

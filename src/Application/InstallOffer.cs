using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public sealed record InstallOffer(string InstalledText, string ButtonText, string Explanation)
{
    private const string BACKUP_NOTE = "The current UI is saved as a zip in ui/backups first.";

    public static InstallOffer For(InstalledUi installed, SemVer? available, UiSize size)
    {
        var target = NameOf(available, size);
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
            _ when installed.Size != size => new(
                NameOf(installed.Version, installed.Size),
                $"Switch to {target}{(size == UiSize.Normal ? " in normal size" : "")}",
                $"Your options are kept, but you have to arrange your windows in the game again. {BACKUP_NOTE}"),
            _ => ForCurrent(installed, available),
        };
    }

    public static string NameOf(SemVer? version, UiSize size) =>
        $"TokaZerk UI{(size == UiSize.FourK ? " 4K" : "")}{(version is null ? "" : $" {version}")}";

    private static InstallOffer ForCurrent(InstalledUi installed, SemVer? available)
    {
        var installedText = NameOf(installed.Version, installed.Size);
        var explanation = $"Your fonts, windows and maps are kept. {BACKUP_NOTE}";
        if (installed.Version is null || available is null || installed.Version == available)
        {
            return new(installedText, $"Reinstall {NameOf(installed.Version is null ? null : available, installed.Size)}", explanation);
        }

        return installed.Version < available
            ? new(installedText, $"Update to {available}", explanation)
            : new(installedText, $"Go back to {available} (older)", explanation);
    }
}

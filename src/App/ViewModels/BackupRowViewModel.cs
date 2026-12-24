using System.Globalization;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed class BackupRowViewModel(UiBackup backup)
{
    private static readonly IReadOnlyDictionary<string, string> KindNames = new Dictionary<string, string>
    {
        ["tokazerk"] = "TokaZerk UI",
        ["legacytokazerk"] = "Old TokaZerk UI",
        ["damagedtokazerk"] = "Damaged TokaZerk UI",
        ["gamedefault"] = "Default UI of the game",
        ["other"] = "Another UI",
    };

    public UiBackup Backup { get; } = backup;

    public string Text { get; } = string.Create(
        CultureInfo.InvariantCulture,
        $"{Describe(backup.Name)}, saved {backup.Created:yyyy-MM-dd HH:mm}, {Math.Max(1, backup.Bytes / (1024 * 1024))} MB");

    private static string Describe(string fileName)
    {
        var parts = Path.GetFileNameWithoutExtension(fileName).Split('-', 3);
        if (parts.Length < 3 || !KindNames.TryGetValue(parts[1], out var kind))
        {
            return fileName;
        }

        return parts[1] == "tokazerk" ? $"{kind} {parts[2]}" : kind;
    }
}

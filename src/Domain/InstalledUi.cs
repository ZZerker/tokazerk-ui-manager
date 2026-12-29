namespace TokaZerkUIConfig.Domain;

public enum InstalledUiKind
{
    TokaZerk,
    LegacyTokaZerk,
    DamagedTokaZerk,
    GameDefault,
    Other,
    None
}

public sealed record InstalledUi(InstalledUiKind Kind, SemVer? Version, UiSize Size = UiSize.Normal);

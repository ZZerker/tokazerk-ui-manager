using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public sealed record CurrentState(
    UiSettings Settings,
    FontSettings? FontsInXml,
    InstalledUi InstalledUi,
    string? SettingsError,
    string? FontError,
    string? IdentityError)
{
    /// <summary>Choices whose files are not in the installed UI.</summary>
    public IReadOnlySet<(VariantKind Kind, string ChoiceId)> MissingChoices { get; init; } = new HashSet<(VariantKind, string)>();
}

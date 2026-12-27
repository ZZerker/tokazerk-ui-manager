namespace TokaZerkUIConfig.Domain;

public enum VariantKind
{
    FloatingBars,
    TargetWindow,
    SummaryWindow,
    NewSummaryWindow,
    Performance,
    RealmWar,
    RealmWarSymbols,
    MapPointer,
}

public sealed record VariantChoice(string Id, string Label, string? SourceFolder)
{
    public const string DEFAULT_ID = "default";
}

public sealed record Variant(VariantKind Kind, IReadOnlyList<string> TargetFiles, IReadOnlyList<VariantChoice> Choices)
{
    // Folders that Resolve can pick instead of the one of the choice.
    public IReadOnlyList<string> LinkedFolders { get; init; } = [];

    public IEnumerable<string> SourceFolders => this.Choices.Select(c => c.SourceFolder).OfType<string>().Concat(this.LinkedFolders);

    public VariantChoice Default => this.Choices.First(c => c.Id == VariantChoice.DEFAULT_ID);
}

public static class VariantTable
{
    public const string PURPLE_TARGET_ID = "purple";
    public const string SQUARE_BARS_ID = "square";

    public const string COMPACT_SUMMARY_ID = "compact";
    public const string HUD_SUMMARY_ID = "hud";
    public const string SIGNAL_BARS_ID = "signal";
    public const string OLD_FRONTIERS_ID = "of";
    public const string CLASSIC_SYMBOLS_ID = "classic";

    private const string SQUARE_BARS_FOLDER = "Options/FloatingBars/square";
    private const string SQUARE_COMPACT_FOLDER = "Options/Summary/Compact/square";
    private const string NEW_FRONTIERS_FOLDER = "Options/RealmWar/NF";
    private const string OLD_FRONTIERS_FOLDER = "Options/RealmWar/OF";
    private const string OLD_FRONTIERS_3D_FOLDER = "Options/RealmWarSymbols/OF_3D";

    public static IReadOnlyList<Variant> All { get; } =
    [
        new Variant(
            VariantKind.FloatingBars,
            [
                "custom5_window.xml",
                "custom16_window.xml",
                "custom17_window.xml",
                "float_champ_exp_window.xml",
                "float_level_exp_window.xml",
                "float_realm_exp_window.xml",
                "custom7_window.xml",
                "new_group_window.xml",
                "minipet_window.xml",
                "stats_group_window.xml",
            ],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Round", null),
                new VariantChoice(SQUARE_BARS_ID, "Square", SQUARE_BARS_FOLDER),
            ]),
        new Variant(
            VariantKind.TargetWindow,
            ["custom2_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Blue (TokaZerk)", "Options/TargetWindow/blue(TokaZerk)"),
                new VariantChoice(PURPLE_TARGET_ID, "Purple", "Options/TargetWindow/purple"),
            ])
        {
            LinkedFolders = [SQUARE_BARS_FOLDER],
        },
        new Variant(
            VariantKind.SummaryWindow,
            ["summary.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Default", null),
                new VariantChoice(COMPACT_SUMMARY_ID, "Compact", "Options/Summary/Compact"),
            ])
        {
            LinkedFolders = [SQUARE_BARS_FOLDER, SQUARE_COMPACT_FOLDER],
        },
        new Variant(
            VariantKind.NewSummaryWindow,
            ["new_summary_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Default", null),
                new VariantChoice(HUD_SUMMARY_ID, "HUD", "Options/HUD"),
            ])
        {
            LinkedFolders = [SQUARE_BARS_FOLDER],
        },
        new Variant(
            VariantKind.Performance,
            ["performance_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Default", null),
                new VariantChoice(SIGNAL_BARS_ID, "Signal bars", "Options/Performance"),
            ]),
        new Variant(
            VariantKind.RealmWar,
            [
                "realmwar_agramon.xml",
                "realmwar_alb.xml",
                "realmwar_hib.xml",
                "realmwar_mid.xml",
            ],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "New Frontiers (Eden)", NEW_FRONTIERS_FOLDER),
                new VariantChoice(OLD_FRONTIERS_ID, "Old Frontiers (Blackthorn)", OLD_FRONTIERS_FOLDER),
            ]),
        new Variant(
            VariantKind.RealmWarSymbols,
            ["realmwar_key.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "3D", NEW_FRONTIERS_FOLDER),
                new VariantChoice(CLASSIC_SYMBOLS_ID, "Classic", "Options/RealmWarSymbols/NF_Classic"),
            ])
        {
            LinkedFolders = [OLD_FRONTIERS_FOLDER, OLD_FRONTIERS_3D_FOLDER],
        },
        new Variant(
            VariantKind.MapPointer,
            ["assets/tokazerk/tokazerk_map_pointer.tga"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Pink arrow", "Options/MapPointer/pink"),
                new VariantChoice("red", "Red arrow", "Options/MapPointer/red"),
                new VariantChoice("red_classic", "Red drop (classic)", "Options/MapPointer/red_classic"),
            ]),
    ];

    public static Variant Get(VariantKind kind) => All.First(v => v.Kind == kind);

    // Their files depend on the selected choice of the given kind too, so they have to be applied again with it.
    public static IReadOnlyList<VariantKind> DependentsOf(VariantKind kind) => kind switch
    {
        VariantKind.FloatingBars => [VariantKind.TargetWindow, VariantKind.SummaryWindow, VariantKind.NewSummaryWindow],
        VariantKind.RealmWar => [VariantKind.RealmWarSymbols],
        _ => [],
    };

    public static VariantChoice Resolve(Variant variant, VariantSelection selection)
    {
        var choiceId = selection.Get(variant.Kind);
        var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId) ?? variant.Default;
        var isSquare = selection.FloatingBars == SQUARE_BARS_ID;
        var isOldFrontiers = selection.RealmWar == OLD_FRONTIERS_ID;

        // The UI ships the purple target window only with round ends.
        var linkedFolder = (variant.Kind, choice.Id) switch
        {
            (VariantKind.TargetWindow, VariantChoice.DEFAULT_ID) when isSquare => SQUARE_BARS_FOLDER,
            (VariantKind.SummaryWindow, VariantChoice.DEFAULT_ID) when isSquare => SQUARE_BARS_FOLDER,
            (VariantKind.NewSummaryWindow, VariantChoice.DEFAULT_ID) when isSquare => SQUARE_BARS_FOLDER,
            (VariantKind.SummaryWindow, COMPACT_SUMMARY_ID) when isSquare => SQUARE_COMPACT_FOLDER,
            (VariantKind.RealmWarSymbols, VariantChoice.DEFAULT_ID) when isOldFrontiers => OLD_FRONTIERS_3D_FOLDER,
            (VariantKind.RealmWarSymbols, CLASSIC_SYMBOLS_ID) when isOldFrontiers => OLD_FRONTIERS_FOLDER,
            _ => null,
        };

        return linkedFolder is null ? choice : choice with { SourceFolder = linkedFolder };
    }
}

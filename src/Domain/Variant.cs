namespace TokaZerkUIConfig.Domain;

public enum VariantKind
{
    TargetWindow,
    FloatingBars,
    Summary,
    NewSummary,
    PerformanceMeter,
    MapPointer,
    WarMap,
    WarMapSymbols,
}

public sealed record VariantChoice(string Id, string Label, string? SourceFolder, string? SquareBarsFolder = null, string? OldFrontiersFolder = null)
{
    public const string DEFAULT_ID = "default";

    public IEnumerable<string> SourceFolders => new[] { this.SourceFolder, this.SquareBarsFolder, this.OldFrontiersFolder }.OfType<string>();
}

public sealed record Variant(VariantKind Kind, string Label, IReadOnlyList<string> TargetFiles, IReadOnlyList<VariantChoice> Choices)
{
    public IReadOnlyList<string> FourKFiles { get; init; } = [];

    /// <summary>The files of the windows in which the choice can be seen.</summary>
    public IReadOnlyList<string> WindowFiles { get; init; } = TargetFiles;

    public IEnumerable<string> AllFiles => this.TargetFiles.Concat(this.FourKFiles);

    public VariantChoice Default => this.Choices.First(c => c.Id == VariantChoice.DEFAULT_ID);

    public bool Follows(VariantKind kind) => kind switch
    {
        VariantKind.FloatingBars => this.Choices.Any(c => c.SquareBarsFolder is not null),
        VariantKind.WarMap => this.Choices.Any(c => c.OldFrontiersFolder is not null),
        _ => false,
    };
}

public static class VariantTable
{
    public const string PURPLE_TARGET_ID = "purple";
    public const string SQUARE_BARS_ID = "square";
    public const string COMPACT_SUMMARY_ID = "compact";
    public const string HUD_SUMMARY_ID = "hud";
    public const string SIGNAL_METER_ID = "signal";
    public const string RED_POINTER_ID = "red";
    public const string CLASSIC_POINTER_ID = "red_classic";
    public const string CLASSIC_SYMBOLS_ID = "classic";
    public const string OLD_FRONTIERS_ID = "of";

    private const string SQUARE_BARS_FOLDER = "Options/FloatingBars/square";
    private const string OLD_FRONTIERS_FOLDER = "Options/RealmWar/OF";

    // Above the table, which needs these lists when it is created.
    private static readonly IReadOnlyList<string> WarMapFiles =
        ["realmwar_agramon.xml", "realmwar_alb.xml", "realmwar_hib.xml", "realmwar_mid.xml"];

    private static readonly IReadOnlyList<string> FloatingBarFiles =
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
    ];

    public static IReadOnlyList<Variant> Selectable => All.Where(v => v.Kind != VariantKind.WarMap).ToArray();

    // The Blackthorn client puts its own keeps on the war map and rearranges every map that is not Old Frontiers.
    public static string WarMapFor(ServerKind server) =>
        server == ServerKind.Blackthorn ? OLD_FRONTIERS_ID : VariantChoice.DEFAULT_ID;

    public static IReadOnlyList<Variant> All { get; } =
    [
        new Variant(
            VariantKind.FloatingBars,
            "Floating bars",
            FloatingBarFiles,
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Round", null),
                new VariantChoice(SQUARE_BARS_ID, "Square", SQUARE_BARS_FOLDER),
            ])
        {
            // The last three have an option of their own, but follow this one.
            WindowFiles = [.. FloatingBarFiles, "custom2_window.xml", "summary.xml", "new_summary_window.xml"],
        },
        new Variant(
            VariantKind.TargetWindow,
            "Target window",
            ["custom2_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Blue (TokaZerk)", "Options/TargetWindow/blue(TokaZerk)", SQUARE_BARS_FOLDER),
                new VariantChoice(PURPLE_TARGET_ID, "Purple", "Options/TargetWindow/purple"),
            ]),
        new Variant(
            VariantKind.Summary,
            "Summary window",
            ["summary.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(COMPACT_SUMMARY_ID, "Compact", "Options/Summary/Compact", "Options/Summary/Compact/square"),
            ]),
        new Variant(
            VariantKind.NewSummary,
            "New Summary window",
            ["new_summary_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(HUD_SUMMARY_ID, "HUD", "Options/HUD"),
            ]),
        new Variant(
            VariantKind.PerformanceMeter,
            "Performance meter",
            ["performance_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(SIGNAL_METER_ID, "Signal bars", "Options/Performance"),
            ]),
        new Variant(
            VariantKind.MapPointer,
            "Your arrow on the maps",
            ["assets/tokazerk/tokazerk_map_pointer.tga"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Pink", null),
                new VariantChoice(RED_POINTER_ID, "Red", "Options/MapPointer/red"),
                new VariantChoice(CLASSIC_POINTER_ID, "Classic red drop", "Options/MapPointer/red_classic"),
            ])
        {
            FourKFiles = ["assets/1x/tokazerk_map_pointer.tga"],
            WindowFiles = ["map_window.xml", .. WarMapFiles],
        },
        new Variant(
            VariantKind.WarMap,
            "War map",
            WarMapFiles,
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "New Frontiers", null),
                new VariantChoice(OLD_FRONTIERS_ID, "Old Frontiers", OLD_FRONTIERS_FOLDER),
            ]),
        new Variant(
            VariantKind.WarMapSymbols,
            "War map symbols",
            ["realmwar_key.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "3D", null, OldFrontiersFolder: "Options/RealmWarSymbols/OF_3D"),
                new VariantChoice(CLASSIC_SYMBOLS_ID, "Classic", "Options/RealmWarSymbols/NF_Classic", OldFrontiersFolder: OLD_FRONTIERS_FOLDER),
            ])
        {
            WindowFiles = ["realmwar_key.xml", .. WarMapFiles],
        },
    ];

    public static Variant Get(VariantKind kind) => All.First(v => v.Kind == kind);

    public static VariantChoice Resolve(Variant variant, VariantSelection selection)
    {
        var choiceId = selection.Get(variant.Kind);
        var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId) ?? variant.Default;

        var squareFolder = selection.FloatingBars == SQUARE_BARS_ID ? choice.SquareBarsFolder : null;
        var oldFrontiersFolder = selection.WarMap == OLD_FRONTIERS_ID ? choice.OldFrontiersFolder : null;
        var linkedFolder = squareFolder ?? oldFrontiersFolder;

        return linkedFolder is null ? choice : choice with { SourceFolder = linkedFolder };
    }
}

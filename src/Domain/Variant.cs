namespace TokaZerkUIConfig.Domain;

public enum VariantKind
{
    TargetWindow,
    FloatingBars,
    Summary,
    NewSummary,
    PerformanceMeter,
    MapPointer,
    WarMapSymbols,
}

public sealed record VariantChoice(string Id, string Label, string? SourceFolder, string? SquareBarsFolder = null)
{
    public const string DEFAULT_ID = "default";

    public IEnumerable<string> SourceFolders => new[] { this.SourceFolder, this.SquareBarsFolder }.OfType<string>();
}

public sealed record Variant(VariantKind Kind, string Label, IReadOnlyList<string> TargetFiles, IReadOnlyList<VariantChoice> Choices)
{
    public VariantChoice Default => this.Choices.First(c => c.Id == VariantChoice.DEFAULT_ID);

    public bool FollowsFloatingBars => this.Choices.Any(c => c.SquareBarsFolder is not null);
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

    private const string SQUARE_BARS_FOLDER = "Options/FloatingBars/square";

    public static IReadOnlyList<Variant> All { get; } =
    [
        new Variant(
            VariantKind.FloatingBars,
            "Floating bars",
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
            ]),
        new Variant(
            VariantKind.WarMapSymbols,
            "War map symbols",
            ["realmwar_key.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "3D", null),
                new VariantChoice(CLASSIC_SYMBOLS_ID, "Classic", "Options/RealmWarSymbols/NF_Classic"),
            ]),
    ];

    public static Variant Get(VariantKind kind) => All.First(v => v.Kind == kind);

    public static VariantChoice Resolve(Variant variant, VariantSelection selection)
    {
        var choiceId = selection.Get(variant.Kind);
        var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId) ?? variant.Default;

        return selection.FloatingBars == SQUARE_BARS_ID && choice.SquareBarsFolder is not null
            ? choice with { SourceFolder = choice.SquareBarsFolder }
            : choice;
    }
}

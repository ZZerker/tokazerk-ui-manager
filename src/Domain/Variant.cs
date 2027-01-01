namespace TokaZerkUIConfig.Domain;

public enum VariantKind
{
    ColourBlind,
    TargetWindow,
    FloatingBars,
    Summary,
    NewSummary,
    PerformanceMeter,
    GroupWindow,
    GroupBuffs,
    GroupHelper,
    HealersHelper,
    MiniGroup,
    FloatingTarget,
    PetWindow,
    MiniStats,
    FloatingBarSize,
    HealthColour,
    PowerColour,
    EnduranceColour,
    TargetColour,
    ExperienceBars,
    Compass,
    Concentration,
    Merchant,
    Commands,
    Pulse,
    StatusWindow,
    Clock,
    Money,
    MapPointer,
    WarMap,
    WarMapSymbols,
}

public sealed record VariantChoice(string Id, string Label, string? SourceFolder, string? SquareBarsFolder = null, string? OldFrontiersFolder = null)
{
    public const string DEFAULT_ID = "default";

    /// <summary>The files of this choice in colour-blind mode, if they differ.</summary>
    public string? ColourBlindFolder { get; init; }

    /// <summary>The choice that takes its place in colour-blind mode. Null if this one can be used there too.</summary>
    public string? ColourBlindReplacementId { get; init; }

    public IEnumerable<string> SourceFolders => new[] { this.SourceFolder, this.SquareBarsFolder, this.OldFrontiersFolder, this.ColourBlindFolder }.OfType<string>();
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
        VariantKind.ColourBlind => this.Choices.Any(c => c.ColourBlindFolder is not null || c.ColourBlindReplacementId is not null),
        _ => false,
    };
}

public static class VariantTable
{
    public const string PURPLE_TARGET_ID = "purple";
    public const string SQUARE_BARS_ID = "square";
    public const string PURPLE_SUMMARY_ID = "purple";
    public const string COMPACT_SUMMARY_ID = "compact";
    public const string PURPLE_COMPACT_SUMMARY_ID = "compact_purple";
    public const string WIDE_SUMMARY_ID = "wide";
    public const string PURPLE_WIDE_SUMMARY_ID = "wide_purple";
    public const string HUD_SUMMARY_ID = "hud";
    public const string SIGNAL_METER_ID = "signal";
    public const string WIDE_BUFFS_ID = "wide";
    public const string WIDE_HELPER_ID = "wide";
    public const string ROW_HELPER_ID = "row";
    public const string BUFFS_HELPER_ID = "buffs";
    public const string TARGET_HELPER_ID = "target";
    public const string COLORBLIND_HELPER_ID = "colorblind";
    public const string INVERTED_HELPER_ID = "inverted";
    public const string STATUS_HELPER_ID = "status";
    public const string LARGE_HELPER_ID = "large";
    public const string INVERTED_LARGE_HELPER_ID = "large_inverted";
    public const string SMALL_HELPER_ID = "small";
    public const string INVERTED_SMALL_HELPER_ID = "small_inverted";
    public const string STATUS_LARGE_HELPER_ID = "large_status";
    public const string STATUS_INVERTED_LARGE_HELPER_ID = "large_inverted_status";
    public const string STATUS_SMALL_HELPER_ID = "small_status";
    public const string STATUS_INVERTED_SMALL_HELPER_ID = "small_inverted_status";
    public const string STATUS_HEALER_GROUP_ID = "healer_status";
    public const string STATUS_COLUMNS_GROUP_ID = "columns_status";
    public const string STATUS_ROWS_GROUP_ID = "rows_status";
    public const string INVERTED_LIST_GROUP_ID = "list_inverted";
    public const string HEALER_GROUP_ID = "healer";
    public const string INVERTED_HEALER_GROUP_ID = "healer_inverted";
    public const string COLUMNS_GROUP_ID = "columns";
    public const string INVERTED_COLUMNS_GROUP_ID = "columns_inverted";
    public const string ROWS_GROUP_ID = "rows";
    public const string INVERTED_ROWS_GROUP_ID = "rows_inverted";
    public const string SLIM_GROUP_ID = "slim";
    public const string INVERTED_SLIM_GROUP_ID = "slim_inverted";
    public const string MIRRORED_GROUP_ID = "mirrored";
    public const string MIRRORED_VERTICAL_GROUP_ID = "vertical_mirrored";
    public const string COMPACT_TARGET_ID = "compact";
    public const string WIDE_TARGET_ID = "wide";
    public const string WIDE_PET_ID = "wide";
    public const string SINGLE_COLUMN_STATS_ID = "single_column";
    public const string SMALL_ID = "small";
    public const string MEDIUM_ID = "medium";
    public const string LARGE_ID = "large";
    public const string HORIZONTAL_ID = "horizontal";
    public const string VERTICAL_ID = "vertical";
    public const string COMPACT_XP_ID = "compact";
    public const string SEGMENTS_XP_ID = "segments";
    public const string LONG_CONCENTRATION_ID = "long";
    public const string TRANSPARENT_CONCENTRATION_ID = "transparent";
    public const string BAR_CONCENTRATION_ID = "bar";
    public const string BAR_COMPASS_ID = "bar";
    public const string SMALL_BAR_COMPASS_ID = "bar_small";
    public const string LARGE_BAR_COMPASS_ID = "bar_large";
    public const string CLEAR_BAR_COMPASS_ID = "bar_clear";
    public const string SMALL_CLEAR_BAR_COMPASS_ID = "bar_clear_small";
    public const string LARGE_CLEAR_BAR_COMPASS_ID = "bar_clear_large";
    public const string INFO_MONEY_ID = "info";
    public const string RING_COMPASS_ID = "ring";
    public const string SMALL_RING_COMPASS_ID = "ring_small";
    public const string LARGE_RING_COMPASS_ID = "ring_large";
    public const string CLEAR_COMPASS_ID = "ring_clear";
    public const string SMALL_CLEAR_COMPASS_ID = "ring_clear_small";
    public const string LARGE_CLEAR_COMPASS_ID = "ring_clear_large";
    public const string LONG_MERCHANT_ID = "long";
    public const string RED_POINTER_ID = "red";
    public const string CLASSIC_POINTER_ID = "red_classic";
    public const string CLASSIC_SYMBOLS_ID = "classic";
    public const string OLD_FRONTIERS_ID = "of";
    public const string GREEN_BAR_ID = "green";
    public const string BLUE_BAR_ID = "blue";
    public const string PURPLE_BAR_ID = "purple";
    public const string YELLOW_BAR_ID = "yellow";
    public const string ORANGE_BAR_ID = "orange";
    public const string RED_BAR_ID = "red";

    public const string COLOUR_BLIND_ON_ID = "on";

    private const string COLOUR_BLIND_FOLDER = "Options/Colorblind";
    private const string SQUARE_BARS_FOLDER = "Options/FloatingBars/square";
    private const string OLD_FRONTIERS_FOLDER = "Options/RealmWar/OF";

    // Above the table, which needs these lists when it is created.
    private static readonly IReadOnlyList<string> WarMapFiles =
        ["realmwar_agramon.xml", "realmwar_alb.xml", "realmwar_hib.xml", "realmwar_mid.xml"];

    private static readonly IReadOnlyList<string> FloatingBarFiles =
    [
        "stats_group_window.xml",
    ];

    public static IReadOnlyList<Variant> Selectable => All.Where(v => v.Kind != VariantKind.WarMap).ToArray();

    // The Blackthorn client puts its own keeps on the war map and rearranges every map that is not Old Frontiers.
    public static string WarMapFor(ServerKind server) =>
        server == ServerKind.Blackthorn ? OLD_FRONTIERS_ID : VariantChoice.DEFAULT_ID;

    public static IReadOnlyList<Variant> All { get; } =
    [
        // First, because an update of the UI without these files turns it off before the options that follow it are applied.
        new Variant(
            VariantKind.ColourBlind,
            "Colour-blind mode",
            BarTextures(
                "endurance",
                "group_parts",
                "grouphelper",
                "grouptile",
                "healer",
                "healer_buffs",
                "healer_colorblind",
                "healer_large",
                "healer_large_endurance",
                "healer_large_inverted",
                "healer_small",
                "healer_small_endurance",
                "healer_small_inverted",
                "healer_target",
                "htile_large_base",
                "htile_large_top",
                "htile_large_topinv",
                "htile_small_base",
                "htile_small_top",
                "htile_small_topinv",
                "health",
                "minigroup",
                "minigroup_mirrored",
                "round_group_endurance",
                "round_group_health",
                "round_group_health_inverted",
                "round_group_slim",
                "round_group_slim_inverted",
                "round_group_tile",
                "round_group_tile_inverted",
                "round_gtile_missing",
                "round_pet_health",
                "round_tab_endurance",
                "round_tab_health",
                "round_tile_endurance",
                "round_tile_health",
                "round_tile_health_inverted",
                "round_tile_missing",
                "square_group_health_inverted",
                "square_group_slim_inverted",
                "square_group_tile_inverted",
                "square_gtile_missing",
                "square_tile_health_inverted",
                "square_tile_missing"),
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Off", null),
                new VariantChoice(COLOUR_BLIND_ON_ID, "On", COLOUR_BLIND_FOLDER),
            ])
        {
            // The colours of your own bars and the target have options of their own, but follow this one.
            WindowFiles =
            [
                "custom2_window.xml",
                "custom5_window.xml",
                "custom7_window.xml",
                "custom10_window.xml",
                "custom16_window.xml",
                "float_target_window.xml",
                "minigroup_window.xml",
                "minipet_window.xml",
                "new_group_window.xml",
                "new_summary_window.xml",
                "stats_group_window.xml",
                "summary.xml",
            ],
        },
        new Variant(
            VariantKind.FloatingBars,
            "Floating bars",
            FloatingBarFiles,
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Round", null),
                new VariantChoice(SQUARE_BARS_ID, "Square", SQUARE_BARS_FOLDER),
            ])
        {
            // The last ones have an option of their own, but follow this one.
            WindowFiles =
            [
                .. FloatingBarFiles,
                "custom5_window.xml",
                "custom16_window.xml",
                "custom17_window.xml",
                "float_champ_exp_window.xml",
                "float_level_exp_window.xml",
                "float_realm_exp_window.xml",
                "custom2_window.xml",
                "summary.xml",
                "new_summary_window.xml",
                "minipet_window.xml",
                "float_target_window.xml",
                "new_group_window.xml",
                "custom7_window.xml",
            ],
        },
        new Variant(
            VariantKind.FloatingBarSize,
            "Floating bar size",
            ["custom5_window.xml", "custom16_window.xml", "custom17_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(MEDIUM_ID, "Medium", "Options/FloatingBars/Medium", "Options/FloatingBars/Medium/square"),
                new VariantChoice(SMALL_ID, "Small", "Options/FloatingBars/Small", "Options/FloatingBars/Small/square"),
            ]),
        new Variant(
            VariantKind.HealthColour,
            "Health bar colour",
            BarTextures("round_health", "round_health_23", "round_health_13", "round_health_9", "round_health_small", "hud_health", "own_health"),
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Red", null) { ColourBlindFolder = COLOUR_BLIND_FOLDER },
                new VariantChoice(GREEN_BAR_ID, "Green", "Options/BarColors/Health/green") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(BLUE_BAR_ID, "Blue", "Options/BarColors/Health/blue") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(PURPLE_BAR_ID, "Purple", "Options/BarColors/Health/purple") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
            ])
        {
            WindowFiles = ["custom5_window.xml", "summary.xml", "new_summary_window.xml"],
        },
        new Variant(
            VariantKind.PowerColour,
            "Power bar colour",
            BarTextures("round_power", "round_power_11", "round_power_13", "round_power_9", "round_power_small", "round_power_half", "hud_power", "own_power"),
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Yellow", null),
                new VariantChoice(BLUE_BAR_ID, "Blue", "Options/BarColors/Power/blue") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(PURPLE_BAR_ID, "Purple", "Options/BarColors/Power/purple") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
            ])
        {
            WindowFiles = ["custom17_window.xml", "summary.xml", "new_summary_window.xml"],
        },
        new Variant(
            VariantKind.EnduranceColour,
            "Endurance bar colour",
            BarTextures("round_endurance", "round_endurance_11", "round_endurance_13", "round_endurance_9", "round_endurance_small", "round_endurance_half", "hud_endurance", "own_endurance"),
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Green", null) { ColourBlindFolder = COLOUR_BLIND_FOLDER },
                new VariantChoice(YELLOW_BAR_ID, "Yellow", "Options/BarColors/Endurance/yellow") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(ORANGE_BAR_ID, "Orange", "Options/BarColors/Endurance/orange") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
            ])
        {
            WindowFiles = ["custom16_window.xml", "summary.xml", "new_summary_window.xml"],
        },
        new Variant(
            VariantKind.TargetColour,
            "Target bar colour",
            BarTextures("round_target", "round_target_wide", "round_target_compact", "round_target_9", "hud_target", "own_target"),
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Blue", null) { ColourBlindFolder = COLOUR_BLIND_FOLDER },
                new VariantChoice(PURPLE_BAR_ID, "Purple", "Options/BarColors/Target/purple") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(RED_BAR_ID, "Red", "Options/BarColors/Target/red") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(GREEN_BAR_ID, "Green", "Options/BarColors/Target/green") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(ORANGE_BAR_ID, "Orange", "Options/BarColors/Target/orange") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
            ])
        {
            WindowFiles = ["custom2_window.xml", "float_target_window.xml", "summary.xml", "new_summary_window.xml"],
        },
        new Variant(
            VariantKind.ExperienceBars,
            "Experience bars",
            ["float_champ_exp_window.xml", "float_level_exp_window.xml", "float_realm_exp_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(COMPACT_XP_ID, "One line", "Options/Experience/Compact", "Options/Experience/Compact/square"),
                new VariantChoice(SEGMENTS_XP_ID, "Segments only", "Options/Experience/Segments"),
            ]),
        new Variant(
            VariantKind.TargetWindow,
            "Target window",
            ["custom2_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Blue", "Options/TargetWindow/blue(TokaZerk)", SQUARE_BARS_FOLDER),
                new VariantChoice(PURPLE_TARGET_ID, "Purple", "Options/TargetWindow/purple") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
            ]),
        new Variant(
            VariantKind.Summary,
            "Summary window",
            ["summary.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(PURPLE_SUMMARY_ID, "Normal, purple target", "Options/Summary/purple") { ColourBlindReplacementId = VariantChoice.DEFAULT_ID },
                new VariantChoice(COMPACT_SUMMARY_ID, "Compact", "Options/Summary/Compact", "Options/Summary/Compact/square"),
                new VariantChoice(PURPLE_COMPACT_SUMMARY_ID, "Compact, purple target", "Options/Summary/Compact/purple") { ColourBlindReplacementId = COMPACT_SUMMARY_ID },
                new VariantChoice(WIDE_SUMMARY_ID, "Wide", "Options/Summary/Wide/blue"),
                new VariantChoice(PURPLE_WIDE_SUMMARY_ID, "Wide, purple target", "Options/Summary/Wide/purple") { ColourBlindReplacementId = WIDE_SUMMARY_ID },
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
            VariantKind.GroupWindow,
            "Floating group",
            ["new_group_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "List", null, SQUARE_BARS_FOLDER),
                new VariantChoice(HEALER_GROUP_ID, "Healer (3 x 3)", "Options/GroupWindow/Healer", "Options/GroupWindow/Healer/square"),
                new VariantChoice(COLUMNS_GROUP_ID, "Two columns", "Options/GroupWindow/Columns", "Options/GroupWindow/Columns/square"),
                new VariantChoice(ROWS_GROUP_ID, "Two rows", "Options/GroupWindow/Rows", "Options/GroupWindow/Rows/square"),
                new VariantChoice(SLIM_GROUP_ID, "Slim list", "Options/GroupWindow/Slim", "Options/GroupWindow/Slim/square"),
                new VariantChoice(INVERTED_LIST_GROUP_ID, "List, inverted", "Options/GroupWindow/List/Inverted", "Options/GroupWindow/List/Inverted/square"),
                new VariantChoice(INVERTED_HEALER_GROUP_ID, "Healer (3 x 3), inverted", "Options/GroupWindow/Healer/Inverted", "Options/GroupWindow/Healer/Inverted/square"),
                new VariantChoice(INVERTED_COLUMNS_GROUP_ID, "Two columns, inverted", "Options/GroupWindow/Columns/Inverted", "Options/GroupWindow/Columns/Inverted/square"),
                new VariantChoice(INVERTED_ROWS_GROUP_ID, "Two rows, inverted", "Options/GroupWindow/Rows/Inverted", "Options/GroupWindow/Rows/Inverted/square"),
                new VariantChoice(INVERTED_SLIM_GROUP_ID, "Slim list, inverted", "Options/GroupWindow/Slim/Inverted", "Options/GroupWindow/Slim/Inverted/square"),
                new VariantChoice(STATUS_HEALER_GROUP_ID, "Healer (3 x 3), status colours", "Options/GroupWindow/Healer/Status", "Options/GroupWindow/Healer/Status/square"),
                new VariantChoice(STATUS_COLUMNS_GROUP_ID, "Two columns, status colours", "Options/GroupWindow/Columns/Status", "Options/GroupWindow/Columns/Status/square"),
                new VariantChoice(STATUS_ROWS_GROUP_ID, "Two rows, status colours", "Options/GroupWindow/Rows/Status", "Options/GroupWindow/Rows/Status/square"),
            ]),
        new Variant(
            VariantKind.GroupBuffs,
            "Group buffs",
            ["group_buffs.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(WIDE_BUFFS_ID, "Wide", "Options/GroupBuffs/wide"),
                new VariantChoice(HORIZONTAL_ID, "One row", "Options/GroupBuffs/horizontal"),
                new VariantChoice(VERTICAL_ID, "One column", "Options/GroupBuffs/vertical"),
            ]),
        new Variant(
            VariantKind.GroupHelper,
            "Group Helper",
            ["custom7_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(INVERTED_HELPER_ID, "Inverted", "Options/GroupHelper/Inverted", "Options/GroupHelper/Inverted/square"),
                new VariantChoice(STATUS_HELPER_ID, "Status colours", "Options/GroupHelper/Status", "Options/GroupHelper/Status/square"),
            ]),
        new Variant(
            VariantKind.HealersHelper,
            "Healers Helper",
            ["custom10_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(ROW_HELPER_ID, "One row", "Options/HealersHelper/Row"),
                new VariantChoice(WIDE_HELPER_ID, "Wide tiles", "Options/HealersHelper/Wide"),
                new VariantChoice(BUFFS_HELPER_ID, "With buffs", "Options/HealersHelper/Buffs"),
                new VariantChoice(TARGET_HELPER_ID, "Target in the middle", "Options/HealersHelper/Target"),
                new VariantChoice(LARGE_HELPER_ID, "Large tiles with bars", "Options/HealersHelper/Large"),
                new VariantChoice(INVERTED_LARGE_HELPER_ID, "Large tiles with bars, inverted", "Options/HealersHelper/Large/Inverted"),
                new VariantChoice(SMALL_HELPER_ID, "Small tiles with bars", "Options/HealersHelper/Small"),
                new VariantChoice(INVERTED_SMALL_HELPER_ID, "Small tiles with bars, inverted", "Options/HealersHelper/Small/Inverted"),
                new VariantChoice(STATUS_LARGE_HELPER_ID, "Large tiles with bars, status colours", "Options/HealersHelper/Large/Status"),
                new VariantChoice(STATUS_INVERTED_LARGE_HELPER_ID, "Large tiles with bars, inverted, status colours", "Options/HealersHelper/Large/Status/Inverted"),
                new VariantChoice(STATUS_SMALL_HELPER_ID, "Small tiles with bars, status colours", "Options/HealersHelper/Small/Status"),
                new VariantChoice(STATUS_INVERTED_SMALL_HELPER_ID, "Small tiles with bars, inverted, status colours", "Options/HealersHelper/Small/Status/Inverted"),
                new VariantChoice(STATUS_HELPER_ID, "Status colours", "Options/HealersHelper/Status"),
                new VariantChoice(COLORBLIND_HELPER_ID, "Colour-blind", "Options/HealersHelper/Colorblind"),
            ]),
        new Variant(
            VariantKind.MiniGroup,
            "Mini group",
            ["minigroup_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Two columns", null),
                new VariantChoice(HORIZONTAL_ID, "Horizontal", "Options/MiniGroup/Horizontal"),
                new VariantChoice(VERTICAL_ID, "One column", "Options/MiniGroup/Vertical"),
                new VariantChoice(MIRRORED_GROUP_ID, "Two columns, mirrored", "Options/MiniGroup/Mirrored"),
                new VariantChoice(MIRRORED_VERTICAL_GROUP_ID, "One column, mirrored", "Options/MiniGroup/VerticalMirrored"),
            ]),
        new Variant(
            VariantKind.FloatingTarget,
            "Floating target",
            ["float_target_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "With buttons", null, SQUARE_BARS_FOLDER),
                new VariantChoice(COMPACT_TARGET_ID, "Compact", "Options/floatTargetWindow/Compact", "Options/floatTargetWindow/Compact/square"),
                new VariantChoice(WIDE_TARGET_ID, "Wide", "Options/floatTargetWindow/Wide", "Options/floatTargetWindow/Wide/square"),
            ]),
        new Variant(
            VariantKind.PetWindow,
            "Pet window",
            ["minipet_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null, SQUARE_BARS_FOLDER),
                new VariantChoice(SMALL_ID, "Small", "Options/PetWindow/Small", "Options/PetWindow/Small/square"),
                new VariantChoice(WIDE_PET_ID, "Wide", "Options/PetWindow/Wide", "Options/PetWindow/Wide/square"),
            ]),
        new Variant(
            VariantKind.MiniStats,
            "Mini stats and resists",
            ["custom6_window.xml", "custom15_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Three columns", null),
                new VariantChoice(SINGLE_COLUMN_STATS_ID, "One column", "Options/MiniStats/SingleColumn"),
            ]),
        new Variant(
            VariantKind.Compass,
            "Compass",
            ["compass.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Round", null),
                new VariantChoice(SMALL_ID, "Round, small", "Options/Compass/Small"),
                new VariantChoice(LARGE_ID, "Round, large", "Options/Compass/Large"),
                new VariantChoice(BAR_COMPASS_ID, "Bar", "Options/Compass/Bar"),
                new VariantChoice(SMALL_BAR_COMPASS_ID, "Bar, small", "Options/Compass/Bar/Small"),
                new VariantChoice(LARGE_BAR_COMPASS_ID, "Bar, large", "Options/Compass/Bar/Large"),
                new VariantChoice(CLEAR_BAR_COMPASS_ID, "Transparent bar", "Options/Compass/BarClear"),
                new VariantChoice(SMALL_CLEAR_BAR_COMPASS_ID, "Transparent bar, small", "Options/Compass/BarClear/Small"),
                new VariantChoice(LARGE_CLEAR_BAR_COMPASS_ID, "Transparent bar, large", "Options/Compass/BarClear/Large"),
                new VariantChoice(RING_COMPASS_ID, "3D ring", "Options/Compass/Ring"),
                new VariantChoice(SMALL_RING_COMPASS_ID, "3D ring, small", "Options/Compass/Ring/Small"),
                new VariantChoice(LARGE_RING_COMPASS_ID, "3D ring, large", "Options/Compass/Ring/Large"),
                new VariantChoice(CLEAR_COMPASS_ID, "Transparent ring", "Options/Compass/RingClear"),
                new VariantChoice(SMALL_CLEAR_COMPASS_ID, "Transparent ring, small", "Options/Compass/RingClear/Small"),
                new VariantChoice(LARGE_CLEAR_COMPASS_ID, "Transparent ring, large", "Options/Compass/RingClear/Large"),
            ]),
        new Variant(
            VariantKind.Concentration,
            "Concentration",
            ["concentration_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(SMALL_ID, "Small", "Options/Concentration/Small"),
                new VariantChoice(LONG_CONCENTRATION_ID, "Long", "Options/Concentration/Long"),
                new VariantChoice(TRANSPARENT_CONCENTRATION_ID, "Transparent", "Options/Concentration/Transparent"),
                new VariantChoice(BAR_CONCENTRATION_ID, "Bar only", "Options/Concentration/Bar"),
            ]),
        new Variant(
            VariantKind.Merchant,
            "Merchant window",
            ["merchant_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(LONG_MERCHANT_ID, "Long", "Options/Merchant/Long"),
            ]),
        new Variant(
            VariantKind.Commands,
            "Commands",
            ["command_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(HORIZONTAL_ID, "Horizontal", "Options/Commands/Horizontal"),
                new VariantChoice(VERTICAL_ID, "Vertical", "Options/Commands/Vertical"),
            ]),
        new Variant(
            VariantKind.Pulse,
            "Pulse icon",
            ["custom18_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(SMALL_ID, "Small", "Options/Pulse/Small"),
            ]),
        new Variant(
            VariantKind.StatusWindow,
            "Status window",
            ["custom4_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(SMALL_ID, "Small", "Options/Status/Small"),
            ]),
        new Variant(
            VariantKind.Clock,
            "Clock",
            ["clock_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Normal", null),
                new VariantChoice(SMALL_ID, "Small", "Options/Clock/Small"),
                new VariantChoice(LARGE_ID, "Large", "Options/Clock/Large"),
            ]),
        new Variant(
            VariantKind.Money,
            "Money",
            ["custom9_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Small", null),
                new VariantChoice(LARGE_ID, "Large", "Options/Money/Large"),
                new VariantChoice(INFO_MONEY_ID, "With ping and FPS", "Options/Money/Info"),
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

    // The bars of the player and the target have textures of their own, so a colour does not change the group windows.
    private static IReadOnlyList<string> BarTextures(params string[] names) =>
        names.Select(name => $"assets/tokazerk/tokazerk_{name}.tga").ToArray();

    public static Variant Get(VariantKind kind) => All.First(v => v.Kind == kind);

    public static VariantChoice Resolve(Variant variant, VariantSelection selection)
    {
        var choiceId = selection.Get(variant.Kind);
        var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId) ?? variant.Default;
        var isColourBlind = selection.ColourBlind == COLOUR_BLIND_ON_ID;
        if (isColourBlind && choice.ColourBlindReplacementId is { } replacementId)
        {
            choice = variant.Choices.First(c => c.Id == replacementId);
        }

        var squareFolder = selection.FloatingBars == SQUARE_BARS_ID ? choice.SquareBarsFolder : null;
        var oldFrontiersFolder = selection.WarMap == OLD_FRONTIERS_ID ? choice.OldFrontiersFolder : null;
        var linkedFolder = squareFolder ?? oldFrontiersFolder ?? (isColourBlind ? choice.ColourBlindFolder : null);

        return linkedFolder is null ? choice : choice with { SourceFolder = linkedFolder };
    }
}

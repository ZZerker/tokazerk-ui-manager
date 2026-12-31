namespace TokaZerkUIConfig.Domain;

/// <param name="Tab">The tab of a second chat window, null for all others.</param>
/// <param name="Open">False for a window that only has its place here until it is opened.</param>
public sealed record SceneWindow(
    string WindowId,
    int X,
    int Y,
    int? Width = null,
    int? Height = null,
    ScenePlayer? Player = null,
    string? Tab = null,
    bool Open = true);

public sealed record ScenePlayer(int X, int Y);

public static class SceneLayout
{
    private const string NEW_SUMMARY = "new_summary_window";
    private const string SUMMARY = "summary";
    private const string HEALERS_HELPER = "custom10_window";
    private const string RESISTS = "custom15_window";
    private const string STATS = "custom6_window";
    private const string GROUP_BUFFS = "group_buffs";
    private const string GROUP_WINDOW = "new_group_window";
    private const int OLD_FRONTIERS_EXTRA_WIDTH = 36;

    private static readonly SceneWindow HudSummary = new(NEW_SUMMARY, 728, 525);

    /// <summary>Back to front.</summary>
    public static IReadOnlyList<SceneWindow> Windows { get; } =
    [
        // Behind all others, because the large maps leave no free place.
        new SceneWindow("map_window", 1206, 40),
        new SceneWindow("chat", 4, 796, 480, 280),
        new SceneWindow("chat", 4, 612, 480, 180, Tab: "Combat"),
        new SceneWindow("quickbar4", 1042, 804, Open: false),
        new SceneWindow("quickbar3", 1042, 846),
        new SceneWindow("quickbar2", 1042, 888),
        new SceneWindow("quickbar", 1042, 930),
        new SceneWindow(NEW_SUMMARY, 492, 911),
        new SceneWindow("float_champ_exp_window", 492, 1005),
        new SceneWindow("float_level_exp_window", 492, 1029),
        new SceneWindow("float_realm_exp_window", 492, 1053),
        new SceneWindow(RESISTS, 704, 866),
        new SceneWindow(STATS, 704, 924),
        new SceneWindow(SUMMARY, 704, 996),
        new SceneWindow("custom2_window", 850, 760),
        new SceneWindow("custom7_window", 1000, 974),
        new SceneWindow(GROUP_WINDOW, 1572, 660),
        new SceneWindow(HEALERS_HELPER, 1647, 818),
        new SceneWindow("mini_pet", 510, 270, Open: false),
        new SceneWindow("custom5_window", 510, 400, Open: false),
        new SceneWindow("custom16_window", 510, 440, Open: false),
        new SceneWindow("custom17_window", 510, 480, Open: false),
        new SceneWindow(GROUP_BUFFS, 510, 40, Open: false),
        new SceneWindow("mini_group", 510, 520, Open: false),
        new SceneWindow("compass", 780, 60, Open: false),
        new SceneWindow("clock", 510, 760, Open: false),
        new SceneWindow("custom9_window", 510, 790, Open: false),
        new SceneWindow("custom4_window", 510, 820, Open: false),
        new SceneWindow("custom18_window", 860, 820, Open: false),
        new SceneWindow("concentration", 1000, 480, Open: false),
        new SceneWindow("command", 510, 330, Open: false),
        new SceneWindow("merchant", 830, 60, Open: false),
        // Closed, because the other windows already show the target.
        new SceneWindow("float_target_window", 900, 640, Open: false),
        new SceneWindow("realmwar_alb", 8, 8, Player: new ScenePlayer(189, 220)),
        new SceneWindow("realmwar_key", 310, 8),
        new SceneWindow("performance", 480, 8),
        new SceneWindow("stats_index", 1728, 2),
        new SceneWindow("stats_attributes", 1728, 30),
    ];

    public static IEnumerable<SceneWindow> For(VariantSelection variants) => Windows.Select(window => window.WindowId switch
    {
        NEW_SUMMARY when variants.NewSummary == VariantTable.HUD_SUMMARY_ID => HudSummary,
        // Too wide for the place beside the group window, so it goes above the HUD.
        SUMMARY when variants.Summary is VariantTable.WIDE_SUMMARY_ID or VariantTable.PURPLE_WIDE_SUMMARY_ID => window with { X = 700, Y = 450 },
        HEALERS_HELPER when variants.HealersHelper == VariantTable.ROW_HELPER_ID => window with { X = 1390, Y = 590 },
        HEALERS_HELPER when variants.HealersHelper == VariantTable.WIDE_HELPER_ID => window with { X = 1537, Y = 967 },
        // Larger than the normal one, so they go above the group window.
        HEALERS_HELPER when variants.HealersHelper == VariantTable.BUFFS_HELPER_ID => window with { X = 1370, Y = 475 },
        HEALERS_HELPER when variants.HealersHelper == VariantTable.TARGET_HELPER_ID => window with { X = 1716, Y = 455 },
        // The two columns stand side by side above the target window.
        RESISTS when variants.MiniStats == VariantTable.SINGLE_COLUMN_STATS_ID => window with { Y = 848 },
        STATS when variants.MiniStats == VariantTable.SINGLE_COLUMN_STATS_ID => window with { X = 790, Y = 820 },
        // Other sizes than the list, so they keep its right edge and stay above the Healers Helper.
        GROUP_WINDOW when variants.GroupWindow is VariantTable.HEALER_GROUP_ID or VariantTable.INVERTED_HEALER_GROUP_ID => window with { X = 1472 },
        GROUP_WINDOW when variants.GroupWindow is VariantTable.COLUMNS_GROUP_ID or VariantTable.INVERTED_COLUMNS_GROUP_ID => window with { X = 1544, Y = 622 },
        GROUP_WINDOW when variants.GroupWindow is VariantTable.ROWS_GROUP_ID or VariantTable.INVERTED_ROWS_GROUP_ID => window with { X = 1340, Y = 700 },
        GROUP_WINDOW when variants.GroupWindow is VariantTable.SLIM_GROUP_ID or VariantTable.INVERTED_SLIM_GROUP_ID => window with { X = 1685 },
        // Eight members side by side are too wide for the place of the normal window.
        GROUP_BUFFS when variants.GroupBuffs == VariantTable.HORIZONTAL_ID => window with { X = 600 },
        "realmwar_key" or "performance" when variants.WarMap == VariantTable.OLD_FRONTIERS_ID => window with { X = window.X + OLD_FRONTIERS_EXTRA_WIDTH },
        _ => window,
    });
}

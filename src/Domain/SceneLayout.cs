namespace TokaZerkUIConfig.Domain;

public sealed record SceneWindow(string WindowId, int X, int Y, int? Width = null, int? Height = null, ScenePlayer? Player = null);

public sealed record ScenePlayer(int X, int Y);

public static class SceneLayout
{
    public const int WIDTH = 1920;
    public const int HEIGHT = 1080;

    private const string NEW_SUMMARY = "new_summary_window";
    private const int OLD_FRONTIERS_EXTRA_WIDTH = 36;

    private static readonly SceneWindow HudSummary = new(NEW_SUMMARY, 900, 80);

    public static IReadOnlyList<SceneWindow> Windows { get; } =
    [
        new SceneWindow("chat", 4, 796, 480, 280),
        new SceneWindow(NEW_SUMMARY, 492, 911),
        new SceneWindow("float_champ_exp_window", 492, 1005),
        new SceneWindow("float_level_exp_window", 492, 1029),
        new SceneWindow("float_realm_exp_window", 492, 1053),
        new SceneWindow("custom15_window", 704, 866),
        new SceneWindow("custom6_window", 704, 924),
        new SceneWindow("summary", 704, 996),
        new SceneWindow("custom2_window", 850, 820),
        new SceneWindow("float_target_window", 728, 525),
        new SceneWindow("custom7_window", 1000, 974),
        new SceneWindow("new_group_window", 1572, 660),
        new SceneWindow("custom10_window", 1647, 818),
        new SceneWindow("custom1_window", 1537, 967),
        new SceneWindow("realmwar_alb", 8, 8, Player: new ScenePlayer(189, 220)),
        new SceneWindow("realmwar_key", 310, 8),
        new SceneWindow("performance", 480, 8),
        new SceneWindow("stats_index", 1728, 2),
        new SceneWindow("stats_attributes", 1728, 30),
    ];

    public static IEnumerable<SceneWindow> For(VariantSelection variants) => Windows.Select(window => window.WindowId switch
    {
        NEW_SUMMARY when variants.NewSummary == VariantTable.HUD_SUMMARY_ID => HudSummary,
        "realmwar_key" or "performance" when variants.WarMap == VariantTable.OLD_FRONTIERS_ID => window with { X = window.X + OLD_FRONTIERS_EXTRA_WIDTH },
        _ => window,
    });
}

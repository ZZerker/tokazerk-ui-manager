namespace TokaZerkUIConfig.Domain;

public sealed record SceneWindow(string WindowId, int X, int Y, int? Width = null, int? Height = null);

public static class SceneLayout
{
    public const int WIDTH = 1920;
    public const int HEIGHT = 1080;

    // Taken from a 2560x1440 in-game screenshot: windows keep their distance to the nearest screen edge,
    // the bottom-centre cluster (summaries, xp bars, mini resists, mini stats) is shifted left as one block.
    // The other group windows of the UI manager are stacked on the right edge.
    public static IReadOnlyList<SceneWindow> Windows { get; } =
    [
        new SceneWindow("chat", 4, 796, 480, 280),
        new SceneWindow("new_summary_window", 492, 911),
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
        new SceneWindow("stats_index", 1728, 2),
        new SceneWindow("stats_attributes", 1636, 30),
    ];
}

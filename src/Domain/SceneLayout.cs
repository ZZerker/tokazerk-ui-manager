namespace TokaZerkUIConfig.Domain;

public sealed record SceneWindow(string WindowId, int X, int Y);

public static class SceneLayout
{
    public const int WIDTH = 1920;
    public const int HEIGHT = 1080;

    // Placeholder positions, to be tuned against a real in-game screenshot.
    public static IReadOnlyList<SceneWindow> Windows { get; } =
    [
        new SceneWindow("new_group_window", 10, 120),
        new SceneWindow("chat", 10, 700),
        new SceneWindow("new_summary_window", 700, 760),
        new SceneWindow("custom2_window", 760, 10),
        new SceneWindow("float_target_window", 850, 400),
        new SceneWindow("custom6_window", 1560, 10),
        new SceneWindow("custom15_window", 1560, 200),
    ];
}

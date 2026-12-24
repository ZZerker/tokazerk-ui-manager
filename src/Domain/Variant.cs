namespace TokaZerkUIConfig.Domain;

public enum VariantKind
{
    TargetWindow,
    FloatTarget,
    FloatingBars,
}

public sealed record VariantChoice(string Id, string Label, string? SourceFolder)
{
    public const string DEFAULT_ID = "default";
}

public sealed record Variant(VariantKind Kind, IReadOnlyList<string> TargetFiles, IReadOnlyList<VariantChoice> Choices)
{
    public VariantChoice Default => this.Choices.First(c => c.Id == VariantChoice.DEFAULT_ID);
}

public static class VariantTable
{
    public const string PURPLE_TARGET_ID = "purple";
    public const string SQUARE_BARS_ID = "square";

    private const string SQUARE_BARS_FOLDER = "Options/FloatingBars/square";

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
                "summary.xml",
                "new_summary_window.xml",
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
            ]),
        new Variant(
            VariantKind.FloatTarget,
            ["float_target_window.xml"],
            [
                new VariantChoice(VariantChoice.DEFAULT_ID, "Default", null),
                new VariantChoice("hud", "HUD", "Options/floatTargetWindow"),
            ]),
    ];

    public static Variant Get(VariantKind kind) => All.First(v => v.Kind == kind);

    // The target window is one of the floating bars, but the UI ships the purple one only with round ends.
    public static VariantChoice Resolve(Variant variant, VariantSelection selection)
    {
        var choiceId = selection.Get(variant.Kind);
        var choice = variant.Choices.FirstOrDefault(c => c.Id == choiceId) ?? variant.Default;
        var isSquareBlueTarget = variant.Kind == VariantKind.TargetWindow
            && choice.Id == VariantChoice.DEFAULT_ID
            && selection.FloatingBars == SQUARE_BARS_ID;

        return isSquareBlueTarget ? choice with { SourceFolder = SQUARE_BARS_FOLDER } : choice;
    }
}

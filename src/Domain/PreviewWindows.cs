namespace TokaZerkUIConfig.Domain;

public sealed record PreviewWindow(string Label, string WindowId);

public static class PreviewWindows
{
    public static IReadOnlyList<PreviewWindow> All { get; } =
    [
        new PreviewWindow("Main", "summary"),
        new PreviewWindow("Main (new)", "new_summary_window"),
        new PreviewWindow("Champion XP", "float_champ_exp_window"),
        new PreviewWindow("Level XP", "float_level_exp_window"),
        new PreviewWindow("Realm XP", "float_realm_exp_window"),
        new PreviewWindow("Group", "new_group_window"),
        new PreviewWindow("Group helper", "custom7_window"),
        new PreviewWindow("Group helper v2", "custom1_window"),
        new PreviewWindow("Healers helper", "custom10_window"),
        new PreviewWindow("Target", "custom2_window"),
        new PreviewWindow("Float target", "float_target_window"),
        new PreviewWindow("Chat", "chat"),
        new PreviewWindow("Mini stats", "custom6_window"),
        new PreviewWindow("Mini resists", "custom15_window"),
        new PreviewWindow("Attributes", "stats_attributes"),
        new PreviewWindow("Character tabs", "stats_index"),
        new PreviewWindow("Quest journal", "new_quest_journal"),
        new PreviewWindow("War map", "realmwar_alb"),
        new PreviewWindow("Map", "map_window"),
        new PreviewWindow("Performance meter", "performance"),
    ];

    // The windows an option changes, the most telling one first.
    public static IReadOnlyList<PreviewWindow> For(VariantKind kind)
    {
        string[] ids = kind switch
        {
            VariantKind.FloatingBars =>
            [
                "new_group_window", "custom7_window", "float_champ_exp_window", "float_level_exp_window",
                "float_realm_exp_window", "custom2_window", "summary", "new_summary_window",
            ],
            VariantKind.TargetWindow => ["custom2_window"],
            VariantKind.SummaryWindow => ["summary"],
            VariantKind.NewSummaryWindow => ["new_summary_window"],
            VariantKind.Performance => ["performance"],
            VariantKind.RealmWar or VariantKind.RealmWarSymbols => ["realmwar_alb"],
            VariantKind.MapPointer => ["map_window"],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return ids.Select(id => All.Single(window => window.WindowId == id)).ToArray();
    }
}

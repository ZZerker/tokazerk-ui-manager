namespace TokaZerkUIConfig.Domain;

public sealed record VariantSelection(
    string MapSize = MapPack.DEFAULT_ID,
    string TargetWindow = VariantChoice.DEFAULT_ID,
    bool WarMapZoneNames = true,
    string FloatingBars = VariantChoice.DEFAULT_ID,
    string SummaryWindow = VariantChoice.DEFAULT_ID,
    string NewSummaryWindow = VariantChoice.DEFAULT_ID,
    string Performance = VariantChoice.DEFAULT_ID,
    string RealmWar = VariantChoice.DEFAULT_ID,
    string RealmWarSymbols = VariantChoice.DEFAULT_ID,
    string MapPointer = VariantChoice.DEFAULT_ID)
{
    public string Get(VariantKind kind) => kind switch
    {
        VariantKind.TargetWindow => this.TargetWindow,
        VariantKind.FloatingBars => this.FloatingBars,
        VariantKind.SummaryWindow => this.SummaryWindow,
        VariantKind.NewSummaryWindow => this.NewSummaryWindow,
        VariantKind.Performance => this.Performance,
        VariantKind.RealmWar => this.RealmWar,
        VariantKind.RealmWarSymbols => this.RealmWarSymbols,
        VariantKind.MapPointer => this.MapPointer,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public VariantSelection With(VariantKind kind, string choiceId) => kind switch
    {
        VariantKind.TargetWindow => this with { TargetWindow = choiceId },
        VariantKind.FloatingBars => this with { FloatingBars = choiceId },
        VariantKind.SummaryWindow => this with { SummaryWindow = choiceId },
        VariantKind.NewSummaryWindow => this with { NewSummaryWindow = choiceId },
        VariantKind.Performance => this with { Performance = choiceId },
        VariantKind.RealmWar => this with { RealmWar = choiceId },
        VariantKind.RealmWarSymbols => this with { RealmWarSymbols = choiceId },
        VariantKind.MapPointer => this with { MapPointer = choiceId },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

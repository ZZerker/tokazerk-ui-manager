namespace TokaZerkUIConfig.Domain;

public sealed record VariantSelection(
    string MapSize = MapPack.DEFAULT_ID,
    string TargetWindow = VariantChoice.DEFAULT_ID,
    bool WarMapZoneNames = true,
    string FloatingBars = VariantChoice.DEFAULT_ID,
    string Summary = VariantChoice.DEFAULT_ID,
    string NewSummary = VariantChoice.DEFAULT_ID,
    string PerformanceMeter = VariantChoice.DEFAULT_ID,
    string MapPointer = VariantChoice.DEFAULT_ID,
    string WarMapSymbols = VariantChoice.DEFAULT_ID,
    string WarMap = VariantChoice.DEFAULT_ID,
    string GroupBuffs = VariantChoice.DEFAULT_ID,
    string HealersHelper = VariantChoice.DEFAULT_ID,
    string MiniGroup = VariantChoice.DEFAULT_ID,
    string FloatingTarget = VariantChoice.DEFAULT_ID,
    string PetWindow = VariantChoice.DEFAULT_ID,
    string MiniStats = VariantChoice.DEFAULT_ID)
{
    public VariantSelection For(ServerKind server) => this with { WarMap = VariantTable.WarMapFor(server) };

    public string Get(VariantKind kind) => kind switch
    {
        VariantKind.TargetWindow => this.TargetWindow,
        VariantKind.FloatingBars => this.FloatingBars,
        VariantKind.Summary => this.Summary,
        VariantKind.NewSummary => this.NewSummary,
        VariantKind.PerformanceMeter => this.PerformanceMeter,
        VariantKind.GroupBuffs => this.GroupBuffs,
        VariantKind.HealersHelper => this.HealersHelper,
        VariantKind.MiniGroup => this.MiniGroup,
        VariantKind.FloatingTarget => this.FloatingTarget,
        VariantKind.PetWindow => this.PetWindow,
        VariantKind.MiniStats => this.MiniStats,
        VariantKind.MapPointer => this.MapPointer,
        VariantKind.WarMap => this.WarMap,
        VariantKind.WarMapSymbols => this.WarMapSymbols,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public VariantSelection With(VariantKind kind, string choiceId) => kind switch
    {
        VariantKind.TargetWindow => this with { TargetWindow = choiceId },
        VariantKind.FloatingBars => this with { FloatingBars = choiceId },
        VariantKind.Summary => this with { Summary = choiceId },
        VariantKind.NewSummary => this with { NewSummary = choiceId },
        VariantKind.PerformanceMeter => this with { PerformanceMeter = choiceId },
        VariantKind.GroupBuffs => this with { GroupBuffs = choiceId },
        VariantKind.HealersHelper => this with { HealersHelper = choiceId },
        VariantKind.MiniGroup => this with { MiniGroup = choiceId },
        VariantKind.FloatingTarget => this with { FloatingTarget = choiceId },
        VariantKind.PetWindow => this with { PetWindow = choiceId },
        VariantKind.MiniStats => this with { MiniStats = choiceId },
        VariantKind.MapPointer => this with { MapPointer = choiceId },
        VariantKind.WarMap => this with { WarMap = choiceId },
        VariantKind.WarMapSymbols => this with { WarMapSymbols = choiceId },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

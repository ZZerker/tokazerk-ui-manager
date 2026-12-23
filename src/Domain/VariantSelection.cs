namespace TokaZerkUIConfig.Domain;

public sealed record VariantSelection(
    string MapSize = MapPack.DEFAULT_ID,
    string TargetWindow = VariantChoice.DEFAULT_ID,
    string FloatTarget = VariantChoice.DEFAULT_ID,
    bool WarMapZoneNames = false)
{
    public string Get(VariantKind kind) => kind switch
    {
        VariantKind.TargetWindow => this.TargetWindow,
        VariantKind.FloatTarget => this.FloatTarget,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public VariantSelection With(VariantKind kind, string choiceId) => kind switch
    {
        VariantKind.TargetWindow => this with { TargetWindow = choiceId },
        VariantKind.FloatTarget => this with { FloatTarget = choiceId },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

namespace TokaZerkUIConfig.Domain;

public readonly record struct WarMapSet(bool ZoneNames)
{
    public string Id => this.ZoneNames ? "labels" : "nolabels";

    // The Old Frontiers war map comes with the UI, the packs only contain New Frontiers.
    public static bool IsDownloadedFor(ServerKind server) => VariantTable.WarMapFor(server) != VariantTable.OLD_FRONTIERS_ID;

    public string AssetName(ServerKind server) => $"{ReleaseRepositories.MapAssetPrefix(server)}-warmaps-{this.Id}.zip";
}

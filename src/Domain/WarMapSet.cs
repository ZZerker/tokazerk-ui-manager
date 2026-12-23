namespace TokaZerkUIConfig.Domain;

public readonly record struct WarMapSet(bool ZoneNames)
{
    public string Id => this.ZoneNames ? "labels" : "nolabels";

    public string AssetName(ServerKind server) => $"{ReleaseRepositories.MapAssetPrefix(server)}-warmaps-{this.Id}.zip";
}

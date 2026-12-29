namespace TokaZerkUIConfig.Domain;

public readonly record struct MapPack(int Size, bool Labels)
{
    public const string DEFAULT_ID = "512-labels";

    public static MapPack Default { get; } = new(512, true);

    public string Id => this.Labels ? $"{this.Size}-labels" : $"{this.Size}-nolabels";

    public static bool HasLabels(ServerKind server) => server != ServerKind.Blackthorn;

    public MapPack For(ServerKind server) => this with { Labels = this.Labels && HasLabels(server) };

    public MapPack For(UiSize size) => size == UiSize.FourK ? this with { Size = UiSizeInfo.FOUR_K_MAP_SIZE } : this;

    public string AssetName(ServerKind server) => ReleaseRepositories.MapAssetPrefix(server) + "-" + this.Id + ".zip";

    public static bool TryParse(string? id, out MapPack pack)
    {
        if (!string.IsNullOrEmpty(id))
        {
            foreach (var size in MapPackTable.Sizes)
            {
                foreach (var labels in new[] { true, false })
                {
                    var candidate = new MapPack(size, labels);
                    if (string.Equals(candidate.Id, id, StringComparison.Ordinal))
                    {
                        pack = candidate;
                        return true;
                    }
                }
            }
        }

        pack = default;
        return false;
    }

    public static MapPack FromSetting(string? id)
    {
        if (TryParse(id, out var pack))
        {
            return pack;
        }

        return id == "small" ? new MapPack(256, true) : Default;
    }
}

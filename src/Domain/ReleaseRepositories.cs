namespace TokaZerkUIConfig.Domain;

public static class ReleaseRepositories
{
    public const string UI_OWNER = "tokajer";
    public const string UI_REPO = "tokajerui";
    public const string TOOL_OWNER = "ZZerker";
    public const string TOOL_REPO = "tokazerk-ui-manager";
    public const string MAPS_OWNER = "ZZerker";
    public const string MAPS_REPO = "daoc-ui-maps";
    public const string MAP_PREVIEWS_ASSET = "daoc-ui-maps-previews.zip";

    public static bool IsUiAsset(string name) =>
        name.StartsWith("TokaZerkUI-v", StringComparison.Ordinal) && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    public static bool IsMapPackAsset(string name, MapPack pack) => name.Equals(pack.AssetName, StringComparison.OrdinalIgnoreCase);

    public static bool IsMapPreviewsAsset(string name) => name.Equals(MAP_PREVIEWS_ASSET, StringComparison.OrdinalIgnoreCase);

    public static bool IsToolAsset(string name, string rid) => rid switch
    {
        "win-x64" => name.Equals("TokaZerkUIManager-win-x64.exe", StringComparison.OrdinalIgnoreCase),
        "linux-x64" => name.Equals("TokaZerkUIManager-linux-x64", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };
}

namespace TokaZerkUIConfig.Domain;

public static class ReleaseRepositories
{
    public const string UI_OWNER = "tokajer";
    public const string UI_REPO = "TokaZerkUI";
    public const string TOOL_OWNER = "ZZerker";
    public const string TOOL_REPO = "tokazerk-ui-manager";
    public const string MAPS_OWNER = "ZZerker";
    public const string MAPS_REPO = "daoc-ui-maps";
    public const string EDEN_MAPS_PREFIX = "daoc-ui-maps";
    public const string BLACKTHORN_MAPS_PREFIX = "blackthorn-ui-maps";
    public const string APP_IMAGE_SUFFIX = "-appimage";
    public const string LAUNCHER_MAPS_ASSET = "daoc-ui-maps-launcher-maps.zip";

    public static bool IsUiAsset(string name, UiSize size) =>
        name.StartsWith(size == UiSize.FourK ? "TokaZerkUI-4K-nomaps-v" : "TokaZerkUI-nomaps-v", StringComparison.Ordinal)
        && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    public static string MapAssetPrefix(ServerKind server) => server == ServerKind.Blackthorn ? BLACKTHORN_MAPS_PREFIX : EDEN_MAPS_PREFIX;

    public static bool IsMapPackAsset(string name, MapPack pack, ServerKind server) =>
        name.Equals(pack.AssetName(server), StringComparison.OrdinalIgnoreCase);

    public static bool IsMapPreviewsAsset(string name, ServerKind server) =>
        name.Equals(MapAssetPrefix(server) + "-previews.zip", StringComparison.OrdinalIgnoreCase);

    public static bool IsToolAsset(string name, string rid) => rid switch
    {
        "win-x64" => name.Equals("TokaZerkUIManager-win-x64.exe", StringComparison.OrdinalIgnoreCase),
        "linux-x64" => name.Equals("TokaZerkUIManager-linux-x64", StringComparison.OrdinalIgnoreCase),
        "linux-x64" + APP_IMAGE_SUFFIX => name.Equals("TokaZerkUIManager-linux-x64.AppImage", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };
}

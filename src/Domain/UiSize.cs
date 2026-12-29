namespace TokaZerkUIConfig.Domain;

public enum UiSize
{
    Normal,
    FourK
}

public static class UiSizeInfo
{
    // Only the 4K package has textures in normal size next to the doubled ones.
    public const string FOUR_K_MARKER_FILE = "assets/1x/tokazerk_frames.tga";

    public const int FOUR_K_MAP_SIZE = 1024;

    public static int Scale(this UiSize size) => size == UiSize.FourK ? 2 : 1;
}

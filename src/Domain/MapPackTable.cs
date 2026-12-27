namespace TokaZerkUIConfig.Domain;

public static class MapPackTable
{
    public static IReadOnlyList<int> Sizes { get; } = [256, 512, 1024];

    public static int ApproximateMegabytes(int size) => size switch
    {
        256 => 8,
        512 => 29,
        _ => 109,
    };
}

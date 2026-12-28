namespace TokaZerkUIConfig.Domain;

public static class MapPackTable
{
    public static IReadOnlyList<int> Sizes { get; } = [256, 512, 1024];

    public static int ApproximateMegabytes(int size, ServerKind server) => (size, server) switch
    {
        (256, ServerKind.Blackthorn) => 3,
        (512, ServerKind.Blackthorn) => 9,
        (_, ServerKind.Blackthorn) => 36,
        (256, _) => 8,
        (512, _) => 29,
        _ => 109,
    };
}

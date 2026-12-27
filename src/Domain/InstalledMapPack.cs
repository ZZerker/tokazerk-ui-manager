namespace TokaZerkUIConfig.Domain;

public sealed record InstalledMapPack(string PackId, string Tag)
{
    private const string BLACKTHORN_TAG_SUFFIX = "-blackthorn";

    public bool IsFor(ServerKind server) =>
        this.Tag.EndsWith(BLACKTHORN_TAG_SUFFIX, StringComparison.OrdinalIgnoreCase) == (server == ServerKind.Blackthorn);
}

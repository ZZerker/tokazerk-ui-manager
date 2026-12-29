namespace TokaZerkUIConfig.Domain;

public sealed record ToolConfig(
    UpdateChannel UpdateChannel = UpdateChannel.Stable,
    bool CheckForUpdatesOnStart = true,
    bool UseMapsInLauncher = false,
    bool IncludeToolBetas = false)
{
    public static ToolConfig Default { get; } = new();

    public static ToolConfig For(SemVer toolVersion) =>
        toolVersion.PreRelease is null ? Default : Default with { UpdateChannel = UpdateChannel.Beta, IncludeToolBetas = true };
}

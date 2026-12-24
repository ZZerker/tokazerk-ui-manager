using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public sealed record UpdateCheck(ReleaseInfo? UiRelease, ReleaseInfo? UiBetaRelease, ReleaseInfo? ToolRelease, SemVer ToolVersion)
{
    public bool ToolUpdateAvailable => this.ToolRelease is not null && this.ToolRelease.Version > this.ToolVersion;
}

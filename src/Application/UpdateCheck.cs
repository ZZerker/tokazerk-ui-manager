using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public sealed record UiReleases(ReleaseInfo? Release, ReleaseInfo? Beta);

public sealed record UpdateCheck(IReadOnlyDictionary<UiSize, UiReleases> Ui, ReleaseInfo? ToolRelease, SemVer ToolVersion)
{
    public bool ToolUpdateAvailable => this.ToolRelease is not null && this.ToolRelease.Version > this.ToolVersion;
}

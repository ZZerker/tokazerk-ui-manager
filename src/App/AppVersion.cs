using System.Reflection;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App;

internal static class AppVersion
{
    public static string Display { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    public static SemVer Current { get; } = SemVer.TryParse(Display, out var version) ? version : FromAssembly();

    public static string Rid =>
        System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier + (ProgramFile.IsAppImage ? ReleaseRepositories.APP_IMAGE_SUFFIX : "");

    private static SemVer FromAssembly()
    {
        var version = typeof(AppVersion).Assembly.GetName().Version;
        return version is null ? new SemVer(0, 0, 0) : new SemVer(version.Major, version.Minor, version.Build);
    }
}

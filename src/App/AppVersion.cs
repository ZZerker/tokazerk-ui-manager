using System.Reflection;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App;

internal static class AppVersion
{
    public static SemVer Current { get; } = FromAssembly();

    // The informational version keeps the -beta.N suffix that Version drops; the +commit part is cut.
    public static string Display { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? Current.ToString();

    public static string Rid => System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier;

    private static SemVer FromAssembly()
    {
        var version = typeof(AppVersion).Assembly.GetName().Version;
        return version is null ? new SemVer(0, 0, 0) : new SemVer(version.Major, version.Minor, version.Build);
    }
}

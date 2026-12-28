using Microsoft.Extensions.DependencyInjection;

namespace TokaZerkUIConfig.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddTransient<DetectInstalls>();
        services.AddTransient<ValidateInstall>();
        services.AddTransient<LoadCurrentState>();
        services.AddTransient<ApplyFontSettings>();
        services.AddTransient<ApplyVariant>();
        services.AddTransient<ApplyMapPack>();
        services.AddTransient<ApplyWarMaps>();
        services.AddTransient<ApplyLauncherMaps>();
        services.AddTransient<ResetAll>();
        services.AddTransient<CheckForUpdates>();
        services.AddTransient<FindUpdates>();
        services.AddTransient<InstallUi>();
        services.AddTransient<UpdateMaps>();
        services.AddTransient<UpdateSelf>();

        return services;
    }
}

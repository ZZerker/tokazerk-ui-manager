using Microsoft.Extensions.DependencyInjection;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App;

public static class DependencyInjection
{
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddTransient<InstallViewModel>();
        services.AddTransient<MapsViewModel>();
        services.AddTransient<FontsViewModel>();
        // FontsViewModel shows it, MainWindowViewModel applies it: both need the same instance.
        services.AddSingleton<WindowsViewModel>();
        services.AddTransient<MainWindowViewModel>();

        return services;
    }
}

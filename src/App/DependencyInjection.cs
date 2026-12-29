using Microsoft.Extensions.DependencyInjection;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App;

public static class DependencyInjection
{
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddTransient<InstallViewModel>();
        services.AddTransient<MapsViewModel>();
        // Shared by several view models: all need the same instance.
        services.AddSingleton<WindowsViewModel>();
        services.AddSingleton<FontsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddTransient<MainWindowViewModel>();

        return services;
    }
}

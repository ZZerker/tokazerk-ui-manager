using Microsoft.Extensions.DependencyInjection;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App;

public static class DependencyInjection
{
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddTransient<InstallViewModel>();
        services.AddTransient<MapsViewModel>();
        // Several view models work with these: all need the same instance.
        services.AddSingleton<WindowsViewModel>();
        services.AddSingleton<FontsViewModel>();
        services.AddTransient<GameViewModel>();
        services.AddTransient<MainWindowViewModel>();

        return services;
    }
}

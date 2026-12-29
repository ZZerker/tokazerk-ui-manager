using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton(LocatorEnvironment.Current());
        services.AddSingleton<HttpClient>();
        services.AddSingleton<IReleaseSource, GitHubReleaseSource>();

        services.AddSingleton<IFontDefinitionStore, AssetsXmlFontStore>();
        services.AddSingleton<ISettingsRepository, JsonSettingsRepository>();
        services.AddSingleton<IToolConfigStore, JsonToolConfigStore>();
        services.AddSingleton<IBackupStore, FolderBackupStore>();
        services.AddSingleton<IVariantStore, FileVariantStore>();
        services.AddSingleton<IInstallLocator, PlatformInstallLocator>();
        services.AddSingleton<IInstalledUiReader, TokazerkJsonReader>();
        services.AddSingleton<ILegacyUiReader, LegacyUiReader>();
        services.AddSingleton<IInstallGuard>(provider => new InstallGuard(provider.GetRequiredService<IFileSystem>()));
        services.AddSingleton<IToolLog, FileToolLog>();
        services.AddSingleton<IUiArchiveStore, ZipUiArchiveStore>();
        services.AddSingleton<GameViewLoader>();
        services.AddSingleton<WarMapRenderer>();
        services.AddSingleton<WarMapPackSource>();
        services.AddSingleton<IMapThumbnailSource, DdsThumbnailSource>();
        services.AddSingleton<IMapPackStore, ZipMapPackStore>();
        services.AddSingleton<IWarMapStore, ZipWarMapStore>();
        services.AddSingleton<ILauncherMapStore>(provider =>
            new EdenLauncherMapStore(provider.GetRequiredService<IFileSystem>(), provider.GetRequiredService<LocatorEnvironment>()));
        services.AddSingleton<IMapPreviewSource, GitHubMapPreviewSource>();
        services.AddSingleton<ISelfUpdater, ExeSwapSelfUpdater>();

        return services;
    }
}

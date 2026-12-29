using System.IO.Abstractions.TestingHelpers;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class JsonToolConfigStoreTests
{
    private static readonly string AppData = MockUnixSupport.Path(@"C:\AppData");
    private static readonly string ToolDirectory = MockUnixSupport.Path(@"C:\AppData\TokaZerkUIConfig");
    private static readonly string ConfigFile = MockUnixSupport.Path(@"C:\AppData\TokaZerkUIConfig\config.json");

    [Fact]
    public async Task SaveUsesWindowsAppDataPath()
    {
        var fileSystem = new MockFileSystem();
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        await store.SaveAsync(ToolConfig.Default, CancellationToken.None);

        Assert.True(fileSystem.File.Exists(ConfigFile));
        Assert.Empty(fileSystem.Directory.GetFiles(ToolDirectory, "*.tmp"));
    }

    [Fact]
    public async Task SaveUsesLinuxConfigPath()
    {
        var fileSystem = new MockFileSystem();
        var environment = new LocatorEnvironment(null, "/home/user", null, null, IsWindows: false);
        var store = new JsonToolConfigStore(fileSystem, environment);

        await store.SaveAsync(ToolConfig.Default, CancellationToken.None);

        Assert.True(fileSystem.File.Exists("/home/user/.config/TokaZerkUIConfig/config.json"));
    }

    [Fact]
    public async Task LoadReturnsNothingWhenFileIsMissing()
    {
        var fileSystem = new MockFileSystem();
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Null(config);
    }

    [Fact]
    public void ABetaToolIncludesBetaReleasesByDefault()
    {
        Assert.Equal(UpdateChannel.Beta, ToolConfig.For(new SemVer(1, 0, 0, 0, 4)).UpdateChannel);
        Assert.True(ToolConfig.For(new SemVer(1, 0, 0, 0, 4)).IncludeToolBetas);
        Assert.Equal(UpdateChannel.Stable, ToolConfig.For(new SemVer(1, 0, 0)).UpdateChannel);
        Assert.False(ToolConfig.For(new SemVer(1, 0, 0)).IncludeToolBetas);
    }

    [Fact]
    public async Task SaveThenLoadRoundTrips()
    {
        var fileSystem = new MockFileSystem();
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);
        var expected = new ToolConfig(UpdateChannel.Beta, CheckForUpdatesOnStart: false, IncludeToolBetas: true);

        await store.SaveAsync(expected, CancellationToken.None);
        var loaded = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(expected, loaded);
    }

    [Fact]
    public async Task LoadReturnsDefaultWhenJsonIsMalformed()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(ConfigFile, new MockFileData("{ not json"));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(ToolConfig.Default, config);
    }

    [Fact]
    public async Task LoadReturnsDefaultWhenJsonIsNull()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(ConfigFile, new MockFileData("null"));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(ToolConfig.Default, config);
    }

    [Fact]
    public async Task LoadNormalizesUnknownNumericUpdateChannel()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(
            ConfigFile,
            new MockFileData("""{"updateChannel":42,"checkForUpdatesOnStart":false}"""));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(UpdateChannel.Stable, config!.UpdateChannel);
        Assert.False(config.CheckForUpdatesOnStart);
    }

    [Fact]
    public async Task LoadNormalizesUnknownStringUpdateChannel()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(
            ConfigFile,
            new MockFileData("""{"updateChannel":"Nightly","checkForUpdatesOnStart":false}"""));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(UpdateChannel.Stable, config!.UpdateChannel);
        Assert.False(config.CheckForUpdatesOnStart);
    }

    [Fact]
    public async Task LoadNormalizesNullUpdateChannel()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(
            ConfigFile,
            new MockFileData("""{"updateChannel":null,"checkForUpdatesOnStart":false}"""));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(UpdateChannel.Stable, config!.UpdateChannel);
        Assert.False(config.CheckForUpdatesOnStart);
    }

    [Fact]
    public async Task MissingBasePathLoadsNothingAndRejectsSave()
    {
        var fileSystem = new MockFileSystem();
        var environment = new LocatorEnvironment(null, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);

        var config = await store.LoadAsync(CancellationToken.None);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.SaveAsync(ToolConfig.Default, CancellationToken.None));

        Assert.Null(config);
        Assert.Contains("user configuration directory", exception.Message);
    }

    [Fact]
    public async Task CancelledSavePreservesExistingConfig()
    {
        var fileSystem = new MockFileSystem();
        var path = ConfigFile;
        var original = """{"updateChannel":"Beta","checkForUpdatesOnStart":false}""";
        fileSystem.AddFile(path, new MockFileData(original));
        var environment = new LocatorEnvironment(AppData, null, null, null, IsWindows: true);
        var store = new JsonToolConfigStore(fileSystem, environment);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.SaveAsync(ToolConfig.Default, cancellation.Token));

        Assert.Equal(original, fileSystem.File.ReadAllText(path));
        Assert.Empty(fileSystem.Directory.GetFiles(ToolDirectory, "*.tmp"));
    }
}

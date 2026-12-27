using System.Buffers.Binary;
using System.IO.Abstractions;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public sealed class LauncherMapTests : IDisposable
{
    private const string TAG = "v1.4.0";
    private const string OUTDOOR = "zone000.jpg";
    private const string STRIP = "strip/zone000.jpg";
    private const string WAR_MAP = "zone163.jpg";
    private const string LARGE_WAR_MAP = "zone164.jpg";
    private const string NOT_IN_PACK = "zone005.jpg";

    private static readonly Dictionary<string, string> Originals = new()
    {
        [OUTDOOR] = "original outdoor",
        [STRIP] = "original strip",
        [WAR_MAP] = "original war map",
        [LARGE_WAR_MAP] = "original",
        [NOT_IN_PACK] = "original other",
    };

    private readonly string root = Path.Combine(Path.GetTempPath(), $"TokaZerkLauncher-{Guid.NewGuid():N}");
    private readonly FileSystem fileSystem = new();
    private bool isLauncherRunning;

    public LauncherMapTests() => this.InstallLauncher("1");

    private string Launcher => Path.Combine(this.root, "Eden Launcher");

    private string Zones => new LauncherMapInstaller(this.fileSystem).ZonesPath(this.Launcher);

    public void Dispose() => Directory.Delete(this.root, recursive: true);

    [Fact]
    public async Task InstallsOurImagesAndRestoresTheOriginals()
    {
        var store = this.CreateStore();
        Assert.Equal(new LauncherMaps(this.Launcher, null, false), store.Find());

        await this.InstallAsync(store);

        Assert.Equal("our outdoor, larger than the original", this.Read(OUTDOOR));
        Assert.Equal("our strip", this.Read(STRIP));
        Assert.Equal(Originals[NOT_IN_PACK], this.Read(NOT_IN_PACK));
        Assert.False(File.Exists(Path.Combine(this.Zones, "zone999.jpg")));
        Assert.Equal(new LauncherMaps(this.Launcher, TAG, true), store.Find());

        await store.RestoreAsync(this.Launcher, CancellationToken.None);

        this.AssertOriginals();
        Assert.Equal(new LauncherMaps(this.Launcher, null, false), store.Find());
        Assert.Empty(Directory.GetFiles(this.Zones, "*tokazerk*"));
    }

    [Fact]
    public async Task WarMapImagesKeepTheSizeOfTheOriginal()
    {
        await this.InstallAsync(this.CreateStore());

        Assert.Equal("our war".PadRight(Originals[WAR_MAP].Length, '\0'), this.Read(WAR_MAP));
        Assert.Equal(Originals[LARGE_WAR_MAP], this.Read(LARGE_WAR_MAP));
    }

    [Fact]
    public async Task InstallingTwiceKeepsTheOriginals()
    {
        var store = this.CreateStore();
        await this.InstallAsync(store);
        await store.InstallAsync(this.Launcher, TAG, CancellationToken.None);

        await store.RestoreAsync(this.Launcher, CancellationToken.None);

        this.AssertOriginals();
    }

    [Fact]
    public async Task ALauncherUpdateIsNoticedAndItsNewImagesAreTheOriginals()
    {
        var store = this.CreateStore();
        await this.InstallAsync(store);
        this.InstallLauncher("2, longer");

        Assert.Null(store.Find()?.InstalledTag);
        Assert.True(store.HasDownload(TAG));

        await store.InstallAsync(this.Launcher, TAG, CancellationToken.None);
        await store.RestoreAsync(this.Launcher, CancellationToken.None);

        this.AssertOriginals();
    }

    [Fact]
    public async Task MissingOriginalsAreReported()
    {
        File.WriteAllText(Path.Combine(this.Zones, OUTDOOR), "changed by another tool");
        var store = this.CreateStore();
        await this.InstallAsync(store);

        var problem = await Assert.ThrowsAsync<InstallProblemException>(() => store.RestoreAsync(this.Launcher, CancellationToken.None));

        Assert.Equal(InstallProblemCode.LauncherOriginalsMissing, problem.Problem.Code);
        Assert.Equal(Originals[STRIP], this.Read(STRIP));
    }

    [Fact]
    public async Task ARunningLauncherIsNotTouched()
    {
        this.isLauncherRunning = true;

        var problem = await Assert.ThrowsAsync<InstallProblemException>(() => this.InstallAsync(this.CreateStore()));

        Assert.Equal(InstallProblemCode.LauncherRunning, problem.Problem.Code);
        this.AssertOriginals();
    }

    [Fact]
    public async Task ADamagedDownloadIsThrownAway()
    {
        var store = this.CreateStore();
        var download = store.CreateDownloadPath();
        File.WriteAllText(download, "no zip");
        store.KeepDownload(download, TAG);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.InstallAsync(this.Launcher, TAG, CancellationToken.None));

        Assert.False(store.HasDownload(TAG));
        this.AssertOriginals();
    }

    [Fact]
    public void AnotherFolderIsRefused()
    {
        var installer = new LauncherMapInstaller(this.fileSystem);

        Assert.Throws<InstallProblemException>(() => installer.Install(this.root, this.root, TAG));
        Assert.Throws<InstallProblemException>(() => installer.Restore("Eden Launcher"));
    }

    [Fact]
    public void ExitCodesOfTheHelperBecomeProblems()
    {
        LauncherTask.ThrowOnFailure(0);

        var running = Assert.Throws<InstallProblemException>(() => LauncherTask.ThrowOnFailure(1000 + (int)InstallProblemCode.LauncherRunning));
        Assert.Equal(InstallProblemCode.LauncherRunning, running.Problem.Code);
        Assert.Throws<UnauthorizedAccessException>(() => LauncherTask.ThrowOnFailure(new UnauthorizedAccessException().HResult));
    }

    private EdenLauncherMapStore CreateStore() => new(
        this.fileSystem,
        new LocatorEnvironment(Path.Combine(this.root, "appdata"), null, null, this.root, IsWindows: true),
        () => this.isLauncherRunning);

    private Task InstallAsync(EdenLauncherMapStore store)
    {
        var download = store.CreateDownloadPath();
        using (var archive = ZipFile.Open(download, ZipArchiveMode.Create))
        {
            AddEntry(archive, OUTDOOR, "our outdoor, larger than the original");
            AddEntry(archive, STRIP, "our strip");
            AddEntry(archive, WAR_MAP, "our war");
            AddEntry(archive, LARGE_WAR_MAP, "our war map is too large");
            AddEntry(archive, "zone999.jpg", "unknown to the launcher");
            AddEntry(archive, "../evil.exe", "no");
        }

        store.KeepDownload(download, TAG);
        return store.InstallAsync(this.Launcher, TAG, CancellationToken.None);
    }

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(content);
    }

    private void InstallLauncher(string version)
    {
        if (Directory.Exists(this.Launcher))
        {
            Directory.Delete(this.Launcher, recursive: true);
        }

        Directory.CreateDirectory(Path.Combine(this.Zones, "strip"));
        File.WriteAllText(Path.Combine(this.Launcher, "Eden Launcher.exe"), "");
        foreach (var (name, content) in Originals)
        {
            File.WriteAllText(Path.Combine(this.Zones, name), content);
        }

        var images = Originals.Where(image => !image.Key.StartsWith("strip/", StringComparison.Ordinal)).ToDictionary(image => image.Key, image => Describe(image.Value));
        images["strip"] = new { files = new Dictionary<string, object> { [OUTDOOR] = Describe(Originals[STRIP]) } };
        images["zones.json"] = new { size = 1, unpacked = true };
        var index = new { version, files = new { @out = new { files = new { renderer = new { files = new { zones = new { files = images } } } } } } };
        var json = JsonSerializer.SerializeToUtf8Bytes(index);
        var header = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(12), json.Length);
        File.WriteAllBytes(Path.Combine(this.Launcher, "resources", "app.asar"), [.. header, .. json]);
    }

    private static object Describe(string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return new { size = bytes.Length, integrity = new { algorithm = "SHA256", hash = Convert.ToHexStringLower(SHA256.HashData(bytes)) } };
    }

    private string Read(string name) => File.ReadAllText(Path.Combine(this.Zones, name));

    private void AssertOriginals() => Assert.All(Originals, image => Assert.Equal(image.Value, this.Read(image.Key)));
}

using System.IO.Abstractions;
using System.IO.Compression;
using System.Text;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public sealed class InstallFlowTests : IDisposable
{
    private const string LEGACY_TITLE = "Tokajer's and Zerkers DAOC UI Eden 1.0.11\r\n";
    private const string MARKER = """{"name":"TokaZerkUI","version":"%","built":"2026-12-24"}""";

    private static readonly ReleaseInfo Release = new(new SemVer(2, 0, 0), "v2.0.0", "TokaZerkUI-nomaps-v2.0.0.zip", "ui", "");

    private readonly string root = Path.Combine(Path.GetTempPath(), $"TokaZerkInstall-{Guid.NewGuid():N}");
    private readonly FileSystem fileSystem = new();
    private readonly FakeReleases releases = new();
    private readonly FakeLog log = new();
    private readonly UiInstall install;
    private bool isGameRunning;

    public InstallFlowTests()
    {
        this.install = new UiInstall(this.root, Path.Combine(this.root, "ui", "custom"), InstallSource.Manual, ServerKind.Eden);
        Directory.CreateDirectory(Path.Combine(this.root, "ui"));
        File.WriteAllText(Path.Combine(this.root, "camelot.exe"), "");
        this.WriteGame("ui/atlantis/uimain.xml", "game default");

        var assets = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "assets.xml"), Encoding.Latin1);
        string[] warMaps = ["realmwar_agramon.xml", "realmwar_alb.xml", "realmwar_hib.xml", "realmwar_mid.xml", "realmwar_key.xml"];
        this.releases.Files["ui"] = Zip(
            [.. warMaps.Select(file => ($"custom/{file}", "nf")),
            .. warMaps.Select(file => ($"custom/Options/RealmWar/OF/{file}", "of")),
            ("custom/Options/RealmWarSymbols/OF_3D/realmwar_key.xml", "of 3d"),
            ("custom/tokazerk.json", MARKER.Replace("%", "2.0.0")),
            ("custom/assets.xml", assets),
            ("custom/custom2_window.xml", "blue"),
            ("custom/Options/TargetWindow/blue(TokaZerk)/custom2_window.xml", "blue"),
            ("custom/Options/TargetWindow/purple/custom2_window.xml", "purple"),
            ("custom/map_window.xml", "large"),
            ("custom/Options/MapWindow/small_maps/map_window.xml", "small"),
            ("custom/Options/MapWindow/large_maps/map_window.xml", "large"),
            ("custom/maps/no_map.dds", "none")]);
        this.releases.Files["maps"] = Zip(("Maps/z000.dds", "new map"), ("Maps/areas.dat", "areas"), ("Maps/regions.dat", "regions"));
        this.releases.Files["blackthorn maps"] = Zip(("Maps/z000.dds", "blackthorn map"), ("Maps/areas.dat", "areas"), ("Maps/regions.dat", "regions"));
        this.releases.Files["warmaps"] = Zip(("warmap/alb/nf_albmap.tga", "war map"));
    }

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(this.root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(this.root, recursive: true);
    }

    [Fact]
    public async Task EmptyFolderGetsTheUiWithMapsAndNoBackup()
    {
        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        Assert.Null(result.BackupPath);
        Assert.Empty(result.Warnings);
        this.AssertInstalled();
        this.AssertNoTemporaryFiles();
    }

    [Theory]
    [InlineData("other.xml", "foreign", InstalledUiKind.Other)]
    [InlineData("uimain.xml", "game default", InstalledUiKind.GameDefault)]
    [InlineData("versioninfo.txt", LEGACY_TITLE, InstalledUiKind.LegacyTokaZerk)]
    [InlineData("tokazerk.json", "{ broken", InstalledUiKind.DamagedTokaZerk)]
    public async Task EveryOtherUiIsZippedAndReplacedCompletely(string file, string content, InstalledUiKind kind)
    {
        this.WriteCustom(file, content);
        var before = this.Snapshot();
        Assert.Equal(kind, (await new TokazerkJsonReader(this.fileSystem).ReadAsync(this.install.CustomPath, CancellationToken.None)).Kind);

        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        this.AssertInstalled();
        Assert.Equal(before, ReadZip(result.BackupPath!));
        this.AssertNoTemporaryFiles();
    }

    [Fact]
    public async Task OldTokaZerkUiKeepsMapSizeAndPurpleTarget()
    {
        this.WriteCustom("versioninfo.txt", LEGACY_TITLE);
        this.WriteCustom("custom2_window.xml", "old purple");
        this.WriteCustom("Options/TargetWindow/purple/custom2_window.xml", "old purple");
        var header = new byte[128];
        BitConverter.GetBytes(256).CopyTo(header, 16);
        Directory.CreateDirectory(this.Custom("Maps"));
        await File.WriteAllBytesAsync(this.Custom("Maps/z000.dds"), header);

        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        Assert.Equal("purple", File.ReadAllText(this.Custom("custom2_window.xml")));
        var settings = await new JsonSettingsRepository(this.fileSystem).LoadAsync(this.install.CustomPath, CancellationToken.None);
        Assert.Equal("256-labels", settings!.Variants.MapSize);
        Assert.Contains("daoc-ui-maps-256-labels.zip", this.releases.Requested);
    }

    [Fact]
    public async Task UpdateKeepsSettingsAndTheNewestMapsWithoutDownloadingThem()
    {
        await this.InstallOlderVersionAsync();
        var fonts = FontSettings.Default.With(FontTier.Large, 13);
        await new JsonSettingsRepository(this.fileSystem).SaveAsync(
            this.install.CustomPath,
            UiSettings.Default with { Fonts = fonts, Variants = new VariantSelection(TargetWindow: VariantTable.PURPLE_TARGET_ID) },
            CancellationToken.None);
        this.releases.Downloads.Clear();

        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        this.AssertInstalled();
        Assert.Equal("purple", File.ReadAllText(this.Custom("custom2_window.xml")));
        Assert.Equal(13, (await new AssetsXmlFontStore(this.fileSystem).ReadAsync(this.install.CustomPath, CancellationToken.None)).Get(FontTier.Large));
        Assert.DoesNotContain("maps", this.releases.Downloads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateKeepsTheMapWindowForSmallMaps(bool withoutNewMaps)
    {
        await this.InstallOlderVersionAsync();
        this.WriteCustom("maps/tokazerk-maps.json", """{"packId":"256-labels","tag":"v1.5.0"}""");
        await new JsonSettingsRepository(this.fileSystem).SaveAsync(
            this.install.CustomPath,
            UiSettings.Default with { Variants = new VariantSelection(MapSize: "256-labels") },
            CancellationToken.None);

        var result = await this.CreateUseCase().ExecuteAsync(this.install, Release, withoutNewMaps, null, CancellationToken.None);

        Assert.True(result.Success, this.log.Text);
        Assert.Equal("small", File.ReadAllText(this.Custom("map_window.xml")));
    }

    [Fact]
    public async Task SwitchingToFourKAndBackKeepsFontsAndMapSize()
    {
        var assets = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "assets.xml"), Encoding.Latin1);
        this.releases.Files["4k"] = Zip(
            ("custom/tokazerk.json", MARKER.Replace("%", "2.0.0")),
            ("custom/assets.xml", assets),
            ("custom/assets/1x/tokazerk_frames.tga", "frames"),
            ("custom/map_window.xml", "xlarge"),
            ("custom/Options/MapWindow/small_maps/map_window.xml", "small"),
            ("custom/Options/MapWindow/xlarge_maps/map_window.xml", "xlarge"));
        Assert.True((await this.InstallAsync()).Success, this.log.Text);
        var settings = new JsonSettingsRepository(this.fileSystem);
        var fonts = FontSettings.Default.With(FontTier.Large, 13);
        await settings.SaveAsync(
            this.install.CustomPath,
            UiSettings.Default with { Fonts = fonts, Variants = new VariantSelection(MapSize: "256-labels") },
            CancellationToken.None);

        Assert.True((await this.CreateUseCase().ExecuteAsync(this.install, Release with { AssetUrl = "4k" }, false, null, CancellationToken.None)).Success, this.log.Text);

        Assert.Equal("daoc-ui-maps-1024-labels.zip", this.releases.Requested.Last(name => !name.Contains("warmaps")));
        Assert.Equal("xlarge", File.ReadAllText(this.Custom("map_window.xml")));
        Assert.Contains("<Height>26</Height>", File.ReadAllText(this.Custom("assets.xml")));

        Assert.True((await this.InstallAsync()).Success, this.log.Text);

        Assert.Equal("daoc-ui-maps-256-labels.zip", this.releases.Requested.Last(name => !name.Contains("warmaps")));
        Assert.Equal("small", File.ReadAllText(this.Custom("map_window.xml")));
        Assert.Equal(fonts, await new AssetsXmlFontStore(this.fileSystem).ReadAsync(this.install.CustomPath, CancellationToken.None));
        Assert.DoesNotContain("<Height>26</Height>", File.ReadAllText(this.Custom("assets.xml")));
    }

    [Fact]
    public async Task OnlyTheNewestOwnBackupIsKeptAndForeignOnesAlways()
    {
        this.WriteCustom("other.xml", "foreign");
        var foreign = (await this.InstallAsync()).BackupPath!;
        var first = (await this.InstallAsync()).BackupPath!;
        var second = (await this.InstallAsync()).BackupPath!;

        Assert.True(File.Exists(foreign));
        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Theory]
    [InlineData("ui", InstallProblemCode.Offline)]
    [InlineData("maps", InstallProblemCode.MapsFailed)]
    public async Task FailedDownloadLeavesTheInstalledUiUntouched(string url, InstallProblemCode expected)
    {
        this.WriteCustom("other.xml", "foreign");
        var before = this.Snapshot();
        this.releases.Failing = url;

        var result = await this.InstallAsync();

        Assert.Equal(expected, result.Problem?.Code);
        Assert.Equal(before, this.Snapshot());
        this.AssertNoTemporaryFiles();
    }

    [Theory]
    [InlineData("ui", InstallProblemCode.DamagedDownload)]
    [InlineData("maps", InstallProblemCode.MapsFailed)]
    public async Task DamagedDownloadLeavesTheInstalledUiUntouched(string url, InstallProblemCode expected)
    {
        this.WriteCustom("other.xml", "foreign");
        var before = this.Snapshot();
        this.releases.Files[url] = this.releases.Files[url][..40];

        var result = await this.InstallAsync();

        Assert.Equal(expected, result.Problem?.Code);
        Assert.Equal(before, this.Snapshot());
        this.AssertNoTemporaryFiles();
    }

    [Theory]
    [InlineData("ui")]
    [InlineData("maps")]
    [InlineData("warmaps")]
    public async Task CancelAtEveryDownloadLeavesTheInstalledUiUntouched(string url)
    {
        this.WriteCustom("other.xml", "foreign");
        var before = this.Snapshot();
        using var cancellation = new CancellationTokenSource();
        this.releases.BeforeDownload = requested =>
        {
            if (requested == url)
            {
                cancellation.Cancel();
            }
        };

        var result = await this.CreateUseCase().ExecuteAsync(this.install, Release, false, null, cancellation.Token);

        Assert.True(result.Cancelled);
        Assert.Equal(before, this.Snapshot());
        this.AssertNoTemporaryFiles();
    }

    [Fact]
    public async Task FileInUseLeavesTheInstalledUiUntouched()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        this.WriteCustom("other.xml", "foreign");
        var before = this.Snapshot();
        InstallResult result;
        await using (File.Open(this.Custom("other.xml"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            result = await this.InstallAsync();
        }

        Assert.Equal(InstallProblemCode.FileInUse, result.Problem?.Code);
        Assert.Equal(before, this.Snapshot());
        this.AssertNoTemporaryFiles();
    }

    [Fact]
    public async Task MissingWarMapsAreOnlyAWarning()
    {
        this.releases.Failing = "warmaps";

        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public async Task WithoutNewMapsKeepsTheOldMaps()
    {
        this.WriteCustom("other.xml", "foreign");
        this.WriteCustom("Maps/z000.dds", "old map");
        this.releases.Failing = "maps";

        var result = await this.CreateUseCase().ExecuteAsync(this.install, Release, true, null, CancellationToken.None);

        Assert.True(result.Success, this.log.Text);
        Assert.Equal("old map", File.ReadAllText(this.Custom("maps/z000.dds")));
    }

    [Fact]
    public async Task ReadOnlyFilesDoNotStopTheInstallation()
    {
        this.WriteCustom("other.xml", "foreign");
        File.SetAttributes(this.Custom("other.xml"), FileAttributes.ReadOnly);

        var result = await this.InstallAsync();

        Assert.True(result.Success, this.log.Text);
        this.AssertNoTemporaryFiles();
    }

    [Fact]
    public async Task RestoreBringsTheForeignUiBackExactly()
    {
        this.WriteCustom("other.xml", "foreign");
        this.WriteCustom("textures/a.tga", "texture");
        var before = this.Snapshot();
        var useCase = this.CreateUseCase();
        await useCase.ExecuteAsync(this.install, Release, false, null, CancellationToken.None);
        var backup = Assert.Single(this.CreateArchiveStore().ListBackups(this.install.CustomPath));

        var result = await useCase.RestoreAsync(this.install, backup, null, CancellationToken.None);

        Assert.True(result.Success, this.log.Text);
        Assert.Equal(before, this.Snapshot());
        Assert.True(File.Exists(result.BackupPath));
    }

    [Fact]
    public async Task ChecksStopBeforeAnythingIsDownloaded()
    {
        this.WriteCustom(".git/HEAD", "ref");
        Assert.Equal(InstallProblemCode.GitCheckout, (await this.InstallAsync()).Problem?.Code);

        this.isGameRunning = true;
        Assert.Equal(InstallProblemCode.GameRunning, (await this.InstallAsync()).Problem?.Code);

        File.Delete(Path.Combine(this.root, "camelot.exe"));
        Assert.Equal(InstallProblemCode.NotAGameFolder, (await this.InstallAsync()).Problem?.Code);
        Assert.Empty(this.releases.Downloads);
    }

    [Fact]
    public async Task BlackthornGetsTheOldFrontiersWarMapAndEdenTheOther()
    {
        Assert.True((await this.InstallAsync()).Success, this.log.Text);
        Assert.Equal("nf", File.ReadAllText(this.Custom("realmwar_alb.xml")));

        var result = await this.CreateUseCase().ExecuteAsync(this.install with { Server = ServerKind.Blackthorn }, Release, false, null, CancellationToken.None);

        Assert.True(result.Success, this.log.Text);
        Assert.Empty(result.Warnings);
        Assert.Equal("blackthorn map", File.ReadAllText(this.Custom("maps/z000.dds")));
        Assert.False(File.Exists(this.Custom("warmap/alb/nf_albmap.tga")));
        Assert.Equal("of", File.ReadAllText(this.Custom("realmwar_alb.xml")));
        Assert.Equal("of 3d", File.ReadAllText(this.Custom("realmwar_key.xml")));

        Assert.True((await this.InstallAsync()).Success, this.log.Text);
        Assert.Equal("nf", File.ReadAllText(this.Custom("realmwar_alb.xml")));
        Assert.Equal("nf", File.ReadAllText(this.Custom("realmwar_key.xml")));
    }

    [Fact]
    public async Task FirstInstallOnBlackthornNeedsConsent()
    {
        this.WriteCustom("uimain.xml", "foreign");
        var before = this.Snapshot();
        var blackthorn = this.install with { Server = ServerKind.Blackthorn };

        var result = await this.CreateUseCase().ExecuteAsync(blackthorn, Release, false, null, CancellationToken.None);

        Assert.Equal(InstallProblemCode.MadeForEden, result.Problem?.Code);
        Assert.Empty(this.releases.Downloads);
        Assert.Equal(before, this.Snapshot());

        result = await this.CreateUseCase().ExecuteAsync(blackthorn with { IsRiskAccepted = true }, Release, false, null, CancellationToken.None);

        Assert.True(result.Success, this.log.Text);
        Assert.Equal("of", File.ReadAllText(this.Custom("realmwar_alb.xml")));
    }

    private async Task InstallOlderVersionAsync()
    {
        Assert.True((await this.InstallAsync()).Success, this.log.Text);
        this.WriteCustom("tokazerk.json", MARKER.Replace("%", "1.9.0"));
    }

    private Task<InstallResult> InstallAsync() => this.CreateUseCase().ExecuteAsync(this.install, Release, false, null, CancellationToken.None);

    private ZipUiArchiveStore CreateArchiveStore() => new(this.fileSystem, new TokazerkJsonReader(this.fileSystem));

    private InstallUi CreateUseCase()
    {
        var archiveStore = this.CreateArchiveStore();
        var settings = new JsonSettingsRepository(this.fileSystem);
        var mapPacks = new ZipMapPackStore(this.fileSystem);
        return new InstallUi(
            new InstallGuard(this.fileSystem, () => this.isGameRunning),
            this.releases,
            archiveStore,
            new TokazerkJsonReader(this.fileSystem),
            new LegacyUiReader(this.fileSystem),
            settings,
            new AssetsXmlFontStore(this.fileSystem),
            new FileVariantStore(this.fileSystem, new FolderBackupStore(this.fileSystem)),
            mapPacks,
            new ApplyMapPack(this.releases, archiveStore, mapPacks, settings, new TokazerkJsonReader(this.fileSystem)),
            new ApplyWarMaps(this.releases, archiveStore, new ZipWarMapStore(this.fileSystem), settings),
            this.log);
    }

    private void AssertInstalled()
    {
        Assert.Contains("2.0.0", File.ReadAllText(this.Custom("tokazerk.json")));
        Assert.Equal("new map", File.ReadAllText(this.Custom("maps/z000.dds")));
        Assert.Equal("none", File.ReadAllText(this.Custom("maps/no_map.dds")));
        Assert.Equal("war map", File.ReadAllText(this.Custom("warmap/alb/nf_albmap.tga")));
        Assert.True(File.Exists(this.Custom("tokazerk_config/settings.json")));
    }

    private void AssertNoTemporaryFiles()
    {
        var backups = Path.Combine(this.root, "ui", "backups");
        if (Directory.Exists(backups))
        {
            Assert.DoesNotContain(Directory.GetFileSystemEntries(backups), path => Path.GetFileName(path).StartsWith('.'));
        }
    }

    private string Custom(string relative) => Path.Combine(this.install.CustomPath, relative);

    private void WriteCustom(string relative, string content) => Write(this.Custom(relative), content);

    private void WriteGame(string relative, string content) => Write(Path.Combine(this.root, relative), content);

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private SortedDictionary<string, string> Snapshot() => new(
        Directory.EnumerateFiles(this.install.CustomPath, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(this.install.CustomPath, path).Replace('\\', '/'), File.ReadAllText));

    private static SortedDictionary<string, string> ReadZip(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        return new(archive.Entries.Where(entry => entry.Name.Length > 0).ToDictionary(
            entry => entry.FullName,
            entry =>
            {
                using var reader = new StreamReader(entry.Open());
                return reader.ReadToEnd();
            }));
    }

    private static byte[] Zip(params (string Name, string Content)[] files)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.Latin1);
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class FakeReleases : IReleaseSource
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public List<string> Downloads { get; } = [];

        public List<string> Requested { get; } = [];

        public string? Failing { get; set; }

        public Action<string>? BeforeDownload { get; set; }

        public Task<ReleaseInfo?> GetLatestAsync(string owner, string repo, bool includePreReleases, Func<string, bool> assetFilter, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ReleaseInfo?> GetNewestWithAssetAsync(string owner, string repo, Func<string, bool> assetFilter, CancellationToken ct)
        {
            string[] names =
            [
                "daoc-ui-maps-256-labels.zip",
                "daoc-ui-maps-512-labels.zip",
                "daoc-ui-maps-512-nolabels.zip",
                "daoc-ui-maps-1024-labels.zip",
                "daoc-ui-maps-warmaps-labels.zip",
                "blackthorn-ui-maps-512-nolabels.zip",
            ];
            var name = names.Single(assetFilter);
            this.Requested.Add(name);
            var isBlackthorn = name.StartsWith("blackthorn", StringComparison.Ordinal);
            var url = name.Contains("warmaps", StringComparison.Ordinal) ? "warmaps" : isBlackthorn ? "blackthorn maps" : "maps";
            return Task.FromResult<ReleaseInfo?>(new ReleaseInfo(new SemVer(1, 5, 0), isBlackthorn ? "v1.5.0-blackthorn" : "v1.5.0", name, url, ""));
        }

        public async Task DownloadAsync(string url, string destinationFile, IProgress<double>? progress, CancellationToken ct)
        {
            this.Downloads.Add(url);
            this.BeforeDownload?.Invoke(url);
            ct.ThrowIfCancellationRequested();
            if (url == this.Failing)
            {
                throw new HttpRequestException("no connection");
            }

            await File.WriteAllBytesAsync(destinationFile, this.Files[url], ct);
        }
    }

    private sealed class FakeLog : IToolLog
    {
        public string Text { get; private set; } = "";

        public string? FilePath => null;

        public void Write(string message) => this.Text += message + Environment.NewLine;
    }
}

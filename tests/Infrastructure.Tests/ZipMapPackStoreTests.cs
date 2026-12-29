using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class ZipMapPackStoreTests : IDisposable
{
    private static readonly InstalledMapPack Pack = new("512-labels", "v1.5.0");

    private readonly string tempRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"TokaZerkMapPack-{Guid.NewGuid():N}"));
    private readonly string customPath;
    private readonly string backupPath;
    private readonly ZipMapPackStore store = new(new FileSystem());

    public ZipMapPackStoreTests()
    {
        this.customPath = Path.Combine(this.tempRoot, "ui", "custom");
        this.backupPath = Path.Combine(this.tempRoot, "ui", "backups", "maps-backup.zip");
        this.CreateMaps("Maps");
    }

    public void Dispose()
    {
        if (Directory.Exists(this.tempRoot))
        {
            Directory.Delete(this.tempRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("Maps")]
    [InlineData("maps")]
    public async Task ApplyReplacesTheWholeMapSetInOneLowercaseFolder(string oldName)
    {
        Directory.Delete(Path.Combine(this.customPath, "Maps"), recursive: true);
        this.CreateMaps(oldName);

        await this.store.ApplyAsync(this.customPath, this.CreatePack("z000.dds", "z001.dds"), Pack, CancellationToken.None);

        var maps = Assert.Single(Directory.GetDirectories(this.customPath));
        Assert.Equal("maps", Path.GetFileName(maps));
        Assert.Equal("pack-z000.dds", this.Read("z000.dds"));
        Assert.Equal("pack-z001.dds", this.Read("z001.dds"));
        Assert.Equal("pack-areas.dat", this.Read("areas.dat"));
        Assert.Equal("pack-regions.dat", this.Read("regions.dat"));
        Assert.False(File.Exists(Path.Combine(maps, "z029_01.dds")));
        Assert.Equal("gitter", this.Read("map_gitter.dds"));
        Assert.Equal("warmap", this.Read(Path.Combine("Warmap", "w.dds")));
        Assert.Equal(Pack, await this.store.ReadInstalledAsync(this.customPath, CancellationToken.None));
    }

    [Fact]
    public async Task ForeignMapsAreBackedUpOnceAndOwnMapsNever()
    {
        await this.store.ApplyAsync(this.customPath, this.CreatePack("z000.dds"), Pack, CancellationToken.None);

        using (var backup = ZipFile.OpenRead(this.backupPath))
        {
            Assert.Contains(backup.Entries, e => e.FullName == "Maps/z029_01.dds");
            Assert.Contains(backup.Entries, e => e.FullName == "Maps/Warmap/w.dds");
        }

        File.Delete(this.backupPath);
        await this.store.ApplyAsync(this.customPath, this.CreatePack("z002.dds"), Pack, CancellationToken.None);

        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(this.backupPath)!));
        Assert.False(File.Exists(Path.Combine(this.customPath, "maps", "z000.dds")));
    }

    [Fact]
    public async Task ExistingBackupIsNotReplaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(this.backupPath)!);
        File.WriteAllText(this.backupPath, "first backup");

        await this.store.ApplyAsync(this.customPath, this.CreatePack("z000.dds"), Pack, CancellationToken.None);

        Assert.Equal("first backup", File.ReadAllText(this.backupPath));
    }

    [Fact]
    public async Task FolderWithoutMapImagesNeedsNoBackup()
    {
        var maps = Path.Combine(this.customPath, "Maps");
        File.Delete(Path.Combine(maps, "z000.dds"));
        File.Delete(Path.Combine(maps, "z029_01.dds"));

        await this.store.ApplyAsync(this.customPath, this.CreatePack("z000.dds"), Pack, CancellationToken.None);

        Assert.False(File.Exists(this.backupPath));
    }

    [Theory]
    [InlineData("../evil.dds")]
    [InlineData("Maps/sub/z001.dds")]
    [InlineData("Maps/tool.exe")]
    [InlineData("Maps/Z000.DDS")]
    [InlineData("other/z001.dds")]
    public async Task ApplyRefusesBadEntryAndChangesNothing(string badEntry)
    {
        var zipPath = this.CreateZip("Maps/z000.dds", "Maps/areas.dat", "Maps/regions.dat", badEntry);

        await this.AssertRefusedAsync(zipPath);

        Assert.False(File.Exists(Path.Combine(this.tempRoot, "ui", "evil.dds")));
    }

    [Fact]
    public async Task ApplyRefusesPackWithoutDataFiles() => await this.AssertRefusedAsync(this.CreateZip("Maps/z000.dds"));

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public async Task PublishedPackWithoutDataFilesGetsThoseOfItsSize(int size)
    {
        var pack = new InstalledMapPack(new MapPack(size, false).Id, "v1.4.0");

        await this.store.ApplyAsync(this.customPath, this.CreateZip("Maps/z000.dds"), pack, CancellationToken.None);

        Assert.StartsWith("; areas.dat", this.Read("areas.dat"), StringComparison.Ordinal);
        Assert.StartsWith("; regions.dat", this.Read("regions.dat"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApplyRefusesPackWithoutImages()=> await this.AssertRefusedAsync(this.CreatePack());

    [Fact]
    public async Task ApplyRefusesTruncatedDownload()
    {
        var zipPath = this.CreatePack("z000.dds");
        var bytes = File.ReadAllBytes(zipPath);
        File.WriteAllBytes(zipPath, bytes[..(bytes.Length / 2)]);

        await this.AssertRefusedAsync(zipPath);
    }

    private async Task AssertRefusedAsync(string zipPath)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => this.store.ApplyAsync(this.customPath, zipPath, Pack, CancellationToken.None));

        Assert.Equal("Maps", Path.GetFileName(Assert.Single(Directory.GetDirectories(this.customPath))));
        Assert.Equal("original", File.ReadAllText(Path.Combine(this.customPath, "Maps", "z000.dds")));
        Assert.Equal("original", File.ReadAllText(Path.Combine(this.customPath, "Maps", "regions.dat")));
        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(this.backupPath)!));
    }

    [Theory]
    [InlineData(256, "small")]
    [InlineData(512, "large")]
    [InlineData(1024, "xlarge")]
    public async Task MapWindowFitsTheMapSize(int size, string expected)
    {
        this.CreateMapWindow("small_maps", "small");
        this.CreateMapWindow("large_maps", "large");
        this.CreateMapWindow("xlarge_maps", "xlarge");
        var target = Path.Combine(this.customPath, "map_window.xml");
        await File.WriteAllTextAsync(target, "old");

        await this.store.ApplyMapWindowAsync(this.customPath, new MapPack(size, true), CancellationToken.None);

        Assert.Equal(expected, await File.ReadAllTextAsync(target));
    }

    [Fact]
    public async Task MapWindowStaysWhenTheUiHasNoOptionForIt()
    {
        var target = Path.Combine(this.customPath, "map_window.xml");
        await File.WriteAllTextAsync(target, "old");

        await this.store.ApplyMapWindowAsync(this.customPath, new MapPack(256, true), CancellationToken.None);

        Assert.Equal("old", await File.ReadAllTextAsync(target));
    }

    private void CreateMapWindow(string folder, string content)
    {
        var path = Path.Combine(this.customPath, "Options", "MapWindow", folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "map_window.xml"), content);
    }

    private void CreateMaps(string folderName)
    {
        var maps = Path.Combine(this.customPath, folderName);
        Directory.CreateDirectory(Path.Combine(maps, "Warmap"));
        foreach (var name in new[] { "z000.dds", "z029_01.dds", "areas.dat", "regions.dat" })
        {
            File.WriteAllText(Path.Combine(maps, name), "original");
        }

        File.WriteAllText(Path.Combine(maps, "map_gitter.dds"), "gitter");
        File.WriteAllText(Path.Combine(maps, "Warmap", "w.dds"), "warmap");
    }

    private string Read(string relativePath) => File.ReadAllText(Path.Combine(this.customPath, "maps", relativePath));

    private string CreatePack(params string[] images) =>
        this.CreateZip([.. images.Select(name => $"Maps/{name}"), "Maps/areas.dat", "Maps/regions.dat"]);

    private string CreateZip(params string[] entries)
    {
        var zipPath = Path.Combine(this.tempRoot, $"{Guid.NewGuid():N}.zip");
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var name in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write($"pack-{Path.GetFileName(name)}");
        }

        return zipPath;
    }
}

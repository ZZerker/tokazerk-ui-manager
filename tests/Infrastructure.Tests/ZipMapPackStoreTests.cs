using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class ZipMapPackStoreTests : IDisposable
{
    private readonly string tempRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"TokaZerkMapPack-{Guid.NewGuid():N}"));
    private readonly string customPath;
    private readonly string mapsPath;
    private readonly ZipMapPackStore store;

    public ZipMapPackStoreTests()
    {
        this.customPath = Path.Combine(this.tempRoot, "ui", "custom");
        this.mapsPath = Path.Combine(this.customPath, "Maps");
        Directory.CreateDirectory(Path.Combine(this.mapsPath, "Warmap"));
        File.WriteAllText(Path.Combine(this.mapsPath, "z000.dds"), "original-z000");
        File.WriteAllText(Path.Combine(this.mapsPath, "areas.dat"), "areas");
        File.WriteAllText(Path.Combine(this.mapsPath, "map_gitter.dds"), "gitter");
        File.WriteAllText(Path.Combine(this.mapsPath, "regions.dat"), "regions");
        File.WriteAllText(Path.Combine(this.mapsPath, "Warmap", "w.dds"), "warmap");

        var fileSystem = new FileSystem();
        this.store = new ZipMapPackStore(fileSystem, new FolderBackupStore(fileSystem));
    }

    public void Dispose()
    {
        if (Directory.Exists(this.tempRoot))
        {
            Directory.Delete(this.tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApplyOverwritesPackFilesAndKeepsEverythingElse()
    {
        var zipPath = this.CreateZip(("Maps/z000.dds", "pack-z000"), ("Maps/z001.dds", "pack-z001"));

        await this.store.ApplyAsync(this.customPath, zipPath, CancellationToken.None);

        Assert.Equal("pack-z000", File.ReadAllText(Path.Combine(this.mapsPath, "z000.dds")));
        Assert.Equal("pack-z001", File.ReadAllText(Path.Combine(this.mapsPath, "z001.dds")));
        Assert.Equal("areas", File.ReadAllText(Path.Combine(this.mapsPath, "areas.dat")));
        Assert.Equal("gitter", File.ReadAllText(Path.Combine(this.mapsPath, "map_gitter.dds")));
        Assert.Equal("regions", File.ReadAllText(Path.Combine(this.mapsPath, "regions.dat")));
        Assert.Equal("warmap", File.ReadAllText(Path.Combine(this.mapsPath, "Warmap", "w.dds")));
    }

    [Theory]
    [InlineData("../evil.dds")]
    [InlineData("Maps/sub/x.dds")]
    [InlineData("Maps/regions.dat")]
    [InlineData("other/z000.dds")]
    public async Task ApplyRefusesBadEntryAndChangesNothing(string badEntry)
    {
        var zipPath = this.CreateZip(("Maps/z000.dds", "pack-z000"), (badEntry, "bad"));

        await Assert.ThrowsAsync<InvalidDataException>(() => this.store.ApplyAsync(this.customPath, zipPath, CancellationToken.None));

        Assert.Equal("original-z000", File.ReadAllText(Path.Combine(this.mapsPath, "z000.dds")));
        Assert.Equal("regions", File.ReadAllText(Path.Combine(this.mapsPath, "regions.dat")));
        Assert.False(File.Exists(Path.Combine(this.tempRoot, "ui", "evil.dds")));
        Assert.False(File.Exists(Path.Combine(this.mapsPath, "x.dds")));
    }

    [Fact]
    public async Task ApplyRefusesZipWithoutFiles()
    {
        var zipPath = this.CreateZip();

        await Assert.ThrowsAsync<InvalidDataException>(() => this.store.ApplyAsync(this.customPath, zipPath, CancellationToken.None));
    }

    [Fact]
    public async Task RestoreDefaultAfterApplyBringsBackOriginalFile()
    {
        var zipPath = this.CreateZip(("Maps/z000.dds", "pack-z000"));
        await this.store.ApplyAsync(this.customPath, zipPath, CancellationToken.None);

        var restored = await this.store.RestoreDefaultAsync(this.customPath, CancellationToken.None);

        Assert.True(restored);
        Assert.Equal("original-z000", File.ReadAllText(Path.Combine(this.mapsPath, "z000.dds")));
        Assert.Equal("warmap", File.ReadAllText(Path.Combine(this.mapsPath, "Warmap", "w.dds")));
    }

    private string CreateZip(params (string Name, string Content)[] entries)
    {
        var zipPath = Path.Combine(this.tempRoot, $"{Guid.NewGuid():N}.zip");
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            var entry = archive.CreateEntry(name);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(content);
        }

        return zipPath;
    }
}

using System.IO.Abstractions;
using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class ZipWarMapStoreTests : IDisposable
{
    private static readonly InstalledWarMaps WarMaps = new("labels", "v1.5.0");

    private readonly string tempRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"TokaZerkWarMaps-{Guid.NewGuid():N}"));
    private readonly string customPath;
    private readonly ZipWarMapStore store = new(new FileSystem());

    public ZipWarMapStoreTests()
    {
        this.customPath = Path.Combine(this.tempRoot, "ui", "custom");
        Directory.CreateDirectory(Path.Combine(this.customPath, "warmap", "alb"));
        File.WriteAllText(this.WarMapPath("alb/albmap.tga"), "original");
        File.WriteAllText(this.WarMapPath("alb/other.tga"), "original");
    }

    public void Dispose() => Directory.Delete(this.tempRoot, recursive: true);

    [Fact]
    public async Task ApplyReplacesWarMapsAndRemembersTheSet()
    {
        Assert.Null(await this.store.ReadInstalledAsync(this.customPath, CancellationToken.None));

        await this.store.ApplyAsync(this.customPath, this.CreateZip("warmap/alb/albmap.tga", "warmap/agramon/z163.dds"), WarMaps, CancellationToken.None);

        Assert.Equal("new", File.ReadAllText(this.WarMapPath("alb/albmap.tga")));
        Assert.Equal("new", File.ReadAllText(this.WarMapPath("agramon/z163.dds")));
        Assert.Equal("original", File.ReadAllText(this.WarMapPath("alb/other.tga")));
        Assert.Equal(WarMaps, await this.store.ReadInstalledAsync(this.customPath, CancellationToken.None));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(this.tempRoot, "ui", "backups")));
    }

    [Theory]
    [InlineData("../evil.tga")]
    [InlineData("warmap/../evil.tga")]
    [InlineData("warmap/alb/tool.exe")]
    [InlineData("maps/z000.dds")]
    public async Task ApplyRefusesUnexpectedFilesAndChangesNothing(string badEntry)
    {
        var zipPath = this.CreateZip("warmap/alb/albmap.tga", badEntry);

        await Assert.ThrowsAsync<InvalidDataException>(() => this.store.ApplyAsync(this.customPath, zipPath, WarMaps, CancellationToken.None));

        Assert.Equal("original", File.ReadAllText(this.WarMapPath("alb/albmap.tga")));
        Assert.Null(await this.store.ReadInstalledAsync(this.customPath, CancellationToken.None));
    }

    private string WarMapPath(string relativePath) => Path.Combine(this.customPath, "warmap", relativePath);

    private string CreateZip(params string[] entries)
    {
        var zipPath = Path.Combine(this.tempRoot, "warmaps.zip");
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var name in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write("new");
        }

        return zipPath;
    }
}

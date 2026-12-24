using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public sealed class ZipUiArchiveStoreTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"TokaZerkUIConfig-{Guid.NewGuid():N}");
    private readonly string customPath;
    private readonly string backupsPath;
    private readonly ZipUiArchiveStore store;

    public ZipUiArchiveStoreTests()
    {
        this.customPath = Path.Combine(this.root, "ui", "custom");
        this.backupsPath = Path.Combine(this.root, "ui", "backups");
        Directory.CreateDirectory(this.customPath);
        var fileSystem = new FileSystem();
        this.store = new ZipUiArchiveStore(fileSystem, new TokazerkJsonReader(fileSystem));
    }

    public void Dispose() => Directory.Delete(this.root, recursive: true);

    [Fact]
    public async Task BackupsNeverOverwriteEachOther()
    {
        File.WriteAllText(Path.Combine(this.customPath, "tokazerk.json"), """{"name":"TokaZerkUI","version":"1.0.12","built":"2026-09-15"}""");
        File.WriteAllText(Path.Combine(this.customPath, "assets.xml"), "assets");
        Directory.CreateDirectory(Path.Combine(this.backupsPath, "custom-tokazerk-1.0.12.zip"));

        var first = await this.store.ArchiveAsync(this.customPath, CancellationToken.None);
        var second = await this.store.ArchiveAsync(this.customPath, CancellationToken.None);

        Assert.Equal("custom-tokazerk-1.0.12-2.zip", Path.GetFileName(first));
        Assert.Equal("custom-tokazerk-1.0.12-3.zip", Path.GetFileName(second));
    }

    [Fact]
    public async Task LinksAreRefused()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile("ui/custom/link", new MockFileData("target") { Attributes = FileAttributes.ReparsePoint });
        var mockStore = new ZipUiArchiveStore(fileSystem, new TokazerkJsonReader(fileSystem));

        var exception = await Assert.ThrowsAsync<InstallProblemException>(() => mockStore.ArchiveAsync("ui/custom", CancellationToken.None));

        Assert.Equal(InstallProblemCode.LinkedFolder, exception.Problem.Code);
    }

    [Theory]
    [InlineData("tokazerk.json")]
    [InlineData("custom/../../evil.txt")]
    public async Task ReleaseWithEntryOutsideCustomIsRefused(string entry)
    {
        var zipPath = Path.Combine(this.root, "release.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry(entry).Open().Dispose();
        }

        var staging = this.store.CreateStagingPath(this.customPath);

        await Assert.ThrowsAsync<InvalidDataException>(() => this.store.ExtractReleaseAsync(zipPath, staging, CancellationToken.None));
        Assert.Empty(Directory.GetFiles(this.backupsPath, "evil.txt", SearchOption.AllDirectories));
    }

    [Fact]
    public void OldLeftoversAreRemovedButNothingElse()
    {
        Directory.CreateDirectory(this.backupsPath);
        var abandoned = Path.Combine(this.backupsPath, ".download-1.zip");
        var running = Path.Combine(this.backupsPath, ".download-2.zip");
        var backup = Path.Combine(this.backupsPath, "custom-other-20260101-1200.zip");
        foreach (var path in new[] { abandoned, running, backup })
        {
            File.WriteAllText(path, "");
        }

        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow.AddDays(-1));
        File.SetLastWriteTimeUtc(backup, DateTime.UtcNow.AddDays(-1));

        this.store.CreateStagingPath(this.customPath);

        Assert.False(File.Exists(abandoned));
        Assert.True(File.Exists(running));
        Assert.True(File.Exists(backup));
    }
}

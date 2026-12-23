using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class GitHubMapPreviewSourceTests
{
    [Fact]
    public async Task ReturnsPngPerPackIdAndDownloadsOnlyOnce()
    {
        var releaseSource = new StubReleaseSource(CreatePreviewZip("512-labels", "256-nolabels"));
        var source = new GitHubMapPreviewSource(releaseSource);

        var first = await source.LoadAsync(ServerKind.Eden, CancellationToken.None);
        var second = await source.LoadAsync(ServerKind.Eden, CancellationToken.None);

        Assert.Equal(["256-nolabels", "512-labels"], first.Keys.Order().ToArray());
        Assert.All(first.Values, png => Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]));
        Assert.Same(first, second);
        Assert.Equal(1, releaseSource.DownloadCount);
        Assert.True(releaseSource.LastFilter!("daoc-ui-maps-previews.zip"));
    }

    [Fact]
    public async Task CachesPerServerAndAsksForThatServersPreviews()
    {
        var releaseSource = new StubReleaseSource(CreatePreviewZip("512-nolabels"));
        var source = new GitHubMapPreviewSource(releaseSource);

        var eden = await source.LoadAsync(ServerKind.Eden, CancellationToken.None);
        var blackthorn = await source.LoadAsync(ServerKind.Blackthorn, CancellationToken.None);

        Assert.NotSame(eden, blackthorn);
        Assert.Equal(2, releaseSource.DownloadCount);
        Assert.True(releaseSource.LastFilter!("blackthorn-ui-maps-previews.zip"));
        Assert.False(releaseSource.LastFilter!("daoc-ui-maps-previews.zip"));
    }

    [Fact]
    public async Task NoReleaseReturnsEmptyAndIsNotCached()
    {
        var releaseSource = new StubReleaseSource(null) { HasRelease = false };
        var source = new GitHubMapPreviewSource(releaseSource);

        var result = await source.LoadAsync(ServerKind.Eden, CancellationToken.None);

        Assert.Empty(result);
        Assert.Equal(0, releaseSource.DownloadCount);
    }

    private static byte[] CreatePreviewZip(params string[] ids)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var id in ids)
            {
                var entry = archive.CreateEntry(id + ".dds");
                using var stream = entry.Open();
                stream.Write(CreateUncompressedDds());
            }
        }

        return memory.ToArray();
    }

    private static byte[] CreateUncompressedDds()
    {
        var bytes = new byte[132];
        BitConverter.GetBytes(0x20534444u).CopyTo(bytes, 0);
        BitConverter.GetBytes(1u).CopyTo(bytes, 12);
        BitConverter.GetBytes(1u).CopyTo(bytes, 16);
        BitConverter.GetBytes(32u).CopyTo(bytes, 88);
        bytes[128] = 10;
        bytes[129] = 20;
        bytes[130] = 30;
        bytes[131] = 255;
        return bytes;
    }

    private sealed class StubReleaseSource(byte[]? zipBytes) : IReleaseSource
    {
        public bool HasRelease { get; init; } = true;

        public int DownloadCount { get; private set; }

        public Func<string, bool>? LastFilter { get; private set; }

        public Task<ReleaseInfo?> GetLatestAsync(string owner, string repo, bool includePreReleases, Func<string, bool> assetFilter, CancellationToken ct) =>
            throw new InvalidOperationException("Previews must not use /releases/latest");

        public Task<ReleaseInfo?> GetNewestWithAssetAsync(string owner, string repo, Func<string, bool> assetFilter, CancellationToken ct)
        {
            Assert.Equal(ReleaseRepositories.MAPS_OWNER, owner);
            Assert.Equal(ReleaseRepositories.MAPS_REPO, repo);
            this.LastFilter = assetFilter;
            var release = this.HasRelease
                ? new ReleaseInfo(new SemVer(1, 0, 0), "v1.0.0", "previews.zip", "https://example.test/previews.zip", string.Empty)
                : null;
            return Task.FromResult(release);
        }

        public async Task DownloadAsync(string url, string destinationFile, IProgress<double>? progress, CancellationToken ct)
        {
            this.DownloadCount++;
            await File.WriteAllBytesAsync(destinationFile, zipBytes!, ct);
        }
    }
}

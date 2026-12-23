using System.IO.Abstractions.TestingHelpers;
using System.Net;
using System.Text;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class GitHubReleaseSourceTests
{
    private const string ReleaseJson = """
        {
          "tag_name": "v1.0.12",
          "body": "notes",
          "assets": [
            { "name": "TokaZerkUI-v1.0.12.zip", "browser_download_url": "https://example.com/TokaZerkUI-v1.0.12.zip" },
            { "name": "TokaZerkUIManager-win-x64.exe", "browser_download_url": "https://example.com/TokaZerkUIManager-win-x64.exe" },
            { "name": "TokaZerkUIManager-linux-x64", "browser_download_url": "https://example.com/TokaZerkUIManager-linux-x64" }
          ]
        }
        """;

    private const string ReleaseListJson = """
        [
          {
            "tag_name": "v1.0.12-beta.2",
            "body": "beta notes",
            "prerelease": true,
            "draft": false,
            "assets": [
              { "name": "TokaZerkUI-v1.0.12-beta.2.zip", "browser_download_url": "https://example.com/TokaZerkUI-v1.0.12-beta.2.zip" }
            ]
          },
          {
            "tag_name": "v1.0.11",
            "body": "stable notes",
            "prerelease": false,
            "draft": false,
            "assets": [
              { "name": "TokaZerkUI-v1.0.11.zip", "browser_download_url": "https://example.com/TokaZerkUI-v1.0.11.zip" }
            ]
          },
          {
            "tag_name": "v1.0.13",
            "body": "draft notes",
            "prerelease": false,
            "draft": true,
            "assets": [
              { "name": "TokaZerkUI-v1.0.13.zip", "browser_download_url": "https://example.com/TokaZerkUI-v1.0.13.zip" }
            ]
          },
          {
            "tag_name": "v0.9.0-rc1",
            "body": "unparsable notes",
            "prerelease": true,
            "draft": false,
            "assets": [
              { "name": "TokaZerkUI-v0.9.0-rc1.zip", "browser_download_url": "https://example.com/TokaZerkUI-v0.9.0-rc1.zip" }
            ]
          }
        ]
        """;

    private const string MAPS_LIST_JSON = """
        [
          {
            "tag_name": "v1.3.0-blackthorn", "prerelease": false, "draft": false,
            "assets": [ { "name": "blackthorn-ui-maps-512-nolabels.zip", "browser_download_url": "https://example.com/bt-130.zip" } ]
          },
          {
            "tag_name": "v1.3.0", "prerelease": false, "draft": false,
            "assets": [ { "name": "daoc-ui-maps-512-nolabels.zip", "browser_download_url": "https://example.com/eden-130.zip" } ]
          },
          {
            "tag_name": "v1.4.0", "prerelease": true, "draft": false,
            "assets": [ { "name": "daoc-ui-maps-512-nolabels.zip", "browser_download_url": "https://example.com/eden-140-pre.zip" } ]
          },
          {
            "tag_name": "v1.1.0", "prerelease": false, "draft": false,
            "assets": [
              { "name": "daoc-ui-maps-512-nolabels.zip", "browser_download_url": "https://example.com/eden-110.zip" },
              { "name": "daoc-ui-maps-previews.zip", "browser_download_url": "https://example.com/previews-110.zip" }
            ]
          }
        ]
        """;

    [Theory]
    [InlineData("daoc-ui-maps-512-nolabels.zip", "v1.3.0", "https://example.com/eden-130.zip")]
    [InlineData("blackthorn-ui-maps-512-nolabels.zip", "v1.3.0-blackthorn", "https://example.com/bt-130.zip")]
    [InlineData("daoc-ui-maps-previews.zip", "v1.1.0", "https://example.com/previews-110.zip")]
    public async Task GetNewestWithAssetAsyncPicksNewestStableReleaseHoldingTheAsset(string asset, string expectedTag, string expectedUrl)
    {
        var handler = new StubHandler(HttpStatusCode.OK, MAPS_LIST_JSON);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetNewestWithAssetAsync("ZZerker", "daoc-ui-maps", n => n == asset, CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal(expectedTag, release!.Tag);
        Assert.Equal(expectedUrl, release.AssetUrl);
        Assert.Equal("https://api.github.com/repos/ZZerker/daoc-ui-maps/releases?per_page=20", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetNewestWithAssetAsyncReadsVersionBehindClientSuffix()
    {
        var handler = new StubHandler(HttpStatusCode.OK, MAPS_LIST_JSON);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetNewestWithAssetAsync("ZZerker", "daoc-ui-maps", n => n.StartsWith("blackthorn-"), CancellationToken.None);

        Assert.Equal(new TokaZerkUIConfig.Domain.SemVer(1, 3, 0), release!.Version);
    }

    [Fact]
    public async Task GetNewestWithAssetAsyncReturnsNullWhenNoReleaseHoldsTheAsset()
    {
        var handler = new StubHandler(HttpStatusCode.OK, MAPS_LIST_JSON);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetNewestWithAssetAsync("ZZerker", "daoc-ui-maps", n => n == "blackthorn-ui-maps-previews.zip", CancellationToken.None);

        Assert.Null(release);
    }

    [Fact]
    public async Task GetLatestAsyncParsesReleaseJsonAndPicksMatchingAsset()
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReleaseJson);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", false, n => n.EndsWith(".zip"), CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal(new TokaZerkUIConfig.Domain.SemVer(1, 0, 12), release!.Version);
        Assert.Equal("v1.0.12", release.Tag);
        Assert.Equal("TokaZerkUI-v1.0.12.zip", release.AssetName);
        Assert.Equal("https://example.com/TokaZerkUI-v1.0.12.zip", release.AssetUrl);
        Assert.Equal("notes", release.Notes);
        Assert.NotNull(handler.LastRequest);
        Assert.Equal("https://api.github.com/repos/tokajer/TokaZerkUI/releases/latest", handler.LastRequest!.RequestUri!.ToString());
        Assert.True(handler.LastRequest.Headers.UserAgent.Count > 0);
        Assert.Equal("TokaZerkUIManager", handler.LastRequest!.Headers.UserAgent.Single().Product!.Name);
    }

    [Fact]
    public async Task GetLatestAsyncPicksAssetMatchingRidFilter()
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReleaseJson);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", false, n => n.Contains("linux-x64"), CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal("TokaZerkUIManager-linux-x64", release!.AssetName);
        Assert.Equal("https://example.com/TokaZerkUIManager-linux-x64", release.AssetUrl);
    }

    [Fact]
    public async Task GetLatestAsyncReturnsNullWhenNoAssetMatchesFilter()
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReleaseJson);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", false, n => n.EndsWith(".dmg"), CancellationToken.None);

        Assert.Null(release);
    }

    [Fact]
    public async Task GetLatestAsyncReturnsNullOn404()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound, "");
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", false, _ => true, CancellationToken.None);

        Assert.Null(release);
    }

    [Fact]
    public async Task GetLatestAsyncBetaPathReturnsHighestParsableVersionWithMatchingAsset()
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReleaseListJson);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", true, n => n.EndsWith(".zip"), CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal(new TokaZerkUIConfig.Domain.SemVer(1, 0, 12, 0, 2), release!.Version);
        Assert.Equal("TokaZerkUI-v1.0.12-beta.2.zip", release.AssetName);
        Assert.NotNull(handler.LastRequest);
        Assert.Equal("https://api.github.com/repos/tokajer/TokaZerkUI/releases?per_page=20", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetLatestAsyncBetaPathAppliesAssetFilterPerRelease()
    {
        var handler = new StubHandler(HttpStatusCode.OK, ReleaseListJson);
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", true, n => n.Contains("1.0.11"), CancellationToken.None);

        Assert.NotNull(release);
        Assert.Equal(new TokaZerkUIConfig.Domain.SemVer(1, 0, 11), release!.Version);
        Assert.Equal("TokaZerkUI-v1.0.11.zip", release.AssetName);
    }

    [Fact]
    public async Task GetLatestAsyncBetaPathReturnsNullOn404()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound, "");
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        var release = await source.GetLatestAsync("tokajer", "TokaZerkUI", true, _ => true, CancellationToken.None);

        Assert.Null(release);
    }

    [Fact]
    public async Task GetLatestAsyncThrowsOnServerError()
    {
        var handler = new StubHandler(HttpStatusCode.InternalServerError, "boom");
        var source = new GitHubReleaseSource(new HttpClient(handler), new MockFileSystem());

        await Assert.ThrowsAsync<HttpRequestException>(() => source.GetLatestAsync("tokajer", "TokaZerkUI", false, n => true, CancellationToken.None));
    }

    [Fact]
    public async Task DownloadAsyncWritesBytesAndReportsCompletion()
    {
        var bytes = Encoding.UTF8.GetBytes("payload-contents");
        var handler = new StubHandler(HttpStatusCode.OK, bytes);
        var fileSystem = new MockFileSystem();
        var destination = fileSystem.Path.Combine("downloads", "nested", "file.zip");
        var source = new GitHubReleaseSource(new HttpClient(handler), fileSystem);
        var reports = new List<double>();
        var progress = new SyncProgress(reports.Add);

        await source.DownloadAsync("https://example.com/file.zip", destination, progress, CancellationToken.None);

        Assert.True(fileSystem.File.Exists(destination));
        Assert.Equal(bytes, fileSystem.File.ReadAllBytes(destination));
        Assert.Equal(1.0, reports[^1]);
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode statusCode;
        private readonly byte[] content;

        public StubHandler(HttpStatusCode statusCode, string content)
            : this(statusCode, Encoding.UTF8.GetBytes(content))
        {
        }

        public StubHandler(HttpStatusCode statusCode, byte[] content)
        {
            this.statusCode = statusCode;
            this.content = content;
        }

        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.LastRequest = request;
            var response = new HttpResponseMessage(this.statusCode)
            {
                Content = new ByteArrayContent(this.content),
            };
            return Task.FromResult(response);
        }
    }
}

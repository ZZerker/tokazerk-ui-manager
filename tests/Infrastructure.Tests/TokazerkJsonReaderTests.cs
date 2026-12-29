using System.IO.Abstractions.TestingHelpers;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class TokazerkJsonReaderTests
{
    private const string VALID_MARKER = """{"name":"TokaZerkUI","version":"1.0.12","built":"2026-09-15"}""";

    private readonly MockFileSystem fileSystem = new();

    private Task<InstalledUi> ReadAsync() => new TokazerkJsonReader(this.fileSystem).ReadAsync("ui/custom", CancellationToken.None);

    private void Add(string path, string content) => this.fileSystem.AddFile($"ui/{path}", new MockFileData(content));

    [Theory]
    [InlineData(VALID_MARKER, "1.0.12")]
    [InlineData("""{"name":"TokaZerkUI","version":"1.0.12-beta.1","built":"2026-09-15"}""", "1.0.12-beta.1")]
    public async Task ValidMarkerIsTokaZerk(string marker, string version)
    {
        this.Add("custom/tokazerk.json", marker);
        this.Add("custom/assets.xml", "assets");

        var installed = await this.ReadAsync();

        Assert.Equal(InstalledUiKind.TokaZerk, installed.Kind);
        Assert.Equal(version, installed.Version.ToString());
    }

    [Theory]
    [InlineData("{ invalid")]
    [InlineData("[]")]
    [InlineData("""{"name":"TokaZerkUI","version":"1.0.12"}""")]
    [InlineData("""{"name":"TokaZerkUI","version":"1.0.12","built":"2026-02-30"}""")]
    [InlineData("""{"name":"TokaZerkUI","version":"1.0.12-preview","built":"2026-09-15"}""")]
    public async Task UnreadableMarkerIsDamaged(string marker)
    {
        this.Add("custom/tokazerk.json", marker);
        this.Add("custom/assets.xml", "assets");

        Assert.Equal(InstalledUiKind.DamagedTokaZerk, (await this.ReadAsync()).Kind);
    }

    [Fact]
    public async Task MissingAssetsIsDamaged()
    {
        this.Add("custom/tokazerk.json", VALID_MARKER);

        Assert.Equal(InstalledUiKind.DamagedTokaZerk, (await this.ReadAsync()).Kind);
    }

    [Fact]
    public async Task FourKPackageIsRecognised()
    {
        this.Add("custom/tokazerk.json", VALID_MARKER);
        this.Add("custom/assets.xml", "assets");
        Assert.Equal(UiSize.Normal, (await this.ReadAsync()).Size);

        this.Add("custom/assets/1x/tokazerk_frames.tga", "frames");

        Assert.Equal(UiSize.FourK, (await this.ReadAsync()).Size);
    }

    [Fact]
    public async Task MarkerOfAnotherUiIsOther()
    {
        this.Add("custom/tokazerk.json", """{"name":"AnotherUI","version":"1.0.12"}""");

        Assert.Equal(InstalledUiKind.Other, (await this.ReadAsync()).Kind);
    }

    [Fact]
    public async Task OldVersionInfoIsLegacyTokaZerk()
    {
        this.Add("custom/versioninfo.txt", "Tokajer's and Zerkers DAOC UI Eden 1.0.11\r\n\r\nWelcome 3.5");
        this.Add("custom/assets.xml", "assets");

        Assert.Equal(new InstalledUi(InstalledUiKind.LegacyTokaZerk, new SemVer(1, 0, 11)), await this.ReadAsync());
    }

    [Fact]
    public async Task CopyOfTheGameUiIsGameDefaultUntilOneFileDiffers()
    {
        this.Add("atlantis/uimain.xml", "main");
        this.Add("isles/assets.xml", "assets");
        this.Add("custom/uimain.xml", "main");
        this.Add("custom/assets.xml", "assets");

        Assert.Equal(InstalledUiKind.GameDefault, (await this.ReadAsync()).Kind);

        this.Add("custom/own.xml", "own");

        Assert.Equal(InstalledUiKind.Other, (await this.ReadAsync()).Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingOrEmptyFolderIsNone(bool exists)
    {
        if (exists)
        {
            this.fileSystem.AddDirectory("ui/custom");
        }

        Assert.Equal(new InstalledUi(InstalledUiKind.None, null), await this.ReadAsync());
    }
}

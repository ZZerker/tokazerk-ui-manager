using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class ReleaseRepositoriesTests
{
    [Fact]
    public void ToolRepositoryUsesZerkerOwner()
    {
        Assert.Equal("ZZerker", ReleaseRepositories.TOOL_OWNER);
        Assert.Equal("tokazerk-ui-manager", ReleaseRepositories.TOOL_REPO);
    }

    [Fact]
    public void MapsRepositoryConstants()
    {
        Assert.Equal("ZZerker", ReleaseRepositories.MAPS_OWNER);
        Assert.Equal("daoc-ui-maps", ReleaseRepositories.MAPS_REPO);
    }

    [Fact]
    public void IsMapPackAsset_MatchesOwnAssetName()
    {
        Assert.True(ReleaseRepositories.IsMapPackAsset("daoc-ui-maps-256-nolabels.zip", new MapPack(256, false), ServerKind.Eden));
    }

    [Fact]
    public void IsMapPackAsset_IgnoresCase()
    {
        Assert.True(ReleaseRepositories.IsMapPackAsset("DAOC-UI-MAPS-512-labels.ZIP", MapPack.Default, ServerKind.Eden));
    }

    [Fact]
    public void IsMapPackAsset_RejectsOtherPack()
    {
        Assert.False(ReleaseRepositories.IsMapPackAsset("daoc-ui-maps-512-nolabels.zip", MapPack.Default, ServerKind.Eden));
        Assert.False(ReleaseRepositories.IsMapPackAsset("daoc-ui-maps-256-labels.zip", MapPack.Default, ServerKind.Eden));
    }

    [Fact]
    public void IsMapPackAsset_RejectsUiAsset()
    {
        Assert.False(ReleaseRepositories.IsMapPackAsset("TokaZerkUI-v1.0.12.zip", MapPack.Default, ServerKind.Eden));
    }

    [Fact]
    public void BlackthornUsesItsOwnMapsWithoutLabels()
    {
        var pack = new MapPack(512, true).For(ServerKind.Blackthorn);
        Assert.True(ReleaseRepositories.IsMapPackAsset("blackthorn-ui-maps-512-nolabels.zip", pack, ServerKind.Blackthorn));
        Assert.False(ReleaseRepositories.IsMapPackAsset("daoc-ui-maps-512-nolabels.zip", pack, ServerKind.Blackthorn));
        Assert.False(ReleaseRepositories.IsMapPreviewsAsset("daoc-ui-maps-previews.zip", ServerKind.Blackthorn));
        Assert.Equal(MapPack.Default, MapPack.Default.For(ServerKind.Eden));
    }

    [Fact]
    public void IsToolAsset_MatchesWinX64ExeName()
    {
        Assert.True(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-win-x64.exe", "win-x64"));
    }

    [Fact]
    public void IsToolAsset_MatchesLinuxX64Name()
    {
        Assert.True(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64", "linux-x64"));
    }

    [Fact]
    public void IsToolAsset_KeepsTheAppImageAndTheLinuxBinaryApart()
    {
        Assert.True(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64.AppImage", "linux-x64-appimage"));
        Assert.False(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64", "linux-x64-appimage"));
        Assert.False(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64.AppImage", "linux-x64"));
    }

    [Fact]
    public void IsToolAsset_DoesNotMatchLinuxX64MuslAgainstLinuxX64()
    {
        Assert.False(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64-musl", "linux-x64"));
    }

    [Fact]
    public void IsToolAsset_DoesNotMatchLinuxX64Exe()
    {
        Assert.False(ReleaseRepositories.IsToolAsset("TokaZerkUIManager-linux-x64.exe", "linux-x64"));
    }

    [Fact]
    public void IsUiAsset_AcceptsOnlyTheZipWithoutMaps()
    {
        Assert.True(ReleaseRepositories.IsUiAsset("TokaZerkUI-nomaps-v2.0.0-beta.4.zip", UiSize.Normal));
        Assert.False(ReleaseRepositories.IsUiAsset("TokaZerkUI-v2.0.0-beta.4.zip", UiSize.Normal));
        Assert.True(ReleaseRepositories.IsUiAsset("TokaZerkUI-4K-nomaps-v2.1.0-beta.2.zip", UiSize.FourK));
        Assert.False(ReleaseRepositories.IsUiAsset("TokaZerkUI-4K-v2.1.0-beta.2.zip", UiSize.FourK));
    }

    [Fact]
    public void IsUiAsset_KeepsTheSizesApart()
    {
        Assert.False(ReleaseRepositories.IsUiAsset("TokaZerkUI-4K-nomaps-v2.1.0.zip", UiSize.Normal));
        Assert.False(ReleaseRepositories.IsUiAsset("TokaZerkUI-nomaps-v2.1.0.zip", UiSize.FourK));
    }

    [Fact]
    public void IsUiAsset_RejectsToolExe()
    {
        Assert.False(ReleaseRepositories.IsUiAsset("TokaZerkUIManager-win-x64.exe", UiSize.Normal));
    }
}

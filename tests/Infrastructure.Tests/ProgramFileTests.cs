using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class ProgramFileTests
{
    private const string APP_IMAGE = "/home/user/TokaZerkUIManager-linux-x64.AppImage";

    [Fact]
    public void FindReturnsTheAppImageWhenRunningFromItsMount()
    {
        Assert.Equal(APP_IMAGE, ProgramFile.Find("/tmp/.mount_abc/usr/bin/TokaZerkUIManager", "/tmp/.mount_abc", APP_IMAGE));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("/tmp/.mount_other", "/home/user/Other.AppImage")]
    [InlineData("/opt/tok", "/home/user/Other.AppImage")]
    public void FindReturnsTheExecutableOutsideOfItsOwnAppImage(string? appDir, string? appImage)
    {
        Assert.Equal("/opt/toka/TokaZerkUIManager", ProgramFile.Find("/opt/toka/TokaZerkUIManager", appDir, appImage));
    }
}

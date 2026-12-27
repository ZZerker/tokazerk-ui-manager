using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class PreviewWindowsTests
{
    [Fact]
    public void For_EveryOption_NamesAWindow()
    {
        Assert.All(Enum.GetValues<VariantKind>(), kind => Assert.NotEmpty(PreviewWindows.For(kind)));
    }
}

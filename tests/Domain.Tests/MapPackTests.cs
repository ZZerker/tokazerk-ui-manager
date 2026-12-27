using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class MapPackTests
{
    [Fact]
    public void IdAndTryParse_RoundTripForEverySizeAndLabelCombination()
    {
        foreach (var size in MapPackTable.Sizes)
        {
            foreach (var labels in new[] { true, false })
            {
                var pack = new MapPack(size, labels);

                Assert.True(MapPack.TryParse(pack.Id, out var parsed));
                Assert.Equal(pack, parsed);
            }
        }
    }

    [Theory]
    [InlineData(256, true, "256-labels")]
    [InlineData(256, false, "256-nolabels")]
    [InlineData(512, true, "512-labels")]
    [InlineData(512, false, "512-nolabels")]
    public void Id_UsesSizeAndLabelSuffix(int size, bool labels, string expected)
    {
        Assert.Equal(expected, new MapPack(size, labels).Id);
    }

    [Fact]
    public void AssetName_IncludesIdAndZipExtension()
    {
        Assert.Equal("daoc-ui-maps-256-nolabels.zip", new MapPack(256, false).AssetName(ServerKind.Eden));
    }

    [Theory]
    [InlineData(ServerKind.Eden, "daoc-ui-maps-512-nolabels.zip")]
    [InlineData(ServerKind.Unknown, "daoc-ui-maps-512-nolabels.zip")]
    [InlineData(ServerKind.Blackthorn, "blackthorn-ui-maps-512-nolabels.zip")]
    public void AssetName_UsesServerPrefix(ServerKind server, string expected)
    {
        Assert.Equal(expected, new MapPack(512, false).AssetName(server));
    }

    [Fact]
    public void Default_Is512WithLabels()
    {
        Assert.Equal(512, MapPack.Default.Size);
        Assert.True(MapPack.Default.Labels);
        Assert.Equal(MapPack.DEFAULT_ID, MapPack.Default.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("768-labels")]
    [InlineData("0256-labels")]
    [InlineData("+256-labels")]
    [InlineData(" 256-labels")]
    [InlineData("256-labels ")]
    [InlineData("256-label")]
    [InlineData("256-Labels")]
    [InlineData("256-NoLabels")]
    [InlineData("256")]
    [InlineData("256-labels-x")]
    [InlineData("default")]
    public void TryParse_RejectsInvalidIds(string? id)
    {
        Assert.False(MapPack.TryParse(id, out var pack));
        Assert.Equal(default, pack);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("large")]
    public void FromSetting_MapsLegacyDefaultAndLargeToDefaultPack(string id)
    {
        Assert.Equal(MapPack.Default, MapPack.FromSetting(id));
    }

    [Fact]
    public void FromSetting_MapsLegacySmallTo256WithLabels()
    {
        Assert.Equal(new MapPack(256, true), MapPack.FromSetting("small"));
    }

    [Fact]
    public void FromSetting_ReturnsPackForValidId()
    {
        Assert.Equal(new MapPack(256, false), MapPack.FromSetting("256-nolabels"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("huge")]
    [InlineData("768-labels")]
    public void FromSetting_FallsBackToDefaultForNullOrUnknown(string? id)
    {
        Assert.Equal(MapPack.Default, MapPack.FromSetting(id));
    }
}

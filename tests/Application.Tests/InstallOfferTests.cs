using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class InstallOfferTests
{
    [Fact]
    public void EveryStateHasAButtonTextWithAndWithoutAKnownRelease()
    {
        foreach (var kind in Enum.GetValues<InstalledUiKind>())
        {
            foreach (SemVer? available in new SemVer?[] { null, new SemVer(2, 0, 0) })
            {
                var offer = InstallOffer.For(new InstalledUi(kind, null), available, UiSize.Normal);

                Assert.False(string.IsNullOrWhiteSpace(offer.ButtonText));
                Assert.False(string.IsNullOrWhiteSpace(offer.InstalledText));
                Assert.False(string.IsNullOrWhiteSpace(offer.Explanation));
            }
        }
    }

    [Theory]
    [InlineData("1.9.0", "Update to 2.0.0")]
    [InlineData("2.0.0-beta.7", "Update to 2.0.0")]
    [InlineData("2.0.0", "Reinstall TokaZerk UI 2.0.0")]
    [InlineData("2.1.0", "Go back to 2.0.0 (older)")]
    public void ButtonSaysWhatHappensToAnInstalledTokaZerkUi(string installed, string expected)
    {
        Assert.True(SemVer.TryParse(installed, out var version));

        Assert.Equal(expected, InstallOffer.For(new InstalledUi(InstalledUiKind.TokaZerk, version), new SemVer(2, 0, 0), UiSize.Normal).ButtonText);
    }

    [Theory]
    [InlineData(UiSize.Normal, UiSize.FourK, "Switch to TokaZerk UI 4K 2.1.0")]
    [InlineData(UiSize.FourK, UiSize.Normal, "Switch to TokaZerk UI 2.1.0 in normal size")]
    [InlineData(UiSize.FourK, UiSize.FourK, "Reinstall TokaZerk UI 4K 2.1.0")]
    public void ButtonSaysWhenTheSizeChanges(UiSize installed, UiSize chosen, string expected)
    {
        var version = new SemVer(2, 1, 0);

        Assert.Equal(expected, InstallOffer.For(new InstalledUi(InstalledUiKind.TokaZerk, version, installed), version, chosen).ButtonText);
    }
}

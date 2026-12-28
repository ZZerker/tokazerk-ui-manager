using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class SceneLayoutTests
{
    [Theory]
    [InlineData(VariantChoice.DEFAULT_ID)]
    [InlineData(VariantTable.HUD_SUMMARY_ID)]
    public void For_NeverShowsTheFloatTargetWindow_BecauseItLooksLikeTheHud(string newSummary)
    {
        var windows = SceneLayout.For(new VariantSelection(NewSummary: newSummary)).Select(window => window.WindowId).ToList();

        Assert.DoesNotContain("float_target_window", windows);
        Assert.Single(windows, "new_summary_window");
    }
}

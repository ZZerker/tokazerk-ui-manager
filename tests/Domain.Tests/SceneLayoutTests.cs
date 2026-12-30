using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class SceneLayoutTests
{
    [Theory]
    [InlineData(VariantChoice.DEFAULT_ID)]
    [InlineData(VariantTable.HUD_SUMMARY_ID)]
    public void For_KeepsTheFloatTargetWindowClosed_BecauseOtherWindowsShowTheTarget(string newSummary)
    {
        var windows = SceneLayout.For(new VariantSelection(NewSummary: newSummary)).ToList();

        Assert.False(Assert.Single(windows, window => window.WindowId == "float_target_window").Open);
        Assert.Single(windows, window => window.WindowId == "new_summary_window");
    }

    [Theory]
    [InlineData("map_window")]
    [InlineData("quickbar")]
    [InlineData("quickbar2")]
    [InlineData("quickbar3")]
    public void Windows_ShowsTheMapAndTheQuickbars(string windowId) =>
        Assert.True(Assert.Single(SceneLayout.Windows, window => window.WindowId == windowId).Open);

    [Fact]
    public void Windows_ShowsTheCombatLogBesideTheMainChat() =>
        Assert.Equal([null, "Combat"], SceneLayout.Windows.Where(window => window.WindowId == "chat").Select(window => window.Tab));
}

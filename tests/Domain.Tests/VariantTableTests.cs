using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Domain.Tests;

public class VariantTableTests
{
    [Fact]
    public void All_HasEveryKindOnce()
    {
        Assert.Equal(Enum.GetValues<VariantKind>().Order(), VariantTable.All.Select(v => v.Kind).Order());
    }

    [Fact]
    public void All_ReplaceDifferentFiles()
    {
        var files = VariantTable.All.SelectMany(v => v.TargetFiles).ToList();

        Assert.Equal(files.Count, files.Distinct().Count());
    }

    [Fact]
    public void TargetWindow_HasExpectedShape()
    {
        var variant = VariantTable.Get(VariantKind.TargetWindow);

        Assert.Equal(["custom2_window.xml"], variant.TargetFiles);
        Assert.Contains(variant.Choices, c => c is { Id: "default", SourceFolder: "Options/TargetWindow/blue(TokaZerk)", Label: "Blue (TokaZerk)" });
        Assert.Contains(variant.Choices, c => c is { Id: "purple", SourceFolder: "Options/TargetWindow/purple" });
    }

    [Fact]
    public void FloatingBars_AreRoundByDefault()
    {
        var variant = VariantTable.Get(VariantKind.FloatingBars);

        Assert.Equal(10, variant.TargetFiles.Count);
        Assert.Contains(variant.Choices, c => c is { Id: "default", SourceFolder: null, Label: "Round" });
        Assert.Contains(variant.Choices, c => c is { Id: "square", SourceFolder: "Options/FloatingBars/square" });
    }

    [Theory]
    [InlineData("default", "default", "Options/TargetWindow/blue(TokaZerk)")]
    [InlineData("square", "default", "Options/FloatingBars/square")]
    [InlineData("default", "purple", "Options/TargetWindow/purple")]
    [InlineData("square", "purple", "Options/TargetWindow/purple")]
    public void Resolve_TargetWindow_FollowsTheFloatingBarsUnlessPurple(string floatingBars, string targetWindow, string expectedFolder)
    {
        var selection = new VariantSelection(TargetWindow: targetWindow, FloatingBars: floatingBars);

        var choice = VariantTable.Resolve(VariantTable.Get(VariantKind.TargetWindow), selection);

        Assert.Equal(targetWindow, choice.Id);
        Assert.Equal(expectedFolder, choice.SourceFolder);
    }

    [Theory]
    [InlineData("default", "default", null)]
    [InlineData("square", "default", "Options/FloatingBars/square")]
    [InlineData("default", "compact", "Options/Summary/Compact")]
    [InlineData("square", "compact", "Options/Summary/Compact/square")]
    public void Resolve_SummaryWindow_FollowsTheFloatingBars(string floatingBars, string summaryWindow, string? expectedFolder)
    {
        var selection = new VariantSelection(FloatingBars: floatingBars, SummaryWindow: summaryWindow);

        Assert.Equal(expectedFolder, VariantTable.Resolve(VariantTable.Get(VariantKind.SummaryWindow), selection).SourceFolder);
    }

    [Theory]
    [InlineData("default", "default", null)]
    [InlineData("square", "default", "Options/FloatingBars/square")]
    [InlineData("default", "hud", "Options/HUD")]
    [InlineData("square", "hud", "Options/HUD")]
    public void Resolve_NewSummaryWindow_FollowsTheFloatingBarsUnlessHud(string floatingBars, string newSummaryWindow, string? expectedFolder)
    {
        var selection = new VariantSelection(FloatingBars: floatingBars, NewSummaryWindow: newSummaryWindow);

        Assert.Equal(expectedFolder, VariantTable.Resolve(VariantTable.Get(VariantKind.NewSummaryWindow), selection).SourceFolder);
    }

    [Theory]
    [InlineData("default", "default", "Options/RealmWar/NF")]
    [InlineData("default", "classic", "Options/RealmWarSymbols/NF_Classic")]
    [InlineData("of", "default", "Options/RealmWarSymbols/OF_3D")]
    [InlineData("of", "classic", "Options/RealmWar/OF")]
    public void Resolve_RealmWarSymbols_FollowTheFrontiers(string realmWar, string symbols, string expectedFolder)
    {
        var selection = new VariantSelection(RealmWar: realmWar, RealmWarSymbols: symbols);

        Assert.Equal(expectedFolder, VariantTable.Resolve(VariantTable.Get(VariantKind.RealmWarSymbols), selection).SourceFolder);
    }

    [Fact]
    public void Resolve_OnlyPicksFoldersTheVariantKnows()
    {
        foreach (var variant in VariantTable.All)
        {
            foreach (var bars in new[] { "default", "square" })
            {
                foreach (var realmWar in new[] { "default", "of" })
                {
                    foreach (var choice in variant.Choices)
                    {
                        var selection = new VariantSelection(FloatingBars: bars, RealmWar: realmWar).With(variant.Kind, choice.Id);
                        var folder = VariantTable.Resolve(variant, selection).SourceFolder;
                        Assert.True(folder is null || variant.SourceFolders.Contains(folder), $"{variant.Kind}: {folder}");
                    }
                }
            }
        }
    }
}

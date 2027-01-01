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
        Assert.Contains(variant.Choices, c => c is { Id: "default", SourceFolder: "Options/TargetWindow/blue(TokaZerk)", Label: "Blue" });
        Assert.Contains(variant.Choices, c => c is { Id: "purple", SourceFolder: "Options/TargetWindow/purple" });
    }

    [Fact]
    public void FloatingBars_AreRoundByDefault()
    {
        var variant = VariantTable.Get(VariantKind.FloatingBars);

        Assert.Equal(["stats_group_window.xml"], variant.TargetFiles);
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
    [InlineData(VariantKind.Summary, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.Summary, "compact", "Options/Summary/Compact/square")]
    [InlineData(VariantKind.Summary, "compact_purple", "Options/Summary/Compact/purple")]
    [InlineData(VariantKind.Summary, "wide", "Options/Summary/Wide/blue")]
    [InlineData(VariantKind.NewSummary, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.NewSummary, "hud", "Options/HUD")]
    [InlineData(VariantKind.GroupWindow, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.GroupWindow, "healer", "Options/GroupWindow/Healer/square")]
    [InlineData(VariantKind.GroupWindow, "list_inverted", "Options/GroupWindow/List/Inverted/square")]
    [InlineData(VariantKind.GroupBuffs, "wide", "Options/GroupBuffs/wide")]
    [InlineData(VariantKind.FloatingBarSize, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.FloatingBarSize, "medium", "Options/FloatingBars/Medium/square")]
    [InlineData(VariantKind.ExperienceBars, "compact", "Options/Experience/Compact/square")]
    [InlineData(VariantKind.ExperienceBars, "segments", "Options/Experience/Segments")]
    [InlineData(VariantKind.PetWindow, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.PetWindow, "small", "Options/PetWindow/Small/square")]
    [InlineData(VariantKind.PetWindow, "wide", "Options/PetWindow/Wide/square")]
    [InlineData(VariantKind.FloatingTarget, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.FloatingTarget, "wide", "Options/floatTargetWindow/Wide/square")]
    [InlineData(VariantKind.GroupHelper, "default", "Options/FloatingBars/square")]
    [InlineData(VariantKind.GroupHelper, "inverted", "Options/GroupHelper/Inverted/square")]
    [InlineData(VariantKind.GroupHelper, "status", "Options/GroupHelper/Status/square")]
    [InlineData(VariantKind.GroupWindow, "healer_status", "Options/GroupWindow/Healer/Status/square")]
    [InlineData(VariantKind.GroupWindow, "columns_status", "Options/GroupWindow/Columns/Status/square")]
    [InlineData(VariantKind.GroupWindow, "rows_status", "Options/GroupWindow/Rows/Status/square")]
    [InlineData(VariantKind.HealersHelper, "large", "Options/HealersHelper/Large")]
    [InlineData(VariantKind.HealersHelper, "large_inverted", "Options/HealersHelper/Large/Inverted")]
    [InlineData(VariantKind.HealersHelper, "small", "Options/HealersHelper/Small")]
    [InlineData(VariantKind.HealersHelper, "small_inverted", "Options/HealersHelper/Small/Inverted")]
    [InlineData(VariantKind.HealersHelper, "large_status", "Options/HealersHelper/Large/Status")]
    [InlineData(VariantKind.HealersHelper, "large_inverted_status", "Options/HealersHelper/Large/Status/Inverted")]
    [InlineData(VariantKind.HealersHelper, "small_status", "Options/HealersHelper/Small/Status")]
    [InlineData(VariantKind.HealersHelper, "small_inverted_status", "Options/HealersHelper/Small/Status/Inverted")]
    [InlineData(VariantKind.HealersHelper, "status", "Options/HealersHelper/Status")]
    [InlineData(VariantKind.HealersHelper, "wide", "Options/HealersHelper/Wide")]
    [InlineData(VariantKind.HealersHelper, "buffs", "Options/HealersHelper/Buffs")]
    [InlineData(VariantKind.MapPointer, "default", null)]
    [InlineData(VariantKind.HealthColour, "green", "Options/BarColors/Health/green")]
    [InlineData(VariantKind.TargetColour, "default", null)]
    public void Resolve_WithSquareBars_UsesTheSquareFilesWhereTheyExist(VariantKind kind, string choiceId, string? expectedFolder)
    {
        var selection = new VariantSelection(FloatingBars: "square").With(kind, choiceId);

        Assert.Equal(expectedFolder, VariantTable.Resolve(VariantTable.Get(kind), selection).SourceFolder);
    }

    [Theory]
    [InlineData(ServerKind.Eden, "default", null, null)]
    [InlineData(ServerKind.Eden, "classic", null, "Options/RealmWarSymbols/NF_Classic")]
    [InlineData(ServerKind.Unknown, "default", null, null)]
    [InlineData(ServerKind.Blackthorn, "default", "Options/RealmWar/OF", "Options/RealmWarSymbols/OF_3D")]
    [InlineData(ServerKind.Blackthorn, "classic", "Options/RealmWar/OF", "Options/RealmWar/OF")]
    public void WarMapAndItsSymbols_FollowTheServer(ServerKind server, string symbols, string? expectedMap, string? expectedSymbols)
    {
        var selection = new VariantSelection(WarMapSymbols: symbols).For(server);

        Assert.Equal(expectedMap, VariantTable.Resolve(VariantTable.Get(VariantKind.WarMap), selection).SourceFolder);
        Assert.Equal(expectedSymbols, VariantTable.Resolve(VariantTable.Get(VariantKind.WarMapSymbols), selection).SourceFolder);
        Assert.DoesNotContain(VariantTable.Selectable, variant => variant.Kind == VariantKind.WarMap);
    }

    [Theory]
    [InlineData(VariantKind.TargetWindow, "purple", "default", "Options/TargetWindow/blue(TokaZerk)")]
    [InlineData(VariantKind.Summary, "compact_purple", "compact", "Options/Summary/Compact")]
    [InlineData(VariantKind.Summary, "wide_purple", "wide", "Options/Summary/Wide/blue")]
    [InlineData(VariantKind.HealthColour, "default", "default", "Options/Colorblind")]
    [InlineData(VariantKind.HealthColour, "green", "default", "Options/Colorblind")]
    [InlineData(VariantKind.TargetColour, "red", "default", "Options/Colorblind")]
    [InlineData(VariantKind.PowerColour, "purple", "default", null)]
    [InlineData(VariantKind.GroupWindow, "slim", "slim", "Options/GroupWindow/Slim")]
    public void Resolve_InColourBlindMode_ReplacesOnlyWhatHasNoVersionForIt(VariantKind kind, string choiceId, string expectedId, string? expectedFolder)
    {
        var selection = new VariantSelection(ColourBlind: VariantTable.COLOUR_BLIND_ON_ID).With(kind, choiceId);

        var choice = VariantTable.Resolve(VariantTable.Get(kind), selection);

        Assert.Equal(expectedId, choice.Id);
        Assert.Equal(expectedFolder, choice.SourceFolder);
        Assert.Equal(choiceId, selection.Get(kind));
    }

    [Fact]
    public void ColourBlindReplacements_CanBeUsedInColourBlindMode()
    {
        foreach (var variant in VariantTable.All)
        {
            var replacementIds = variant.Choices.Select(choice => choice.ColourBlindReplacementId).OfType<string>();
            Assert.All(replacementIds, id => Assert.Null(variant.Choices.Single(choice => choice.Id == id).ColourBlindReplacementId));
        }
    }

    [Fact]
    public void Selection_RemembersEveryKind()
    {
        foreach (var variant in VariantTable.All)
        {
            foreach (var choice in variant.Choices)
            {
                var selection = new VariantSelection().With(variant.Kind, choice.Id);

                Assert.Equal(choice.Id, selection.Get(variant.Kind));
                Assert.All(VariantTable.All.Where(v => v != variant), v => Assert.Equal(VariantChoice.DEFAULT_ID, selection.Get(v.Kind)));
            }
        }
    }

    [Fact]
    public void WarMapSymbols_BelongToTheKeyAndTheWarMap()
    {
        var files = VariantTable.Get(VariantKind.WarMapSymbols).WindowFiles;

        Assert.Contains("realmwar_key.xml", files);
        Assert.Contains("realmwar_alb.xml", files);
    }

    [Fact]
    public void FloatingBars_BelongToEveryWindowThatFollowsThem()
    {
        var following = VariantTable.All.Where(variant => variant.Follows(VariantKind.FloatingBars)).SelectMany(variant => variant.TargetFiles);

        Assert.Subset(VariantTable.Get(VariantKind.FloatingBars).WindowFiles.ToHashSet(), following.ToHashSet());
    }
}

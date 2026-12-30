using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class ApplyVariantTests
{
    [Fact]
    public async Task UnknownChoiceId_ReturnsError()
    {
        var variantStore = new StubVariantStore();
        var settingsRepository = new StubSettingsRepository();
        var useCase = new ApplyVariant(variantStore, settingsRepository);

        var result = await useCase.ExecuteAsync("custom", VariantKind.TargetWindow, "does-not-exist", CancellationToken.None);

        Assert.False(result.Success);
        Assert.NotNull(result.Error);
        Assert.Empty(variantStore.Applied);
    }

    [Fact]
    public async Task KnownChoice_AppliesAndSavesSelection()
    {
        var variantStore = new StubVariantStore();
        var settingsRepository = new StubSettingsRepository();
        var useCase = new ApplyVariant(variantStore, settingsRepository);

        var result = await useCase.ExecuteAsync("custom", VariantKind.TargetWindow, "purple", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Single(variantStore.Applied);
        Assert.Equal("purple", settingsRepository.Stored?.Variants.TargetWindow);
    }

    [Fact]
    public async Task SquareBars_AlsoReplaceTheWindowsThatFollowThem()
    {
        var variantStore = new StubVariantStore();
        var settingsRepository = new StubSettingsRepository();
        var useCase = new ApplyVariant(variantStore, settingsRepository);

        var result = await useCase.ExecuteAsync("custom", VariantKind.FloatingBars, "square", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(
            [
                VariantKind.FloatingBars, VariantKind.FloatingBarSize, VariantKind.ExperienceBars, VariantKind.TargetWindow,
                VariantKind.Summary, VariantKind.NewSummary, VariantKind.GroupWindow, VariantKind.GroupHelper, VariantKind.FloatingTarget, VariantKind.PetWindow,
            ],
            variantStore.Applied.Select(a => a.Variant.Kind));
        Assert.All(variantStore.Applied, a => Assert.Equal("Options/FloatingBars/square", a.Choice.SourceFolder));
        Assert.Equal("square", settingsRepository.Stored?.Variants.FloatingBars);
    }

    [Fact]
    public async Task OldFrontiersWarMap_AlsoReplacesTheSymbols()
    {
        var variantStore = new StubVariantStore();
        var useCase = new ApplyVariant(variantStore, new StubSettingsRepository());

        var result = await useCase.ExecuteAsync("custom", VariantKind.WarMap, "of", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal([VariantKind.WarMap, VariantKind.WarMapSymbols], variantStore.Applied.Select(a => a.Variant.Kind));
        Assert.Equal("Options/RealmWarSymbols/OF_3D", variantStore.Applied[1].Choice.SourceFolder);
    }
}

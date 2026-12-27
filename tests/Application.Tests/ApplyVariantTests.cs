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
    public async Task SquareBars_AlsoReplaceTheBlueTargetAndBothSummaryWindows()
    {
        var variantStore = new StubVariantStore();
        var settingsRepository = new StubSettingsRepository();
        var useCase = new ApplyVariant(variantStore, settingsRepository);

        var result = await useCase.ExecuteAsync("custom", VariantKind.FloatingBars, "square", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal([VariantKind.FloatingBars, VariantKind.TargetWindow, VariantKind.SummaryWindow, VariantKind.NewSummaryWindow], variantStore.Applied.Select(a => a.Variant.Kind));
        Assert.All(variantStore.Applied, a => Assert.Equal("Options/FloatingBars/square", a.Choice.SourceFolder));
        Assert.Equal("square", settingsRepository.Stored?.Variants.FloatingBars);
    }
}

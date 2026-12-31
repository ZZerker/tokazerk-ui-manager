using System.IO.Abstractions.TestingHelpers;
using System.Text;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class FileVariantStoreTests
{
    private static readonly Variant FloatingBars = VariantTable.Get(VariantKind.FloatingBars);
    private static readonly VariantChoice Square = FloatingBars.Choices.Single(c => c.Id == VariantTable.SQUARE_BARS_ID);

    [Fact]
    public async Task TargetWindowSwitch_KeepsOriginalInBackup_AndDefaultUsesBlueSource()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile("custom/custom2_window.xml", new MockFileData("original-blue"));
        fileSystem.AddFile("custom/Options/TargetWindow/purple/custom2_window.xml", new MockFileData("purple"));
        fileSystem.AddFile("custom/Options/TargetWindow/blue(TokaZerk)/custom2_window.xml", new MockFileData("blue-source"));

        var store = CreateStore(fileSystem);
        var variant = VariantTable.Get(VariantKind.TargetWindow);
        var purple = variant.Choices.Single(c => c.Id == VariantTable.PURPLE_TARGET_ID);

        await store.ApplyAsync("custom", variant, purple, CancellationToken.None);
        Assert.Equal("purple", ReadText(fileSystem, "custom/custom2_window.xml"));
        Assert.Equal("original-blue", ReadText(fileSystem, "custom/tokazerk_config/backup/custom2_window.xml"));

        await store.ApplyAsync("custom", variant, purple, CancellationToken.None);
        Assert.Equal("original-blue", ReadText(fileSystem, "custom/tokazerk_config/backup/custom2_window.xml"));

        await store.ApplyAsync("custom", variant, variant.Default, CancellationToken.None);
        Assert.Equal("blue-source", ReadText(fileSystem, "custom/custom2_window.xml"));
    }

    [Fact]
    public async Task FloatingBars_SwitchToSquareAndBack_RestoresEveryRoundWindow()
    {
        var fileSystem = CreateUiWithBars("round");
        var store = CreateStore(fileSystem);

        await store.ApplyAsync("custom", FloatingBars, Square, CancellationToken.None);
        await store.ApplyAsync("custom", FloatingBars, Square, CancellationToken.None);
        Assert.All(FloatingBars.TargetFiles, file => Assert.Equal($"square {file}", ReadText(fileSystem, $"custom/{file}")));

        await store.ApplyAsync("custom", FloatingBars, FloatingBars.Default, CancellationToken.None);
        Assert.All(FloatingBars.TargetFiles, file => Assert.Equal($"round {file}", ReadText(fileSystem, $"custom/{file}")));
    }

    [Theory]
    [InlineData(true, "red small")]
    [InlineData(false, "pink small")]
    public async Task MapPointer_FourK_AlsoChangesTheSmallArrow_IfTheUiHasOne(bool hasSmallArrow, string expected)
    {
        const string ARROW = "assets/tokazerk/tokazerk_map_pointer.tga";
        const string SMALL_ARROW = "assets/1x/tokazerk_map_pointer.tga";
        var pointer = VariantTable.Get(VariantKind.MapPointer);
        var red = pointer.Choices.Single(c => c.Id == VariantTable.RED_POINTER_ID);
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile($"custom/{ARROW}", new MockFileData("pink"));
        fileSystem.AddFile($"custom/{SMALL_ARROW}", new MockFileData("pink small"));
        fileSystem.AddFile($"custom/{red.SourceFolder}/{ARROW}", new MockFileData("red"));
        if (hasSmallArrow)
        {
            fileSystem.AddFile($"custom/{red.SourceFolder}/{SMALL_ARROW}", new MockFileData("red small"));
        }

        var store = CreateStore(fileSystem);
        await store.ApplyAsync("custom", pointer, red, CancellationToken.None);
        Assert.Equal("red", ReadText(fileSystem, $"custom/{ARROW}"));
        Assert.Equal(expected, ReadText(fileSystem, $"custom/{SMALL_ARROW}"));

        await store.ApplyAsync("custom", pointer, pointer.Default, CancellationToken.None);
        Assert.Equal("pink", ReadText(fileSystem, $"custom/{ARROW}"));
        Assert.Equal("pink small", ReadText(fileSystem, $"custom/{SMALL_ARROW}"));
    }

    [Fact]
    public async Task FloatingBars_ManualUiUpdate_IsNotReplacedByAnOldBackup()
    {
        var fileSystem = CreateUiWithBars("old");
        var store = CreateStore(fileSystem);
        await store.ApplyAsync("custom", FloatingBars, Square, CancellationToken.None);
        AddBars(fileSystem, "new");

        await store.ApplyAsync("custom", FloatingBars, FloatingBars.Default, CancellationToken.None);
        Assert.All(FloatingBars.TargetFiles, file => Assert.Equal($"new {file}", ReadText(fileSystem, $"custom/{file}")));

        await store.ApplyAsync("custom", FloatingBars, Square, CancellationToken.None);
        await store.ApplyAsync("custom", FloatingBars, FloatingBars.Default, CancellationToken.None);
        Assert.All(FloatingBars.TargetFiles, file => Assert.Equal($"new {file}", ReadText(fileSystem, $"custom/{file}")));
    }

    [Fact]
    public async Task FloatingBars_UiWithoutSquareSet_ChangesNothing()
    {
        var fileSystem = new MockFileSystem();
        AddBars(fileSystem, "old");
        var store = CreateStore(fileSystem);

        await store.ApplyAsync("custom", FloatingBars, FloatingBars.Default, CancellationToken.None);
        await Assert.ThrowsAsync<FileNotFoundException>(() => store.ApplyAsync("custom", FloatingBars, Square, CancellationToken.None));

        Assert.All(FloatingBars.TargetFiles, file => Assert.Equal($"old {file}", ReadText(fileSystem, $"custom/{file}")));
    }

    [Theory]
    [InlineData(VariantTable.COMPACT_SUMMARY_ID, "compact", "compact-square")]
    [InlineData(VariantChoice.DEFAULT_ID, "round", "square")]
    public async Task Summary_FollowsTheBars_AndTheRoundOriginalComesBack(string choiceId, string expectedRound, string expectedSquare)
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile("custom/summary.xml", new MockFileData("round"));
        fileSystem.AddFile("custom/Options/FloatingBars/square/summary.xml", new MockFileData("square"));
        fileSystem.AddFile("custom/Options/Summary/Compact/summary.xml", new MockFileData("compact"));
        fileSystem.AddFile("custom/Options/Summary/Compact/square/summary.xml", new MockFileData("compact-square"));
        var store = CreateStore(fileSystem);
        var summary = VariantTable.Get(VariantKind.Summary);
        var selection = new VariantSelection(Summary: choiceId);

        await store.ApplyAsync("custom", summary, VariantTable.Resolve(summary, selection with { FloatingBars = VariantTable.SQUARE_BARS_ID }), CancellationToken.None);
        Assert.Equal(expectedSquare, ReadText(fileSystem, "custom/summary.xml"));

        await store.ApplyAsync("custom", summary, VariantTable.Resolve(summary, selection), CancellationToken.None);
        Assert.Equal(expectedRound, ReadText(fileSystem, "custom/summary.xml"));

        await store.ApplyAsync("custom", summary, summary.Default, CancellationToken.None);
        Assert.Equal("round", ReadText(fileSystem, "custom/summary.xml"));
    }

    [Fact]
    public async Task EveryDefault_UiWithoutOptions_ChangesNothing()
    {
        var fileSystem = new MockFileSystem();
        var files = VariantTable.All.SelectMany(variant => variant.TargetFiles).ToArray();
        foreach (var file in files)
        {
            fileSystem.AddFile($"custom/{file}", new MockFileData($"old {file}"));
        }

        var store = CreateStore(fileSystem);
        foreach (var variant in VariantTable.All)
        {
            await store.ApplyAsync("custom", variant, variant.Default, CancellationToken.None);
        }

        Assert.All(files, file => Assert.Equal($"old {file}", ReadText(fileSystem, $"custom/{file}")));
    }

    [Fact]
    public async Task OlderUi_WithoutTheNewWindows_OnlyMissesTheirChoices()
    {
        var fileSystem = CreateUiWithBars("round");
        fileSystem.AddFile("custom/float_target_window.xml", new MockFileData("old target"));
        var store = CreateStore(fileSystem);
        var target = VariantTable.Get(VariantKind.FloatingTarget);

        Assert.True(store.IsAvailable("custom", FloatingBars, Square));
        Assert.True(store.IsAvailable("custom", target, target.Default));
        Assert.False(store.IsAvailable("custom", target, target.Choices.Single(c => c.Id == VariantTable.WIDE_TARGET_ID)));

        // The square bars also change this window, but the old UI has no square version of it.
        await store.ApplyAsync("custom", target, VariantTable.Resolve(target, new VariantSelection(FloatingBars: VariantTable.SQUARE_BARS_ID)), CancellationToken.None);
        Assert.Equal("old target", ReadText(fileSystem, "custom/float_target_window.xml"));
    }

    [RealPackageFact]
    public async Task EveryChoice_IsInTheUi_AndTheOriginalFilesComeBack()
    {
        var package = RealPackageLocator.ResolvePath();
        var fileSystem = new MockFileSystem();
        foreach (var variant in VariantTable.All)
        {
            var folders = variant.Choices.SelectMany(choice => choice.SourceFolders).Prepend(string.Empty);
            foreach (var file in folders.SelectMany(folder => variant.TargetFiles.Select(target => Path.Combine(folder, target))))
            {
                fileSystem.AddFile(Path.Combine("custom", file), new MockFileData(await File.ReadAllBytesAsync(Path.Combine(package, file))));
            }
        }

        var store = CreateStore(fileSystem);
        var originals = VariantTable.All.SelectMany(variant => variant.TargetFiles).ToDictionary(file => file, file => fileSystem.File.ReadAllBytes($"custom/{file}"));
        foreach (var variant in VariantTable.All)
        {
            foreach (var choice in variant.Choices)
            {
                await store.ApplyAsync("custom", variant, choice, CancellationToken.None);
            }

            await store.ApplyAsync("custom", variant, variant.Default, CancellationToken.None);
        }

        Assert.All(originals, original => Assert.Equal(original.Value, fileSystem.File.ReadAllBytes($"custom/{original.Key}")));
    }

    [RealPackageFact]
    public async Task ColourBlindMode_ChangesEveryPictureItHas_AndTheOriginalsComeBack()
    {
        const string FOLDER = "Options/Colorblind";
        var package = RealPackageLocator.ResolvePath();
        var pictures = Directory.GetFiles(Path.Combine(package, FOLDER), "*.tga", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Path.Combine(package, FOLDER), file)).ToArray();
        var fileSystem = new MockFileSystem();
        foreach (var file in VariantTable.All.SelectMany(variant => variant.TargetFiles))
        {
            fileSystem.AddFile($"custom/{file}", new MockFileData($"old {file}"));
        }

        foreach (var file in pictures)
        {
            fileSystem.AddFile($"custom/{FOLDER}/{file}", new MockFileData($"colour-blind {file}"));
        }

        var store = CreateStore(fileSystem);
        var variants = VariantTable.All.Where(variant => variant.Kind == VariantKind.ColourBlind
            || variant.Choices.Any(choice => choice.ColourBlindFolder is not null)).ToArray();
        async Task ApplyAsync(string mode)
        {
            foreach (var variant in variants)
            {
                await store.ApplyAsync("custom", variant, VariantTable.Resolve(variant, new VariantSelection(ColourBlind: mode)), CancellationToken.None);
            }
        }

        await ApplyAsync(VariantTable.COLOUR_BLIND_ON_ID);
        Assert.All(pictures, file => Assert.Equal($"colour-blind {file}", ReadText(fileSystem, $"custom/{file}")));

        await ApplyAsync(VariantChoice.DEFAULT_ID);
        Assert.All(pictures, file => Assert.Equal($"old {file}", ReadText(fileSystem, $"custom/{file}")));
    }

    private static FileVariantStore CreateStore(MockFileSystem fileSystem) => new(fileSystem, new FolderBackupStore(fileSystem));

    private static MockFileSystem CreateUiWithBars(string content)
    {
        var fileSystem = new MockFileSystem();
        AddBars(fileSystem, content);
        foreach (var file in FloatingBars.TargetFiles)
        {
            fileSystem.AddFile($"custom/{Square.SourceFolder}/{file}", new MockFileData($"square {file}"));
        }

        return fileSystem;
    }

    private static void AddBars(MockFileSystem fileSystem, string content)
    {
        foreach (var file in FloatingBars.TargetFiles)
        {
            fileSystem.AddFile($"custom/{file}", new MockFileData($"{content} {file}"));
        }
    }

    private static string ReadText(MockFileSystem fileSystem, string path) =>
        Encoding.UTF8.GetString(fileSystem.GetFile(path).Contents);
}

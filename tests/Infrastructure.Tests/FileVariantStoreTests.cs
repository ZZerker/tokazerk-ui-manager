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

    [Fact]
    public async Task SummaryWindow_SquareThenCompactThenDefault_RestoresTheOriginal()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile("custom/summary.xml", new MockFileData("original"));
        fileSystem.AddFile("custom/Options/FloatingBars/square/summary.xml", new MockFileData("square"));
        fileSystem.AddFile("custom/Options/Summary/Compact/summary.xml", new MockFileData("compact"));
        fileSystem.AddFile("custom/Options/Summary/Compact/square/summary.xml", new MockFileData("square compact"));
        var store = CreateStore(fileSystem);
        var summary = VariantTable.Get(VariantKind.SummaryWindow);

        foreach (var (bars, choice, expected) in new[]
        {
            ("square", "default", "square"),
            ("square", "compact", "square compact"),
            ("default", "compact", "compact"),
            ("default", "default", "original"),
        })
        {
            var selection = new VariantSelection(FloatingBars: bars, SummaryWindow: choice);
            await store.ApplyAsync("custom", summary, VariantTable.Resolve(summary, selection), CancellationToken.None);
            Assert.Equal(expected, ReadText(fileSystem, "custom/summary.xml"));
        }
    }

    [Fact]
    public async Task MapPointer_ReplacesTheTextureInItsSubfolder()
    {
        const string POINTER = "assets/tokazerk/tokazerk_map_pointer.tga";
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile($"custom/{POINTER}", new MockFileData("pink"));
        fileSystem.AddFile($"custom/Options/MapPointer/pink/{POINTER}", new MockFileData("pink"));
        fileSystem.AddFile($"custom/Options/MapPointer/red/{POINTER}", new MockFileData("red"));
        var store = CreateStore(fileSystem);
        var pointer = VariantTable.Get(VariantKind.MapPointer);

        await store.ApplyAsync("custom", pointer, pointer.Choices.Single(c => c.Id == "red"), CancellationToken.None);
        Assert.Equal("red", ReadText(fileSystem, $"custom/{POINTER}"));

        await store.ApplyAsync("custom", pointer, pointer.Default, CancellationToken.None);
        Assert.Equal("pink", ReadText(fileSystem, $"custom/{POINTER}"));
    }

    [Fact]
    public async Task EveryDefault_UiWithoutOptions_ChangesNothing()
    {
        var fileSystem = new MockFileSystem();
        foreach (var file in VariantTable.All.SelectMany(v => v.TargetFiles))
        {
            fileSystem.AddFile($"custom/{file}", new MockFileData($"old {file}"));
        }

        var store = CreateStore(fileSystem);
        foreach (var variant in VariantTable.All)
        {
            await store.ApplyAsync("custom", variant, variant.Default, CancellationToken.None);
            Assert.All(variant.TargetFiles, file => Assert.Equal($"old {file}", ReadText(fileSystem, $"custom/{file}")));
        }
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

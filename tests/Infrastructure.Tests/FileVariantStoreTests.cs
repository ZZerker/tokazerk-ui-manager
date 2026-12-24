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

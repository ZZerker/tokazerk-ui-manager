using System.IO.Abstractions.TestingHelpers;
using System.Text;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class FileVariantStoreTests
{
    [Fact]
    public async Task TargetWindowSwitch_BacksUpOnce_AndDefaultRestoresOriginal()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile("custom/custom2_window.xml", new MockFileData("original-blue"));
        fileSystem.AddFile("custom/Options/TargetWindow/purple/custom2_window.xml", new MockFileData("purple"));
        fileSystem.AddFile("custom/Options/TargetWindow/blue(TokaZerk)/custom2_window.xml", new MockFileData("blue-source"));

        var backupStore = new FolderBackupStore(fileSystem);
        var store = new FileVariantStore(fileSystem, backupStore);
        var variant = VariantTable.Get(VariantKind.TargetWindow);
        var purple = variant.Choices.Single(c => c.Id == "purple");
        var blue = variant.Choices.Single(c => c.Id == "default");

        await store.ApplyAsync("custom", variant, purple, CancellationToken.None);
        Assert.Equal("purple", ReadText(fileSystem, "custom/custom2_window.xml"));
        Assert.Equal("original-blue", ReadText(fileSystem, "custom/tokazerk_config/backup/custom2_window.xml"));

        // Second apply must not overwrite the backup with the now-purple content.
        await store.ApplyAsync("custom", variant, purple, CancellationToken.None);
        Assert.Equal("original-blue", ReadText(fileSystem, "custom/tokazerk_config/backup/custom2_window.xml"));

        await store.ApplyAsync("custom", variant, blue, CancellationToken.None);
        Assert.Equal("blue-source", ReadText(fileSystem, "custom/custom2_window.xml"));
    }

    private static string ReadText(MockFileSystem fileSystem, string path) =>
        Encoding.UTF8.GetString(fileSystem.GetFile(path).Contents);
}

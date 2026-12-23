using System.IO.Abstractions.TestingHelpers;
using TokaZerkUIConfig.Infrastructure;
using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public class ExeSwapSelfUpdaterTests
{
    [Fact]
    public void CleanupOnStartDeletesLeftoverOldFileWhenPresent()
    {
        var processPath = Environment.ProcessPath;
        Assert.NotNull(processPath);

        var oldPath = processPath + ".old";
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(oldPath, new MockFileData("stale"));
        var updater = new ExeSwapSelfUpdater(fileSystem);

        updater.CleanupOnStart();

        Assert.False(fileSystem.File.Exists(oldPath));
    }

    [Fact]
    public void CleanupOnStartDoesNothingWhenNoOldFileExists()
    {
        var fileSystem = new MockFileSystem();
        var updater = new ExeSwapSelfUpdater(fileSystem);

        var exception = Record.Exception(() => updater.CleanupOnStart());

        Assert.Null(exception);
    }
}

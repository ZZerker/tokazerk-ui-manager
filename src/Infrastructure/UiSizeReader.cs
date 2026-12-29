using System.IO.Abstractions;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

internal static class UiSizeReader
{
    public static UiSize Read(IFileSystem fileSystem, string customPath) =>
        fileSystem.File.Exists(fileSystem.Path.Combine(customPath, UiSizeInfo.FOUR_K_MARKER_FILE)) ? UiSize.FourK : UiSize.Normal;
}

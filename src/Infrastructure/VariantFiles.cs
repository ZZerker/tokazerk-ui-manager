using System.IO.Abstractions;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

internal static class VariantFiles
{
    public static bool IsChoiceInstalled(IFileSystem fileSystem, string customPath, Variant variant, string targetFile)
    {
        var target = fileSystem.Path.Combine(customPath, targetFile);
        if (!fileSystem.File.Exists(target))
        {
            return false;
        }

        var installed = fileSystem.File.ReadAllBytes(target);
        return variant.Choices
            .SelectMany(choice => choice.SourceFolders)
            .Select(folder => fileSystem.Path.Combine(customPath, folder, targetFile))
            .Any(source => fileSystem.File.Exists(source) && fileSystem.File.ReadAllBytes(source).AsSpan().SequenceEqual(installed));
    }
}

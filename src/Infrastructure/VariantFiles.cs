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
            .Where(choice => choice.SourceFolder is not null)
            .Select(choice => fileSystem.Path.Combine(customPath, choice.SourceFolder!, targetFile))
            .Any(source => fileSystem.File.Exists(source) && fileSystem.File.ReadAllBytes(source).AsSpan().SequenceEqual(installed));
    }
}

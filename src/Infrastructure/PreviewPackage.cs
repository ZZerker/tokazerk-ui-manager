using System.IO.Abstractions;
using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

internal static class PreviewPackage
{
    private const string HALF_TYPED_MESSAGE = "GUILD: anyone up for a group at the mile ga|";

    private static readonly IReadOnlyList<string> SkippedFolders = [MapsFolder.NAME, "Options", "tokazerk_config"];

    private static readonly IReadOnlyList<string> InterfaceFolders = ["atlantis", "isles", MapsFolder.NAME];

    private static readonly IReadOnlyList<string> GameFolders = ["icons", "fonts"];

    private static readonly EnumerationOptions AssetSearch = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };

    private static readonly FileSystem PreviewFiles = new();

    public static Package Load(string customPath)
    {
        var package = PackageLoader.LoadFromDirectory(customPath, SkippedFolders);
        AddGameFiles(package, customPath);
        return package;
    }

    public static RenderContext CreateContext(Package package)
    {
        var context = new RenderContext(package, new RenderOptions { MarkMissing = false, ShowEditorHints = false });
        foreach (var path in package.Textures.Values)
        {
            // Skia copies a mutable bitmap for every tile it draws, which takes gigabytes for backgrounds with 1 px tiles.
            context.Textures.Load(path)?.SetImmutable();
        }

        var typed = new Dictionary<string, string> { ["chat_entry"] = HALF_TYPED_MESSAGE };
        context.Reference = context.Reference.With(typed, null, typed);
        return context;
    }

    // Only the folders the UI refers to: next to "custom" there are often older UIs with the same file names.
    private static void AddGameFiles(Package package, string customPath)
    {
        foreach (var folder in MapsFolder.FindAll(PreviewFiles, customPath))
        {
            AddFolder(package, folder, MapsFolder.NAME);
        }

        if (Path.GetDirectoryName(customPath) is not { } interfacePath)
        {
            return;
        }

        foreach (var folder in InterfaceFolders)
        {
            AddFolder(package, Path.Combine(interfacePath, folder), folder);
        }

        if (Path.GetDirectoryName(interfacePath) is { } gamePath)
        {
            foreach (var folder in GameFolders)
            {
                AddFolder(package, Path.Combine(gamePath, folder), folder);
            }
        }

        PackageLoader.ResolveFontMetrics(package);
    }

    private static void AddFolder(Package package, string path, string key)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(path, "*", AssetSearch))
        {
            // The first one wins, so the maps of the UI come before those of the game.
            package.GameFiles.TryAdd(FileResolver.NormPath($"{key}/{Path.GetRelativePath(path, file)}"), file);
        }
    }

    // Whole files, because an option can also bring its own textures and templates.
    public static void ApplyVariants(Package package, string customPath, VariantSelection variants)
    {
        foreach (var variant in VariantTable.All)
        {
            var choice = VariantTable.Resolve(variant, variants);
            foreach (var file in variant.TargetFiles)
            {
                var sourcePath = ChoiceSourcePath(customPath, variant, choice, file);
                sourcePath = File.Exists(sourcePath) ? sourcePath : Path.Combine(customPath, file);
                if (!File.Exists(sourcePath))
                {
                    continue;
                }

                var key = FileResolver.NormPath(file);
                var bytes = File.ReadAllBytes(sourcePath);
                package.Files[key] = bytes;
                if (file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    package.Docs[key] = XDocument.Parse(PackageLoader.XmlEncodingOf(bytes).GetString(bytes));
                }
            }
        }

        PackageLoader.Reindex(package);
    }

    private static string ChoiceSourcePath(string customPath, Variant variant, VariantChoice choice, string file)
    {
        if (choice.SourceFolder is not null)
        {
            return Path.Combine(customPath, choice.SourceFolder, file);
        }

        var backup = Path.Combine(customPath, ConfigPaths.BACKUP_DIR, file);
        return File.Exists(backup) && VariantFiles.IsChoiceInstalled(PreviewFiles, customPath, variant, file)
            ? backup
            : Path.Combine(customPath, file);
    }

    public static void ApplyFontSettings(Package package, FontSettings settings)
    {
        foreach (var tier in Enum.GetValues<FontTier>())
        {
            foreach (var name in FontTierInfo.DefinitionNames(tier))
            {
                if (package.Fonts.TryGetValue(name, out var font))
                {
                    font.Height = settings.Get(tier);
                }
            }
        }
    }
}

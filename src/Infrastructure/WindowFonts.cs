using System.Xml.Linq;
using DaocUiForge.Core.Model;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

internal static class WindowFonts
{
    private const string TEMPLATE_REFERENCE = "TemplateName";
    private const string CONTEXT_MENU_REFERENCE = "ContextTemplateName";

    private static readonly IReadOnlyDictionary<string, FontTier> Tiers = Enum.GetValues<FontTier>()
        .SelectMany(tier => FontTierInfo.DefinitionNames(tier).Select(name => (name, tier)))
        .ToDictionary(pair => pair.name, pair => pair.tier, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<FontTier> Find(Package package, XElement window)
    {
        var tiers = new SortedSet<FontTier>();
        Collect(package, window, tiers, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return [.. tiers];
    }

    private static void Collect(Package package, XElement root, SortedSet<FontTier> tiers, HashSet<string> visited)
    {
        foreach (var element in root.Descendants())
        {
            var name = element.Name.LocalName;
            var value = element.HasElements ? "" : element.Value.Trim();
            var isFont = name == "FontName" || (name == "Name" && element.Parent?.Name.LocalName == "Font");
            if (isFont && Tiers.TryGetValue(value, out var tier))
            {
                tiers.Add(tier);
            }

            var isTemplate = name.EndsWith(TEMPLATE_REFERENCE, StringComparison.Ordinal) && name != CONTEXT_MENU_REFERENCE;
            if (isTemplate && !IsWithoutText(element.Parent) && package.ByNameLc.TryGetValue(value, out var template) && visited.Add(value))
            {
                Collect(package, template, tiers, visited);
            }
        }
    }

    // Button templates always name a font, also for buttons that only show a picture.
    private static bool IsWithoutText(XElement? control) =>
        control?.Name.LocalName is "ButtonDef" or "CheckBoxDef" && string.IsNullOrWhiteSpace(control.Element("Label")?.Value);
}

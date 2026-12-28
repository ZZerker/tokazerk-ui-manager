using System.Xml.Linq;
using DaocUiForge.Core.Reference;

namespace TokaZerkUIConfig.Infrastructure;

public static class PreviewValues
{
    private const string HALF_TYPED_MESSAGE = "GUILD: anyone up for a group at the mile ga|";

    public static ReferenceData Samples { get; } = CreateSamples();

    public static IReadOnlySet<string> FindAdapters(XElement window) =>
        window.Descendants()
            .Where(node => !node.HasElements && node.Name.LocalName.Contains("Adapter", StringComparison.OrdinalIgnoreCase))
            .Select(node => node.Value.Trim().ToLowerInvariant())
            .ToHashSet();

    private static ReferenceData CreateSamples()
    {
        var typed = new Dictionary<string, string> { ["chat_entry"] = HALF_TYPED_MESSAGE };
        return ReferenceData.Default.With(typed, null, typed);
    }
}

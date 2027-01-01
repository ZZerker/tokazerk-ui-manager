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
        // One member for each effect, so that every status symbol is shown: mez, disease, poison, nearsight, stun, root.
        var statuses = new Dictionary<string, string>
        {
            ["group_status1"] = "1",
            ["group_status2"] = "2",
            ["group_status3"] = "3",
            ["group_status4"] = "4",
            ["group_status5"] = "7",
            ["group_status7"] = "8",
        };
        var typed = new Dictionary<string, string> { ["chat_entry"] = HALF_TYPED_MESSAGE };
        return ReferenceData.Default.With(typed, null, typed).With(statuses);
    }
}

using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class GameViewLoader
{
    private const string PLAYER_TEMPLATE = "player_location2";
    private const string FOUR_K_PLAYER_TEMPLATE = "player_location2_1x";

    // Always a new context, so that the open view can keep drawing with the old one until this one is ready.
    public Task<RenderContext> LoadAsync(string customPath, FontSettings fonts, VariantSelection variants, CancellationToken ct) =>
        Task.Run(
            () =>
            {
                var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(customPath));
                var package = PreviewPackage.Load(path);
                ct.ThrowIfCancellationRequested();
                PreviewPackage.ApplyVariants(package, path, variants);
                PreviewPackage.ApplyFontSettings(package, fonts);
                AddPlayers(package);
                ct.ThrowIfCancellationRequested();
                return PreviewPackage.CreateContext(package);
            },
            ct);

    public void ApplyFonts(RenderContext context, FontSettings fonts) => PreviewPackage.ApplyFontSettings(context.Package, fonts);

    public static UiSize SizeOf(RenderContext context) => PreviewPackage.SizeOf(context.Package);

    private static void AddPlayers(Package package)
    {
        var template = PreviewPackage.SizeOf(package) == UiSize.FourK ? FOUR_K_PLAYER_TEMPLATE : PLAYER_TEMPLATE;
        foreach (var placed in SceneLayout.Windows)
        {
            var window = package.Windows.Find(window => string.Equals(window.Id, placed.WindowId, StringComparison.OrdinalIgnoreCase));
            if (placed.Player is { } player)
            {
                window?.Node.Add(new XElement(
                    "ImageAreaDef",
                    new XElement("Position", new XElement("X", player.X), new XElement("Y", player.Y)),
                    new XElement("TemplateName", template)));
            }
        }
    }
}

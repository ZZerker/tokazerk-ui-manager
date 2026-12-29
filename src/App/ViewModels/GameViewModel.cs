using DaocUiForge.Core.Render;
using TokaZerkUIConfig.App.GameView;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed class GameViewModel(FontsViewModel options, GameViewLoader loader)
{
    // The installed files or the options are different.
    public event EventHandler? Changed;

    public event EventHandler? FontsChanged;

    internal bool IsEnabled => options.IsEnabled && options.CustomPath is not null;

    internal FontSettings Fonts => options.Current;

    internal VariantSelection Variants => options.WindowOptions.Selection;

    // Kept here, because the view is created again each time the section is opened.
    internal GameWindowStack Stack { get; } = new();

    internal VariantSelection ArrangedVariants { get; set; } = new();

    internal int ArrangedScale { get; set; } = 1;

    internal int SceneIndex { get; set; }

    internal bool ShowsFourthBar { get; set; }

    public void Reload() => this.Changed?.Invoke(this, EventArgs.Empty);

    public void RefreshFonts() => this.FontsChanged?.Invoke(this, EventArgs.Empty);

    public Task<RenderContext> LoadAsync(VariantSelection variants, CancellationToken ct) =>
        options.CustomPath is { } path
            ? loader.LoadAsync(path, this.Fonts, variants, ct)
            : Task.FromException<RenderContext>(new InvalidOperationException("No UI is selected."));

    public void ApplyFonts(RenderContext context) => loader.ApplyFonts(context, this.Fonts);
}

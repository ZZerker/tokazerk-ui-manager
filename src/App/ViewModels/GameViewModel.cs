using DaocUiForge.Core.Render;
using TokaZerkUIConfig.App.GameView;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed class GameViewModel : SectionViewModel
{
    private readonly FontsViewModel fonts;
    private readonly GameViewLoader loader;

    public GameViewModel(FontsViewModel fonts, GameViewLoader loader)
    {
        this.fonts = fonts;
        this.loader = loader;
        this.IsEnabled = false;
        fonts.PreviewChanged += (_, _) => this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public override string Title => "Game view";

    // The installed files, the fonts or the options are different.
    public event EventHandler? Changed;

    // Kept here, because the view is created again each time the section is opened.
    internal GameWindowStack Stack { get; } = new();

    internal int SceneIndex { get; set; }

    internal bool ShowsFourthBar { get; set; }

    public Task<RenderContext> LoadAsync(CancellationToken ct) =>
        this.fonts.CustomPath is { } path
            ? this.loader.LoadAsync(path, this.fonts.Current, this.fonts.WindowOptions.Selection, ct)
            : Task.FromException<RenderContext>(new InvalidOperationException("No UI is selected."));
}

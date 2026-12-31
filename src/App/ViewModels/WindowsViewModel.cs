using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class WindowsViewModel : SectionViewModel
{
    private ServerKind server = ServerKind.Unknown;

    public WindowsViewModel()
    {
        this.IsEnabled = false;
        this.Options = VariantTable.Selectable.Select(variant => new VariantOptionViewModel(variant)).ToArray();
        foreach (var option in this.Options)
        {
            option.SelectionChanged += this.OnOptionChanged;
        }
    }

    public override string Title => "Windows";

    public IReadOnlyList<VariantOptionViewModel> Options { get; }

    public VariantSelection Selection =>
        this.Options.Aggregate(new VariantSelection().For(this.server), (selection, option) => selection.With(option.Kind, option.SelectedId));

    public event EventHandler? SelectionChanged;

    [ObservableProperty]
    private string? error;

    public void Load(CurrentState state, ServerKind server)
    {
        this.server = server;
        foreach (var option in this.Options)
        {
            option.Load(state.Settings.Variants.Get(option.Kind), state.MissingChoices);
        }

        this.ShowHints();
        this.Error = state.SettingsError;
    }

    private void OnOptionChanged(object? sender, EventArgs e)
    {
        this.ShowHints();
        this.SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowHints()
    {
        var selection = this.Selection;
        var isColourBlind = selection.ColourBlind == VariantTable.COLOUR_BLIND_ON_ID;
        foreach (var option in this.Options)
        {
            option.ShowColourBlindMode(isColourBlind);
        }

        // The purple choices below are replaced then.
        if (isColourBlind)
        {
            return;
        }

        var isPurpleBesideSquareBars = selection is { FloatingBars: VariantTable.SQUARE_BARS_ID, TargetWindow: VariantTable.PURPLE_TARGET_ID };
        this.Options.Single(option => option.Kind == VariantKind.TargetWindow).Hint =
            isPurpleBesideSquareBars ? "The purple target window is only available with round ends." : null;

        var isPurpleSummaryBesideSquareBars = selection is
        {
            FloatingBars: VariantTable.SQUARE_BARS_ID,
            Summary: VariantTable.PURPLE_SUMMARY_ID or VariantTable.PURPLE_COMPACT_SUMMARY_ID,
        };
        this.Options.Single(option => option.Kind == VariantKind.Summary).Hint =
            isPurpleSummaryBesideSquareBars ? "With a purple target this window is only available with round ends." : null;
    }
}

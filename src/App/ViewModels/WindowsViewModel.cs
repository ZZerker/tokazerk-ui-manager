using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class WindowsViewModel : SectionViewModel
{
    private const string ROUND_PURPLE_TARGET_HINT = "The purple target window is only available with round ends.";

    public WindowsViewModel()
    {
        this.IsEnabled = false;
        this.Options = VariantTable.All
            .Select(variant => new WindowOptionViewModel(variant, TitleOf(variant.Kind), this.OnSelectionChanged))
            .ToArray();
    }

    public override string Title => "Windows";

    public IReadOnlyList<WindowOptionViewModel> Options { get; }

    public VariantSelection Selection =>
        this.Options.Aggregate(new VariantSelection(), (selection, option) => selection.With(option.Kind, option.SelectedId));

    public event EventHandler<VariantKind>? SelectionChanged;

    [ObservableProperty]
    private string? error;

    public void Load(CurrentState state)
    {
        foreach (var option in this.Options)
        {
            option.Select(state.Settings.Variants.Get(option.Kind));
        }

        this.RefreshHints();
        this.Error = state.SettingsError;
    }

    private static string TitleOf(VariantKind kind) => kind switch
    {
        VariantKind.FloatingBars => "Floating bars",
        VariantKind.TargetWindow => "Target window",
        VariantKind.SummaryWindow => "Summary window",
        VariantKind.NewSummaryWindow => "New summary window",
        VariantKind.Performance => "Performance meter",
        VariantKind.RealmWar => "War map",
        VariantKind.RealmWarSymbols => "War map symbols",
        VariantKind.MapPointer => "Map pointer",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private void OnSelectionChanged(VariantKind kind)
    {
        this.RefreshHints();
        this.SelectionChanged?.Invoke(this, kind);
    }

    private void RefreshHints()
    {
        var selection = this.Selection;
        var isRoundPurpleTarget = selection.FloatingBars == VariantTable.SQUARE_BARS_ID
            && selection.TargetWindow == VariantTable.PURPLE_TARGET_ID;
        this.Options.Single(option => option.Kind == VariantKind.TargetWindow).Hint = isRoundPurpleTarget ? ROUND_PURPLE_TARGET_HINT : null;
    }
}

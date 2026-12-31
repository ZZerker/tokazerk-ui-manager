using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class VariantOptionViewModel : ObservableObject
{
    private readonly Variant variant;
    private bool isLoading;

    public VariantOptionViewModel(Variant variant)
    {
        this.variant = variant;
        this.Kind = variant.Kind;
        this.Label = variant.Label;
        this.WindowFiles = variant.WindowFiles;
        this.Choices = variant.Choices
            .Select(choice => new VariantChoiceRowViewModel(choice.Id, choice.Label, this.OnChoiceSelected))
            .ToArray();
    }

    public VariantKind Kind { get; }

    public string Label { get; }

    public IReadOnlyList<string> WindowFiles { get; }

    public IReadOnlyList<VariantChoiceRowViewModel> Choices { get; }

    public string SelectedId { get; private set; } = VariantChoice.DEFAULT_ID;

    public event EventHandler? SelectionChanged;

    [ObservableProperty]
    private string? hint;

    public void Load(string choiceId, IReadOnlySet<(VariantKind Kind, string ChoiceId)> missingChoices)
    {
        this.isLoading = true;
        foreach (var choice in this.Choices)
        {
            choice.IsAvailable = !missingChoices.Contains((this.Kind, choice.Id));
        }

        try
        {
            var selected = this.Choices.FirstOrDefault(choice => choice.Id == choiceId && choice.IsAvailable)
                ?? this.Choices.Single(choice => choice.Id == VariantChoice.DEFAULT_ID);
            selected.IsSelected = true;
        }
        finally
        {
            this.isLoading = false;
        }
    }

    /// <summary>Greys out what colour-blind mode does not have. The selection stays and comes back when the mode is turned off.</summary>
    public void ShowColourBlindMode(bool isOn)
    {
        foreach (var (choice, row) in this.variant.Choices.Zip(this.Choices))
        {
            row.IsBlockedByColourBlindMode = isOn && choice.ColourBlindReplacementId is not null;
        }

        var selected = this.variant.Choices.Single(choice => choice.Id == this.SelectedId);
        this.Hint = selected switch
        {
            _ when !isOn => null,
            _ when this.variant.Default.ColourBlindFolder is not null => "Colour-blind mode uses its own colour here.",
            { ColourBlindReplacementId: { } id } => $"Colour-blind mode uses \"{this.variant.Choices.Single(choice => choice.Id == id).Label}\" instead.",
            _ => null,
        };
    }

    private void OnChoiceSelected(VariantChoiceRowViewModel selected)
    {
        var changed = this.SelectedId != selected.Id;
        this.SelectedId = selected.Id;
        foreach (var choice in this.Choices)
        {
            choice.IsSelected = ReferenceEquals(choice, selected);
        }

        if (changed && !this.isLoading)
        {
            this.SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class VariantOptionViewModel : ObservableObject
{
    private bool isLoading;

    public VariantOptionViewModel(Variant variant)
    {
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

    public void Load(string choiceId)
    {
        this.isLoading = true;
        try
        {
            var selected = this.Choices.FirstOrDefault(choice => choice.Id == choiceId)
                ?? this.Choices.Single(choice => choice.Id == VariantChoice.DEFAULT_ID);
            selected.IsSelected = true;
        }
        finally
        {
            this.isLoading = false;
        }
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

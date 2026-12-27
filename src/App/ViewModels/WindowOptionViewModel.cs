using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class WindowOptionViewModel : ObservableObject
{
    private readonly Action<VariantKind> selectionChanged;
    private bool isLoadingSelection;

    public WindowOptionViewModel(Variant variant, string title, Action<VariantKind> selectionChanged)
    {
        this.selectionChanged = selectionChanged;
        this.Kind = variant.Kind;
        this.Title = title;
        this.Choices = variant.Choices
            .Select(choice => new VariantChoiceRowViewModel(choice.Id, choice.Label, variant.Kind.ToString(), this.OnSelected))
            .ToArray();
    }

    public VariantKind Kind { get; }

    public string Title { get; }

    public IReadOnlyList<VariantChoiceRowViewModel> Choices { get; }

    public string SelectedId { get; private set; } = VariantChoice.DEFAULT_ID;

    [ObservableProperty]
    private string? hint;

    public void Select(string choiceId)
    {
        var selected = this.Choices.FirstOrDefault(choice => choice.Id == choiceId)
            ?? this.Choices.Single(choice => choice.Id == VariantChoice.DEFAULT_ID);

        this.isLoadingSelection = true;
        try
        {
            selected.IsSelected = true;
        }
        finally
        {
            this.isLoadingSelection = false;
        }
    }

    private void OnSelected(VariantChoiceRowViewModel selected)
    {
        var changed = this.SelectedId != selected.Id;
        this.SelectedId = selected.Id;

        foreach (var choice in this.Choices)
        {
            choice.IsSelected = ReferenceEquals(choice, selected);
        }

        if (changed && !this.isLoadingSelection)
        {
            this.selectionChanged(this.Kind);
        }
    }
}

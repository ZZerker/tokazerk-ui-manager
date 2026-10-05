using CommunityToolkit.Mvvm.ComponentModel;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class MapPackChoiceViewModel(
    string key,
    string label,
    Action<MapPackChoiceViewModel> selected) : ObservableObject
{
    public string Key { get; } = key;

    public string Label { get; } = label;

    [ObservableProperty]
    private bool isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            selected(this);
        }
    }
}

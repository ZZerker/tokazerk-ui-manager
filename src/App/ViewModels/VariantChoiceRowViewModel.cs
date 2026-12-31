using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class VariantChoiceRowViewModel(
    string id,
    string label,
    Action<VariantChoiceRowViewModel> selectionChanged) : ObservableObject, IDisposable
{
    public string Id { get; } = id;

    public string Label { get; } = label;

    public bool IsDefault => this.Id == VariantChoice.DEFAULT_ID;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect), nameof(ShowsNotColourBlind))]
    private bool isAvailable = true;

    /// <summary>Colour-blind mode is on and has no version of this choice.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect), nameof(ShowsNotColourBlind))]
    private bool isBlockedByColourBlindMode;

    public bool CanSelect => this.IsAvailable && !this.IsBlockedByColourBlindMode;

    public bool ShowsNotColourBlind => this.IsAvailable && this.IsBlockedByColourBlindMode;

    [ObservableProperty]
    private Bitmap? thumbnail;

    [ObservableProperty]
    private string? error;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            selectionChanged(this);
        }
    }

    public void ReplaceThumbnail(Bitmap? bitmap)
    {
        var previous = this.Thumbnail;
        this.Thumbnail = bitmap;
        previous?.Dispose();
    }

    public void Dispose()
    {
        this.Thumbnail?.Dispose();
        this.Thumbnail = null;
    }
}

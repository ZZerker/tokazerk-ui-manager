using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class FontsViewModel : SectionViewModel
{
    private bool loading;
    private string? loadError;
    private string? tierOrderMessage;
    private string? applyError;

    public FontsViewModel(GameViewLoader gameViewLoader, WindowsViewModel windowOptions)
    {
        this.WindowOptions = windowOptions;
        this.GameView = new GameViewModel(this, gameViewLoader);
        this.IsEnabled = false;
        windowOptions.SelectionChanged += (_, _) => this.GameView.Reload();

        this.Tiers =
        [
            new FontTierRowViewModel(FontTier.Small, "Small, chat", this.OnRowChanged),
            new FontTierRowViewModel(FontTier.Medium, "Medium", this.OnRowChanged),
            new FontTierRowViewModel(FontTier.Large, "Large", this.OnRowChanged)
        ];
    }

    public override string Title => "Fonts & Windows";

    public IReadOnlyList<FontTierRowViewModel> Tiers { get; }

    public WindowsViewModel WindowOptions { get; }

    public GameViewModel GameView { get; }

    public event EventHandler? SelectionChanged;

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private string? customPath;

    public FontSettings Current
    {
        get
        {
            var settings = FontSettings.Default;
            foreach (var row in this.Tiers)
            {
                settings = settings.With(row.Tier, row.Px);
            }

            return settings.WithLinkedTiers();
        }
    }

    public void Load(string customPath, CurrentState state)
    {
        this.CustomPath = customPath;
        var fonts = state.FontsInXml ?? state.Settings.Fonts;

        this.loading = true;
        foreach (var row in this.Tiers)
        {
            row.SetPx(fonts.Get(row.Tier));
        }

        this.loading = false;

        string?[] loadErrors = [state.SettingsError, state.FontError];
        var loadError = string.Join(Environment.NewLine, loadErrors.Where(error => error is not null));
        this.loadError = loadError.Length == 0 ? null : loadError;
        this.Validate();
        this.GameView.Reload();
    }

    [RelayCommand]
    private void ResetFonts()
    {
        this.loading = true;
        try
        {
            foreach (var row in this.Tiers)
            {
                row.SetPx(FontTierInfo.DefaultPx(row.Tier));
            }
        }
        finally
        {
            this.loading = false;
        }

        this.OnRowChanged();
    }

    private void OnRowChanged()
    {
        if (this.loading)
        {
            return;
        }

        this.Validate();
        this.GameView.RefreshFonts();
        this.SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetApplyError(string? message)
    {
        this.applyError = message;
        this.RefreshError();
    }

    private void Validate()
    {
        var warnings = this.Current.Validate();

        foreach (var row in this.Tiers)
        {
            row.Warning = null;
            row.IsError = false;
        }

        this.tierOrderMessage = null;

        foreach (var warning in warnings)
        {
            if (warning.Tier is null)
            {
                this.tierOrderMessage = warning.Message;
                continue;
            }

            var row = this.Tiers.FirstOrDefault(r => r.Tier == warning.Tier);
            if (row is null)
            {
                continue;
            }

            if (row.Warning is null || (warning.IsError && !row.IsError))
            {
                row.Warning = warning.Message;
                row.IsError = warning.IsError;
            }
        }

        this.RefreshError();
    }

    private void RefreshError()
    {
        string?[] messages = [this.loadError, this.tierOrderMessage, this.applyError];
        var text = string.Join(Environment.NewLine, messages.Where(m => m is not null));
        this.Error = text.Length == 0 ? null : text;
    }
}

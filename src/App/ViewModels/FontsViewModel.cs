using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class FontsViewModel : SectionViewModel
{
    private const int RENDER_DEBOUNCE_MS = 150;

    private readonly IUiPreviewRenderer previewRenderer;
    private bool loading;
    private string? loadError;
    private string? tierOrderMessage;
    private string? renderError;
    private string? applyError;
    private CancellationTokenSource? renderCts;

    public FontsViewModel(IUiPreviewRenderer previewRenderer, WindowsViewModel windowOptions)
    {
        this.previewRenderer = previewRenderer;
        this.WindowOptions = windowOptions;
        this.IsEnabled = false;
        windowOptions.SelectionChanged += (_, kind) =>
        {
            this.ShowWindowOf(kind);
            this.RefreshPreview();
        };

        this.Tiers =
        [
            new FontTierRowViewModel(FontTier.Small, "Small", this.OnRowChanged),
            new FontTierRowViewModel(FontTier.Medium, "Medium", this.OnRowChanged),
            new FontTierRowViewModel(FontTier.Large, "Large", this.OnRowChanged),
            new FontTierRowViewModel(FontTier.ChatSmall, "Chat", this.OnRowChanged)
        ];
    }

    public override string Title => "Fonts & Windows";

    public IReadOnlyList<FontTierRowViewModel> Tiers { get; }

    public WindowsViewModel WindowOptions { get; }

    public event EventHandler? SelectionChanged;

    // The installed files, the fonts or the options are different.
    public event EventHandler? PreviewChanged;

    public VariantSelection Variants => this.WindowOptions.Selection;

    public IReadOnlyList<PreviewWindow> PreviewWindowChoices => PreviewWindows.All;

    [ObservableProperty]
    private PreviewWindow selectedPreviewWindow = PreviewWindows.All[0];

    [ObservableProperty]
    private Bitmap? preview;

    partial void OnSelectedPreviewWindowChanged(PreviewWindow value) => this.RequestRender(0);

    private void ShowWindowOf(VariantKind kind)
    {
        var windows = PreviewWindows.For(kind);
        if (!windows.Contains(this.SelectedPreviewWindow))
        {
            this.SelectedPreviewWindow = windows[0];
        }
    }

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private bool isRendering;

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
        this.RefreshPreview();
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
        this.RefreshPreview();
        this.SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ReloadPreviewAsync()
    {
        await Task.Run(this.previewRenderer.Invalidate);
        this.RequestRender(0);
        this.PreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshPreview()
    {
        this.RequestRender();
        this.PreviewChanged?.Invoke(this, EventArgs.Empty);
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
        string?[] messages = [this.loadError, this.tierOrderMessage, this.renderError, this.applyError];
        var text = string.Join(Environment.NewLine, messages.Where(m => m is not null));
        this.Error = text.Length == 0 ? null : text;
    }

    private void RequestRender(int delayMs = RENDER_DEBOUNCE_MS)
    {
        this.renderCts?.Cancel();
        this.renderCts?.Dispose();
        var cts = new CancellationTokenSource();
        this.renderCts = cts;
        _ = this.RenderAsync(delayMs, cts.Token);
    }

    private async Task RenderAsync(int delayMs, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delayMs, ct);

            if (this.CustomPath is null)
            {
                return;
            }

            this.IsRendering = true;

            var fonts = this.Current;
            var variants = this.Variants;
            var windowId = this.SelectedPreviewWindow.WindowId;

            var image = await this.previewRenderer.RenderAsync(this.CustomPath, windowId, fonts, variants, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var previous = this.Preview;
            this.Preview = ToBitmap(image.PngBytes);
            previous?.Dispose();

            this.renderError = null;
            this.RefreshError();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
            {
                // The picture of another window would be misleading.
                var previous = this.Preview;
                this.Preview = null;
                previous?.Dispose();
                this.renderError = ex.Message;
                this.RefreshError();
            }
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                this.IsRendering = false;
            }
        }
    }

    private static Bitmap ToBitmap(byte[] pngBytes)
    {
        using var stream = new MemoryStream(pngBytes);
        return new Bitmap(stream);
    }
}

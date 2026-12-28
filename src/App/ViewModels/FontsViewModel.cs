using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class FontsViewModel : SectionViewModel
{
    private const int RENDER_DEBOUNCE_MS = 150;

    private static readonly Uri SceneBackgroundUri = new("avares://TokaZerkUIManager/Assets/scene_background.jpg");

    private readonly IUiPreviewRenderer previewRenderer;
    private IReadOnlyList<SceneWindowBounds> sceneBounds = [];
    private bool loading;
    private bool playing;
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
        windowOptions.SelectionChanged += (_, _) => this.RefreshPreview();

        if (AssetLoader.Exists(SceneBackgroundUri))
        {
            using var stream = AssetLoader.Open(SceneBackgroundUri);
            this.SceneBackground = new Bitmap(stream);
        }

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

    public event EventHandler? SelectionChanged;

    public event EventHandler? PreviewChanged;

    public int SceneWidth => SceneLayout.WIDTH;

    public int SceneHeight => SceneLayout.HEIGHT;

    public Bitmap? SceneBackground { get; }

    [ObservableProperty]
    private Bitmap? scene;

    [ObservableProperty]
    private IReadOnlyList<WindowFontLabel> fontLabels = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsZoomed))]
    private string? zoomedWindowId;

    [ObservableProperty]
    private string? zoomedLabel;

    [ObservableProperty]
    private Bitmap? zoomedPreview;

    public bool IsZoomed => this.ZoomedWindowId is not null;

    public void ZoomAt(double x, double y)
    {
        var hit = this.sceneBounds.LastOrDefault(b => x >= b.X && x < b.X + b.Width && y >= b.Y && y < b.Y + b.Height);
        if (hit is null)
        {
            return;
        }

        this.ZoomedWindowId = hit.WindowId;
        this.ZoomedLabel = PreviewWindows.All.FirstOrDefault(w => w.WindowId == hit.WindowId)?.Label ?? hit.WindowId;
        this.RequestRender(0);
    }

    public void CloseZoom()
    {
        this.ZoomedWindowId = null;
        this.ZoomedLabel = null;
        var old = this.ZoomedPreview;
        this.ZoomedPreview = null;
        old?.Dispose();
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
            var variants = this.WindowOptions.Selection;
            var zoomId = this.ZoomedWindowId;

            var sceneResult = await this.previewRenderer.RenderSceneAsync(this.CustomPath, fonts, variants, ct);
            PreviewImage? zoomResult = null;
            if (zoomId is not null)
            {
                zoomResult = await this.previewRenderer.RenderAsync(this.CustomPath, zoomId, fonts, variants, ct);
            }

            if (ct.IsCancellationRequested)
            {
                return;
            }

            this.sceneBounds = sceneResult.Windows;
            this.FontLabels = WindowFontLabel.For(sceneResult.Windows, fonts);
            var oldScene = this.Scene;
            this.Scene = ToBitmap(sceneResult.PngBytes);
            oldScene?.Dispose();

            this.ShowZoom(zoomId, zoomResult);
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

    public async Task PlayAsync(TimeSpan elapsed)
    {
        if (this.playing || this.IsRendering || this.Scene is null || this.CustomPath is not { } path || this.renderCts is not { } cts)
        {
            return;
        }

        this.playing = true;
        var ct = cts.Token;
        try
        {
            var frame = await this.previewRenderer.PlaySceneAsync(elapsed, ct);
            var zoomId = this.ZoomedWindowId;
            PreviewImage? zoomResult = null;
            if (zoomId is not null && !ct.IsCancellationRequested)
            {
                zoomResult = await this.previewRenderer.RenderAsync(path, zoomId, this.Current, this.WindowOptions.Selection, ct);
            }

            if (ct.IsCancellationRequested)
            {
                return;
            }

            if (frame is not null)
            {
                var oldScene = this.Scene;
                this.Scene = ToBitmap(frame);
                oldScene?.Dispose();
            }

            this.ShowZoom(zoomId, zoomResult);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
            {
                this.renderError = ex.Message;
                this.RefreshError();
            }
        }
        finally
        {
            this.playing = false;
        }
    }

    private void ShowZoom(string? windowId, PreviewImage? image)
    {
        if (image is null || this.ZoomedWindowId != windowId)
        {
            return;
        }

        var old = this.ZoomedPreview;
        this.ZoomedPreview = ToBitmap(image.PngBytes);
        old?.Dispose();
    }

    private static WriteableBitmap ToBitmap(SceneFrame frame)
    {
        var bitmap = new WriteableBitmap(new PixelSize(frame.Width, frame.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var target = bitmap.Lock();
        var rowBytes = frame.Width * 4;
        for (var row = 0; row < frame.Height; row++)
        {
            Marshal.Copy(frame.PremultipliedBgra, row * rowBytes, target.Address + (row * target.RowBytes), rowBytes);
        }

        return bitmap;
    }

    private static Bitmap ToBitmap(byte[] pngBytes)
    {
        using var stream = new MemoryStream(pngBytes);
        return new Bitmap(stream);
    }
}

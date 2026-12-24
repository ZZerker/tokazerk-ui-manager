using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class MapsViewModel : SectionViewModel, IDisposable
{
    private const string PREVIEW_FILE_NAME = "z000.dds";
    private const string LABELS_KEY = "labels";
    private const string NO_LABELS_KEY = "nolabels";

    private readonly IMapThumbnailSource thumbnailSource;
    private readonly IMapPreviewSource previewSource;
    private readonly IMapPackStore mapPackStore;
    private IReadOnlyDictionary<string, byte[]>? previews;
    private string customPath = string.Empty;
    private int previewRevision;
    private bool isLoadingSelection;

    public MapsViewModel(IMapThumbnailSource thumbnailSource, IMapPreviewSource previewSource, IMapPackStore mapPackStore)
    {
        this.mapPackStore = mapPackStore;
        this.thumbnailSource = thumbnailSource;
        this.previewSource = previewSource;
        this.IsEnabled = false;
        this.SizeChoices = MapPackTable.Sizes
            .Select(size => new MapPackChoiceViewModel(
                size.ToString(CultureInfo.InvariantCulture),
                size == MapPack.Default.Size ? $"{size} px (default)" : $"{size} px",
                this.OnSizeSelected))
            .ToArray();
        this.LabelChoices =
        [
            new MapPackChoiceViewModel(LABELS_KEY, "With labels", this.OnLabelsSelected),
            new MapPackChoiceViewModel(NO_LABELS_KEY, "Without labels", this.OnLabelsSelected),
        ];
        this.WarMapChoices =
        [
            new MapPackChoiceViewModel(LABELS_KEY, "With zone names (default)", _ => this.OnWarMapsSelected(true)),
            new MapPackChoiceViewModel(NO_LABELS_KEY, "Without zone names", _ => this.OnWarMapsSelected(false)),
        ];
        this.SelectPack(MapPack.Default);
        this.SelectWarMaps(new WarMapSet(UiSettings.Default.Variants.WarMapZoneNames));
    }

    public override string Title => "Maps";

    public IReadOnlyList<MapPackChoiceViewModel> SizeChoices { get; }

    public IReadOnlyList<MapPackChoiceViewModel> LabelChoices { get; }

    public IReadOnlyList<MapPackChoiceViewModel> WarMapChoices { get; }

    public MapPack SelectedPack { get; private set; } = MapPack.Default;

    public WarMapSet SelectedWarMaps { get; private set; }

    public event EventHandler? SelectionChanged;

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private Bitmap? preview;

    [ObservableProperty]
    private bool isPreviewUnavailable;

    [ObservableProperty]
    private bool isApplying;

    [ObservableProperty]
    private double applyProgress;

    public async Task LoadAsync(string customPath, ServerKind server, CurrentState state, CancellationToken ct)
    {
        this.customPath = customPath;
        this.SelectPack(MapPack.FromSetting(state.Settings.Variants.MapSize));
        this.SelectWarMaps(new WarMapSet(state.Settings.Variants.WarMapZoneNames));
        this.Error = state.SettingsError;

        this.IsLoading = true;
        try
        {
            try
            {
                this.previews = await this.previewSource.LoadAsync(server, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                this.previews = null;
            }

            await this.RefreshPreviewAsync(ct);
        }
        finally
        {
            this.IsLoading = false;
        }
    }

    public void Dispose()
    {
        this.Preview?.Dispose();
        this.Preview = null;
    }

    private async Task RefreshPreviewAsync(CancellationToken ct)
    {
        var revision = ++this.previewRevision;
        var pack = this.SelectedPack;

        byte[]? pngBytes = null;
        if (this.previews is not null && this.previews.TryGetValue(pack.Id, out var remote))
        {
            pngBytes = remote;
        }
        else if (this.customPath.Length > 0)
        {
            try
            {
                var installed = await this.mapPackStore.ReadInstalledAsync(this.customPath, ct);
                var mapsFolder = this.mapPackStore.FindMapsFolder(this.customPath);
                if (installed?.PackId == pack.Id && mapsFolder is not null)
                {
                    pngBytes = await this.thumbnailSource.LoadPngAsync(Path.Combine(mapsFolder, PREVIEW_FILE_NAME), ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                pngBytes = null;
            }
        }

        if (revision != this.previewRevision)
        {
            return;
        }

        var previous = this.Preview;
        if (pngBytes is null)
        {
            this.Preview = null;
        }
        else
        {
            using var stream = new MemoryStream(pngBytes, writable: false);
            this.Preview = new Bitmap(stream);
        }

        this.IsPreviewUnavailable = pngBytes is null;
        previous?.Dispose();
    }

    private void OnSizeSelected(MapPackChoiceViewModel selected)
    {
        var size = int.Parse(selected.Key, CultureInfo.InvariantCulture);
        this.OnPackChanged(this.SelectedPack with { Size = size });
    }

    private void OnLabelsSelected(MapPackChoiceViewModel selected) =>
        this.OnPackChanged(this.SelectedPack with { Labels = selected.Key == LABELS_KEY });

    private async void OnPackChanged(MapPack pack)
    {
        if (this.isLoadingSelection || pack == this.SelectedPack)
        {
            return;
        }

        this.SelectedPack = pack;
        this.SelectionChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            await this.RefreshPreviewAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            this.IsPreviewUnavailable = true;
        }
    }

    private void OnWarMapsSelected(bool zoneNames)
    {
        if (this.isLoadingSelection || this.SelectedWarMaps.ZoneNames == zoneNames)
        {
            return;
        }

        this.SelectedWarMaps = new WarMapSet(zoneNames);
        this.SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SelectWarMaps(WarMapSet warMaps)
    {
        this.isLoadingSelection = true;
        try
        {
            this.SelectedWarMaps = warMaps;
            foreach (var choice in this.WarMapChoices)
            {
                choice.IsSelected = choice.Key == warMaps.Id;
            }
        }
        finally
        {
            this.isLoadingSelection = false;
        }
    }

    private void SelectPack(MapPack pack)
    {
        this.isLoadingSelection = true;
        try
        {
            this.SelectedPack = pack;
            var sizeKey = pack.Size.ToString(CultureInfo.InvariantCulture);
            foreach (var choice in this.SizeChoices)
            {
                choice.IsSelected = choice.Key == sizeKey;
            }

            var labelsKey = pack.Labels ? LABELS_KEY : NO_LABELS_KEY;
            foreach (var choice in this.LabelChoices)
            {
                choice.IsSelected = choice.Key == labelsKey;
            }
        }
        finally
        {
            this.isLoadingSelection = false;
        }
    }
}

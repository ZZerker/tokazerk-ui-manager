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
                SizeLabel(size, ServerKind.Unknown),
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
    [NotifyPropertyChangedFor(nameof(IsSizeChoiceOffered))]
    private UiSize uiSize;

    public bool IsSizeChoiceOffered => this.UiSize == UiSize.Normal;

    [ObservableProperty]
    private bool isLabelChoiceOffered = true;

    [ObservableProperty]
    private bool isWarMapChoiceOffered = true;

    [ObservableProperty]
    private bool isLauncherOffered;

    [ObservableProperty]
    private bool isLauncherFound;

    [ObservableProperty]
    private bool useMapsInLauncher;

    [ObservableProperty]
    private string launcherText = string.Empty;

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private Bitmap? preview;

    [ObservableProperty]
    private bool isPreviewUnavailable;

    public async Task LoadAsync(string customPath, ServerKind server, CurrentState state, CancellationToken ct)
    {
        this.customPath = customPath;
        this.UiSize = state.InstalledUi.Size;
        this.IsWarMapChoiceOffered = WarMapSet.IsDownloadedFor(server);
        this.IsLabelChoiceOffered = MapPack.HasLabels(server);
        foreach (var choice in this.SizeChoices)
        {
            choice.Label = SizeLabel(int.Parse(choice.Key, CultureInfo.InvariantCulture), server);
        }

        this.SelectPack(MapPack.FromSetting(state.Settings.Variants.MapSize).For(server));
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

    public void LoadLauncher(LauncherMaps? launcher, bool useMapsInLauncher, bool isOffered)
    {
        this.IsLauncherOffered = isOffered;
        this.isLoadingSelection = true;
        this.UseMapsInLauncher = useMapsInLauncher;
        this.isLoadingSelection = false;
        this.ShowLauncher(launcher);
    }

    public void ShowLauncher(LauncherMaps? launcher)
    {
        this.IsLauncherFound = launcher is not null;
        this.LauncherText = launcher switch
        {
            null => "The Eden launcher was not found.",
            { InstalledTag: { } tag } => $"Our maps {tag} are installed in the launcher.",
            _ => "The launcher shows its own maps.",
        };
    }

    partial void OnUseMapsInLauncherChanged(bool value)
    {
        if (!this.isLoadingSelection)
        {
            this.SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        this.Preview?.Dispose();
        this.Preview = null;
    }

    public async Task RefreshPreviewAsync(CancellationToken ct)
    {
        var revision = ++this.previewRevision;
        var pack = this.SelectedPack.For(this.UiSize);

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

    private static string SizeLabel(int size, ServerKind server) =>
        $"{size} px, {MapPackTable.ApproximateMegabytes(size, server)} MB{(size == MapPack.Default.Size ? " (default)" : string.Empty)}";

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

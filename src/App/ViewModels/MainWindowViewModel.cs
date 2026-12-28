using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App.ViewModels;

public partial class MainWindowViewModel(
    InstallViewModel install,
    MapsViewModel maps,
    FontsViewModel fonts,
    GameViewModel gameView,
    WindowsViewModel windows,
    LoadCurrentState loadCurrentState,
    ApplyVariant applyVariant,
    ApplyMapPack applyMapPack,
    ApplyWarMaps applyWarMaps,
    ApplyLauncherMaps applyLauncherMaps,
    ApplyFontSettings applyFontSettings,
    IToolConfigStore toolConfigStore) : ObservableObject
{
    private const string LOADING_TEXT = "Loading...";

    private int selectionRevision;
    private bool selectionEventsSubscribed;
    private readonly SemaphoreSlim toolConfigLock = new(1, 1);
    private ToolConfig toolConfig = ToolConfig.Default;
    private CancellationTokenSource? runningDownload;

    [ObservableProperty]
    private SectionViewModel selected = install;

    [ObservableProperty]
    private string? installPath;

    [ObservableProperty]
    private string statusText = "No custom UI is installed";

    [ObservableProperty]
    private string lockedText = LOADING_TEXT;

    [ObservableProperty]
    private string windowTitle = ManagerTitle;

    private static string ManagerTitle => $"TokaZerk UI Manager {AppVersion.Display}";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private bool hasUnsavedChanges;

    [ObservableProperty]
    private AvailableUpdates? updates;

    [ObservableProperty]
    private string? applyProblem;

    [ObservableProperty]
    private bool isDownloadingMaps;

    [ObservableProperty]
    private string mapDownloadText = string.Empty;

    [ObservableProperty]
    private double mapDownloadProgress;

    [ObservableProperty]
    private bool isMapDownloadOpenEnded;

    [ObservableProperty]
    private bool canCancelDownload;

    public InstallViewModel Install => install;

    public IReadOnlyList<SectionViewModel> Sections { get; } = [install, maps, fonts, gameView];

    private ServerKind SelectedServer => install.SelectedInstall?.Server ?? ServerKind.Unknown;

    private bool IsEdenLauncherOffered => OperatingSystem.IsWindows() && this.SelectedServer != ServerKind.Blackthorn;

    public async Task InitializeAsync(CancellationToken ct)
    {
        this.SubscribeToSelectionChanges();
        await this.LoadToolConfigAsync(ct);
        var updateCheck = install.CheckForUpdatesAsync();

        await install.DetectAsync(ct);
        this.InstallPath = install.SelectedInstall?.CustomPath;

        if (install.SelectedInstall is null)
        {
            await this.RefreshSectionsAsync(ct);
        }

        await updateCheck;
        if (AppRestart.CanUpdateItself && install.UpdateToolCommand.CanExecute(null))
        {
            await install.UpdateToolCommand.ExecuteAsync(null);
            if (install.IsUpdatingTool)
            {
                return;
            }
        }

        var updates = await install.FindUpdatesAsync(ct) ?? AvailableUpdates.None;
        if (this.toolConfig.UseMapsInLauncher && this.IsEdenLauncherOffered)
        {
            updates = updates with { LauncherMaps = await applyLauncherMaps.FindUpdateAsync(ct) };
        }

        this.Updates = updates.Any && !install.IsInstalling && !install.IsApplyingChanges ? updates : null;
    }

    [RelayCommand]
    private async Task UpdateNowAsync()
    {
        var updates = this.Updates;
        this.Updates = null;
        this.Selected = install;
        if (updates is { AnyForTheGame: true })
        {
            await install.StartUpdatesAsync(updates);
        }

        if (updates?.LauncherMaps is not null)
        {
            await this.RunCancellableAsync(this.UpdateLauncherMapsAsync);
        }
    }

    private async Task UpdateLauncherMapsAsync(CancellationToken ct)
    {
        var result = await this.ApplyLauncherMapsAsync(useOurMaps: true, ct);
        this.StatusText = result.Success ? "Our maps are installed in the Eden launcher." : "The launcher maps were not installed.";
        if (!result.Success)
        {
            maps.Error = result.Error;
            this.Selected = maps;
            this.HasUnsavedChanges = maps.IsEnabled;
            this.ApplyProblem = result.Error;
        }
    }

    [RelayCommand]
    private void CloseApplyProblem() => this.ApplyProblem = null;

    [RelayCommand]
    private async Task RetryApplyAsync()
    {
        this.ApplyProblem = null;
        if (this.CanApply())
        {
            await this.ApplyAsync();
        }
    }

    [RelayCommand]
    private void CancelDownload() => this.runningDownload?.Cancel();

    private async Task RunCancellableAsync(Func<CancellationToken, Task> work)
    {
        using var cancellation = new CancellationTokenSource();
        this.runningDownload = cancellation;
        install.IsApplyingChanges = true;
        try
        {
            await work(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            this.StatusText = "Download cancelled. Click Apply to try again, or Reset to keep what you have.";
            this.HasUnsavedChanges = maps.IsEnabled;
        }
        finally
        {
            this.runningDownload = null;
            install.IsApplyingChanges = false;
        }
    }

    [RelayCommand]
    private void UpdateLater()
    {
        this.HasUnsavedChanges |= this.Updates?.LauncherMaps is not null && maps.IsEnabled;
        this.Updates = null;
    }

    private bool CanChange() => this.HasUnsavedChanges && !install.IsInstalling;

    private bool CanApply() => this.CanChange() && maps.IsEnabled;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (this.InstallPath is { } customPath && maps.IsEnabled)
        {
            await this.RunCancellableAsync(ct => this.ApplyChangesAsync(customPath, ct));
        }
    }

    private async Task ApplyChangesAsync(string customPath, CancellationToken ct)
    {
        var appliedSelectionRevision = this.selectionRevision;
        var mapPack = maps.SelectedPack;
        var warMaps = maps.SelectedWarMaps;
        var useMapsInLauncher = maps.UseMapsInLauncher;
        var windowSelection = windows.Selection;

        var fontResult = await applyFontSettings.ExecuteAsync(customPath, fonts.Current, ct);
        fonts.SetApplyError(fontResult.Success ? null : fontResult.Error ?? "Could not apply the font sizes");

        var windowResults = new List<ApplyResult>();
        foreach (var variant in VariantTable.All)
        {
            windowResults.Add(await applyVariant.ExecuteAsync(customPath, variant.Kind, windowSelection.Get(variant.Kind), ct));
        }

        var (mapResult, warMapResult) = await this.ApplyMapsAsync(customPath, mapPack, warMaps, ct);
        var launcherResult = maps.IsLauncherFound ? await this.ApplyLauncherMapsAsync(useMapsInLauncher, ct) : ApplyResult.Ok();

        var mapErrors = new[] { mapResult, warMapResult, launcherResult }
            .Where(result => !result.Success)
            .Select(result => result.Error ?? "Could not apply the maps");
        var mapError = string.Join(Environment.NewLine, mapErrors);
        maps.Error = mapError.Length == 0 ? null : mapError;

        var windowErrors = windowResults
            .Where(result => !result.Success)
            .Select(result => result.Error ?? "Could not apply the window selection")
            .Distinct();
        var windowError = string.Join(Environment.NewLine, windowErrors);
        windows.Error = windowError.Length == 0 ? null : windowError;

        ApplyResult[] results = [fontResult, .. windowResults, mapResult, warMapResult, launcherResult];
        var isFailed = results.Any(result => !result.Success);
        this.HasUnsavedChanges = appliedSelectionRevision != this.selectionRevision || isFailed;
        this.StatusText = isFailed ? "Not everything was applied." : "Your changes are applied. Restart the game if it is open.";
        this.ApplyProblem = isFailed
            ? string.Join(Environment.NewLine, results.Where(result => !result.Success).Select(result => result.Error ?? "Something could not be applied.").Distinct())
            : null;
    }

    private async Task<(ApplyResult Maps, ApplyResult WarMaps)> ApplyMapsAsync(string customPath, MapPack mapPack, WarMapSet warMaps, CancellationToken ct)
    {
        try
        {
            var mapResult = await this.ShowProgressAsync("maps", progress => applyMapPack.ExecuteAsync(customPath, this.SelectedServer, mapPack, progress, ct));
            var warMapResult = await this.ShowProgressAsync("war maps", progress => applyWarMaps.ExecuteAsync(customPath, this.SelectedServer, warMaps, progress, ct));
            return (mapResult, warMapResult);
        }
        finally
        {
            await maps.RefreshPreviewAsync(CancellationToken.None);
        }
    }

    private async Task<ApplyResult> ApplyLauncherMapsAsync(bool useOurMaps, CancellationToken ct)
    {
        var name = useOurMaps ? "launcher maps" : "original launcher maps";
        var result = await this.ShowProgressAsync(name, progress => applyLauncherMaps.ExecuteAsync(useOurMaps, progress, ct));
        maps.ShowLauncher(await applyLauncherMaps.FindLauncherAsync(CancellationToken.None));
        if (result.Success && this.toolConfig.UseMapsInLauncher != useOurMaps)
        {
            await this.SaveToolConfigAsync(config => config with { UseMapsInLauncher = useOurMaps });
        }

        return result;
    }

    private async Task<ApplyResult> ShowProgressAsync(string name, Func<IProgress<double>, Task<ApplyResult>> work)
    {
        var isRunning = true;
        try
        {
            return await work(new Progress<double>(fraction =>
            {
                // Reports are queued, the last ones can arrive after the work has ended.
                if (isRunning)
                {
                    this.ShowMapDownload(name, fraction);
                }
            }));
        }
        finally
        {
            isRunning = false;
            this.IsDownloadingMaps = false;
        }
    }

    private void ShowMapDownload(string name, double fraction)
    {
        this.MapDownloadProgress = fraction;
        this.IsMapDownloadOpenEnded = fraction is 0 or 1;
        this.CanCancelDownload = fraction < 1;
        this.MapDownloadText = fraction switch
        {
            0 => $"Looking for the {name}...",
            1 => $"Installing the {name}...",
            _ => $"Downloading the {name}, {fraction:P0}",
        };
        this.IsDownloadingMaps = true;
    }

    [RelayCommand(CanExecute = nameof(CanChange))]
    private async Task ResetAsync(CancellationToken ct)
    {
        this.HasUnsavedChanges = false;
        await this.RefreshSectionsAsync(ct);
    }

    private void SubscribeToSelectionChanges()
    {
        if (this.selectionEventsSubscribed)
        {
            return;
        }

        maps.SelectionChanged += this.OnSelectionChanged;
        fonts.SelectionChanged += this.OnSelectionChanged;
        windows.SelectionChanged += this.OnSelectionChanged;
        install.InstallSelected += this.OnInstallSelected;
        install.Installed += this.OnInstalled;
        install.UpdateChannelChanged += this.OnUpdateChannelChanged;
        install.PropertyChanged += this.OnInstallPropertyChanged;
        this.selectionEventsSubscribed = true;
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        this.selectionRevision++;
        this.HasUnsavedChanges = true;
    }

    private async void OnInstallSelected(object? sender, EventArgs e)
    {
        this.InstallPath = install.SelectedInstall?.CustomPath;
        await this.ReloadSectionsAsync();
    }

    private async void OnInstalled(object? sender, EventArgs e) => await this.ReloadSectionsAsync();

    private async Task ReloadSectionsAsync()
    {
        this.HasUnsavedChanges = false;
        try
        {
            await this.RefreshSectionsAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            install.ShowReadError(ex);
        }
    }

    private async void OnUpdateChannelChanged(object? sender, EventArgs e) => await this.SaveToolConfigAsync(config => config with
    {
        UpdateChannel = install.IncludeBetaReleases ? UpdateChannel.Beta : UpdateChannel.Stable
    });

    private async Task SaveToolConfigAsync(Func<ToolConfig, ToolConfig> change)
    {
        this.toolConfig = change(this.toolConfig);

        await this.toolConfigLock.WaitAsync();
        try
        {
            await toolConfigStore.SaveAsync(this.toolConfig, CancellationToken.None);
            install.ConfigError = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            install.ConfigError = "This choice could not be saved, it is lost when you close the tool.";
        }
        finally
        {
            this.toolConfigLock.Release();
        }
    }

    private void OnInstallPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstallViewModel.IsInstalling))
        {
            this.ApplyCommand.NotifyCanExecuteChanged();
            this.ResetCommand.NotifyCanExecuteChanged();
        }
    }

    private async Task LoadToolConfigAsync(CancellationToken ct)
    {
        try
        {
            this.toolConfig = await toolConfigStore.LoadAsync(ct) ?? ToolConfig.For(AppVersion.Current);
            install.ConfigError = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            this.toolConfig = ToolConfig.Default;
            install.ConfigError = "The saved update settings could not be read, stable releases are used.";
        }

        install.LoadToolConfig(this.toolConfig);
        install.IsToolConfigLoaded = true;
    }

    [RelayCommand]
    private void ShowInstallation() => this.Selected = install;

    private async Task RefreshSectionsAsync(CancellationToken ct)
    {
        this.WindowTitle = ManagerTitle;

        var customPath = this.InstallPath;
        if (customPath is null)
        {
            this.DisableConfigurationSections("No game folder chosen");
            return;
        }

        var state = await loadCurrentState.ExecuteAsync(customPath, ct);
        install.Load(state);

        if (state.InstalledUi is { Kind: InstalledUiKind.TokaZerk, Version: not null })
        {
            this.WindowTitle = $"{ManagerTitle} · UI {state.InstalledUi.Version}";
        }

        if (state.IdentityError is not null || state.InstalledUi.Kind != InstalledUiKind.TokaZerk)
        {
            this.DisableConfigurationSections(install.InstalledText);
            return;
        }

        windows.Load(state, this.SelectedServer);
        windows.IsEnabled = true;
        fonts.IsEnabled = true;
        gameView.IsEnabled = true;
        fonts.Load(customPath, state);
        this.LockedText = LOADING_TEXT;
        this.StatusText = customPath;

        var launcher = this.IsEdenLauncherOffered ? await applyLauncherMaps.FindLauncherAsync(ct) : null;
        maps.LoadLauncher(launcher, this.toolConfig.UseMapsInLauncher, this.IsEdenLauncherOffered);
        await maps.LoadAsync(customPath, this.SelectedServer, state, ct);
        maps.IsEnabled = true;
        this.ApplyCommand.NotifyCanExecuteChanged();

        if (state.Settings.Variants.WarMap != VariantTable.WarMapFor(this.SelectedServer))
        {
            this.HasUnsavedChanges = true;
            this.StatusText = $"The installed war map does not fit {this.SelectedServer}. Click Apply to replace it.";
        }
    }

    private void DisableConfigurationSections(string statusText)
    {
        maps.IsEnabled = false;
        fonts.IsEnabled = false;
        gameView.IsEnabled = false;
        windows.IsEnabled = false;
        this.HasUnsavedChanges = false;
        this.Selected = install;
        this.LockedText = "Install the TokaZerk UI first, then you can change this.";
        this.StatusText = statusText;
    }
}

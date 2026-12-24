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
    WindowsViewModel windows,
    LoadCurrentState loadCurrentState,
    ApplyVariant applyVariant,
    ApplyMapPack applyMapPack,
    ApplyWarMaps applyWarMaps,
    ApplyFontSettings applyFontSettings,
    IToolConfigStore toolConfigStore) : ObservableObject
{
    private int selectionRevision;
    private bool selectionEventsSubscribed;
    private readonly SemaphoreSlim toolConfigLock = new(1, 1);
    private ToolConfig toolConfig = ToolConfig.Default;

    [ObservableProperty]
    private SectionViewModel selected = install;

    [ObservableProperty]
    private string? installPath;

    [ObservableProperty]
    private string statusText = "No custom UI is installed";

    [ObservableProperty]
    private string windowTitle = ManagerTitle;

    private static string ManagerTitle => $"TokaZerk UI Manager {AppVersion.Display}";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private bool hasUnsavedChanges;

    [ObservableProperty]
    private AvailableUpdates? updates;

    public InstallViewModel Install => install;

    public IReadOnlyList<SectionViewModel> Sections { get; } = [install, maps, fonts];

    private ServerKind SelectedServer => install.SelectedInstall?.Server ?? ServerKind.Unknown;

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

        var updates = await install.FindUpdatesAsync(ct);
        this.Updates = updates is { Any: true } && !install.IsInstalling ? updates : null;
    }

    [RelayCommand]
    private Task UpdateNowAsync()
    {
        var updates = this.Updates;
        this.Updates = null;
        this.Selected = install;
        return updates is null ? Task.CompletedTask : install.StartUpdatesAsync(updates);
    }

    [RelayCommand]
    private void UpdateLater() => this.Updates = null;

    private bool CanChange() => this.HasUnsavedChanges && !install.IsInstalling;

    [RelayCommand(CanExecute = nameof(CanChange))]
    private async Task ApplyAsync(CancellationToken ct)
    {
        if (this.InstallPath is null || !maps.IsEnabled)
        {
            return;
        }

        install.IsApplyingChanges = true;
        try
        {
            await this.ApplyChangesAsync(this.InstallPath, ct);
        }
        finally
        {
            install.IsApplyingChanges = false;
        }
    }

    private async Task ApplyChangesAsync(string customPath, CancellationToken ct)
    {
        var appliedSelectionRevision = this.selectionRevision;
        var mapPack = maps.SelectedPack;
        var warMaps = maps.SelectedWarMaps;
        var floatingBarsChoiceId = windows.SelectedFloatingBarsId;
        var targetWindowChoiceId = windows.SelectedTargetWindowId;
        var floatTargetChoiceId = windows.SelectedFloatTargetId;

        var fontResult = await applyFontSettings.ExecuteAsync(customPath,fonts.Current, ct);
        fonts.SetApplyError(fontResult.Success ? null : fontResult.Error ?? "Could not apply the font sizes");

        maps.ApplyProgress = 0;
        maps.IsApplying = true;
        ApplyResult mapResult;
        ApplyResult warMapResult;
        try
        {
            var progress = new Progress<double>(p => maps.ApplyProgress = p);
            mapResult = await applyMapPack.ExecuteAsync(customPath, this.SelectedServer, mapPack, progress, ct);
            warMapResult = await applyWarMaps.ExecuteAsync(customPath,this.SelectedServer, warMaps, ct);
        }
        finally
        {
            maps.IsApplying = false;
        }

        var floatingBarsResult = await applyVariant.ExecuteAsync(
            customPath,
            VariantKind.FloatingBars,
            floatingBarsChoiceId,
            ct);
        var targetWindowResult = await applyVariant.ExecuteAsync(
            customPath,
            VariantKind.TargetWindow,
            targetWindowChoiceId,
            ct);
        var floatTargetResult = await applyVariant.ExecuteAsync(
            customPath,
            VariantKind.FloatTarget,
            floatTargetChoiceId,
            ct);

        var mapErrors = new[] { mapResult, warMapResult }
            .Where(result => !result.Success)
            .Select(result => result.Error ?? "Could not apply the maps");
        var mapError = string.Join(Environment.NewLine, mapErrors);
        maps.Error = mapError.Length == 0 ? null : mapError;

        var windowErrors = new[] { floatingBarsResult, targetWindowResult, floatTargetResult }
            .Where(result => !result.Success)
            .Select(result => result.Error ?? "Could not apply the window selection");
        var windowError = string.Join(Environment.NewLine, windowErrors);
        windows.Error = windowError.Length == 0 ? null : windowError;

        this.HasUnsavedChanges = appliedSelectionRevision != this.selectionRevision
            || !fontResult.Success
            || !mapResult.Success
            || !warMapResult.Success
            || !floatingBarsResult.Success
            || !targetWindowResult.Success
            || !floatTargetResult.Success;
    }

    [RelayCommand(CanExecute = nameof(CanChange))]
    private async Task ResetAsync(CancellationToken ct)
    {
        var resetSelectionRevision = this.selectionRevision;
        await this.RefreshSectionsAsync(ct);
        if (maps.IsEnabled && resetSelectionRevision == this.selectionRevision)
        {
            this.HasUnsavedChanges = false;
        }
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

        try
        {
            await this.RefreshSectionsAsync(CancellationToken.None);
            this.HasUnsavedChanges = false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            install.ShowReadError(ex);
        }
    }

    private async void OnInstalled(object? sender, EventArgs e)
    {
        try
        {
            await this.RefreshSectionsAsync(CancellationToken.None);
            this.HasUnsavedChanges = false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            install.ShowReadError(ex);
        }
    }

    private async void OnUpdateChannelChanged(object? sender, EventArgs e)
    {
        this.toolConfig = this.toolConfig with
        {
            UpdateChannel = install.IncludeBetaReleases ? UpdateChannel.Beta : UpdateChannel.Stable
        };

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
            this.toolConfig = await toolConfigStore.LoadAsync(ct);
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

        maps.IsEnabled = true;
        fonts.IsEnabled = true;
        windows.IsEnabled = true;
        this.StatusText = customPath;

        await maps.LoadAsync(customPath, this.SelectedServer, state, ct);
        windows.Load(state);
        fonts.Load(customPath, state);
    }

    private void DisableConfigurationSections(string statusText)
    {
        maps.IsEnabled = false;
        fonts.IsEnabled = false;
        windows.IsEnabled = false;
        this.HasUnsavedChanges = false;
        this.Selected = install;
        this.StatusText = statusText;
    }
}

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
    UpdatesViewModel updates,
    LoadCurrentState loadCurrentState,
    ApplyVariant applyVariant,
    ApplyMapPack applyMapPack,
    ApplyWarMaps applyWarMaps,
    ApplyFontSettings applyFontSettings,
    IToolConfigStore toolConfigStore) : ObservableObject
{
    private int selectionRevision;
    private int pendingToolConfigSaves;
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

    public IReadOnlyList<SectionViewModel> Sections { get; } = [install, maps, fonts, updates];

    private ServerKind SelectedServer => install.SelectedInstall?.Server ?? ServerKind.Unknown;

    public async Task InitializeAsync(CancellationToken ct)
    {
        this.SubscribeToSelectionChanges();
        await this.LoadToolConfigAsync(ct);

        await install.DetectAsync(ct);
        this.InstallPath = install.SelectedInstall?.CustomPath;

        if (install.SelectedInstall is null)
        {
            await this.RefreshSectionsAsync(ct);
        }
    }

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
    private async Task ApplyAsync(CancellationToken ct)
    {
        if (this.InstallPath is null || !maps.IsEnabled)
        {
            return;
        }

        var appliedSelectionRevision = this.selectionRevision;
        var mapPack = maps.SelectedPack;
        var warMaps = maps.SelectedWarMaps;
        var floatingBarsChoiceId = windows.SelectedFloatingBarsId;
        var targetWindowChoiceId = windows.SelectedTargetWindowId;
        var floatTargetChoiceId = windows.SelectedFloatTargetId;

        var fontResult = await applyFontSettings.ExecuteAsync(this.InstallPath, fonts.Current, ct);
        fonts.SetApplyError(fontResult.Success ? null : fontResult.Error ?? "Could not apply the font sizes");

        maps.ApplyProgress = 0;
        maps.IsApplying = true;
        ApplyResult mapResult;
        ApplyResult warMapResult;
        try
        {
            var progress = new Progress<double>(p => maps.ApplyProgress = p);
            mapResult = await applyMapPack.ExecuteAsync(this.InstallPath, this.SelectedServer, mapPack, progress, ct);
            warMapResult = await applyWarMaps.ExecuteAsync(this.InstallPath, this.SelectedServer, warMaps, ct);
        }
        finally
        {
            maps.IsApplying = false;
        }

        var floatingBarsResult = await applyVariant.ExecuteAsync(
            this.InstallPath,
            VariantKind.FloatingBars,
            floatingBarsChoiceId,
            ct);
        var targetWindowResult = await applyVariant.ExecuteAsync(
            this.InstallPath,
            VariantKind.TargetWindow,
            targetWindowChoiceId,
            ct);
        var floatTargetResult = await applyVariant.ExecuteAsync(
            this.InstallPath,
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

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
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
        updates.UpdateChannelChanged += this.OnUpdateChannelChanged;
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
            install.Error = ex.Message;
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
            install.Error = ex.Message;
        }
    }

    private async void OnUpdateChannelChanged(object? sender, EventArgs e)
    {
        var includeBetaReleases = sender == updates
            ? updates.IncludeBetaReleases
            : install.IncludeBetaReleases;
        this.toolConfig = this.toolConfig with
        {
            UpdateChannel = includeBetaReleases ? UpdateChannel.Beta : UpdateChannel.Stable
        };
        this.LoadToolConfig(this.toolConfig);
        this.pendingToolConfigSaves++;
        install.IsSavingToolConfig = true;

        await this.toolConfigLock.WaitAsync();
        try
        {
            await toolConfigStore.SaveAsync(this.toolConfig, CancellationToken.None);
            this.SetToolConfigError(null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            this.SetToolConfigError("Could not save update settings");
        }
        finally
        {
            this.pendingToolConfigSaves--;
            install.IsSavingToolConfig = this.pendingToolConfigSaves > 0;
            this.toolConfigLock.Release();
        }
    }

    private async Task LoadToolConfigAsync(CancellationToken ct)
    {
        try
        {
            this.toolConfig = await toolConfigStore.LoadAsync(ct);
            this.LoadToolConfig(this.toolConfig);
            this.SetToolConfigError(null);
            this.SetToolConfigLoaded();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            this.toolConfig = ToolConfig.Default;
            this.LoadToolConfig(this.toolConfig);
            this.SetToolConfigError("Could not load update settings");
            this.SetToolConfigLoaded();
        }
    }

    private void LoadToolConfig(ToolConfig config)
    {
        install.LoadToolConfig(config);
        updates.LoadToolConfig(config);
    }

    private void SetToolConfigError(string? error)
    {
        install.ConfigError = error;
        updates.ConfigError = error;
    }

    private void SetToolConfigLoaded()
    {
        install.IsToolConfigLoaded = true;
        updates.IsToolConfigLoaded = true;
    }

    private async Task RefreshSectionsAsync(CancellationToken ct)
    {
        this.WindowTitle = ManagerTitle;

        var customPath = this.InstallPath;
        if (customPath is null)
        {
            this.DisableConfigurationSections("No custom UI is installed");
            return;
        }

        var state = await loadCurrentState.ExecuteAsync(customPath, ct);
        install.Load(state);

        if (state.InstalledUi is { Kind: InstalledUiKind.TokaZerk, Version: not null })
        {
            this.WindowTitle = $"{ManagerTitle} · UI {state.InstalledUi.Version}";
        }

        if (state.IdentityError is not null)
        {
            this.DisableConfigurationSections(state.IdentityError);
            return;
        }

        if (state.InstalledUi.Kind == InstalledUiKind.Other)
        {
            this.DisableConfigurationSections("Another UI is installed");
            return;
        }

        if (state.InstalledUi.Kind == InstalledUiKind.None)
        {
            this.DisableConfigurationSections("No custom UI is installed");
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

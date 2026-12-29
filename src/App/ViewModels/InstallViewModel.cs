using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TokaZerkUIConfig.Application;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class InstallViewModel(
    DetectInstalls detectInstalls,
    ValidateInstall validateInstall,
    CheckForUpdates checkForUpdates,
    InstallUi installUi,
    UpdateSelf updateSelf,
    FindUpdates findUpdates,
    UpdateMaps updateMaps,
    IUiArchiveStore archiveStore,
    IToolLog log) : SectionViewModel
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly HashSet<string> acceptedRisks = [];
    private InstalledUi installedUi = new(InstalledUiKind.None, null);
    private UpdateCheck? updateCheck;
    private string? updateCheckFailure;
    private CancellationTokenSource? running;
    private Func<UiInstall, IProgress<InstallProgress>, CancellationToken, Task<InstallResult>>? lastWork;
    private bool isLoadingToolConfig;
    private int checkRevision;

    public override string Title => "Installation";

    public ObservableCollection<UiInstall> Installs { get; } = [];

    public ObservableCollection<BackupRowViewModel> Backups { get; } = [];

    public event EventHandler? InstallSelected;

    public event EventHandler? Installed;

    public event EventHandler? UpdateChannelChanged;

    public Func<Task<string?>>? PickFolder { get; set; }

    public Func<string, Task>? CopyText { get; set; }

    public Func<bool>? HasFourKMonitor { get; set; }

    [ObservableProperty]
    private bool isFourK;

    private UiSize SelectedSize => this.IsFourK ? UiSize.FourK : UiSize.Normal;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoInstall), nameof(IsBlackthorn))]
    [NotifyPropertyChangedFor(nameof(DisabledReason))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(RestoreCommand))]
    private UiInstall? selectedInstall;

    [ObservableProperty]
    private string installedText = "";

    [ObservableProperty]
    private string availableText = "";

    [ObservableProperty]
    private string buttonText = "Install TokaZerk UI";

    [ObservableProperty]
    private string explanation = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(DisabledReason))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(RestoreCommand), nameof(BrowseCommand), nameof(UpdateToolCommand), nameof(CancelCommand))]
    private bool isInstalling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisabledReason))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(RestoreCommand))]
    private bool isApplyingChanges;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool isReplacing;

    [ObservableProperty]
    private string stepText = "";

    [ObservableProperty]
    private double stepFraction;

    [ObservableProperty]
    private bool isStepOpenEnded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstallBeta), nameof(CanInstallWithoutMaps), nameof(CanRestartAsAdministrator), nameof(CanAcceptRisk), nameof(CanRetry))]
    private InstallProblem? problem;

    [ObservableProperty]
    private string resultText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private BackupRowViewModel? selectedBackup;

    [ObservableProperty]
    private bool hasBackups;

    [ObservableProperty]
    private bool includeBetaReleases;

    [ObservableProperty]
    private bool isToolConfigLoaded;

    [ObservableProperty]
    private string? configError;

    [ObservableProperty]
    private string toolUpdateText = "";

    [ObservableProperty]
    private string? toolUpdateError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateToolCommand))]
    private bool isToolUpdateAvailable;

    [ObservableProperty]
    private bool isUpdatingTool;

    [ObservableProperty]
    private double toolProgress;

    public string ToolText { get; } = $"TokaZerk UI Manager {AppVersion.Display}";

    public bool IsDevelopmentBuild => AppRestart.IsDevelopmentBuild;

    public bool HasNoInstall => this.SelectedInstall is null;

    public bool IsBlackthorn => this.SelectedInstall?.Server == ServerKind.Blackthorn;

    public bool IsIdle => !this.IsInstalling;

    public string DisabledReason => this switch
    {
        { SelectedInstall: null } => "Choose your game folder first.",
        { IsApplyingChanges: true } => "Your changes are being applied, please wait.",
        _ => "",
    };

    public bool CanInstallBeta => this.Problem?.Code == InstallProblemCode.OnlyBetaRelease;

    public bool CanInstallWithoutMaps => this.Problem?.Code == InstallProblemCode.MapsFailed;

    public bool CanAcceptRisk => this.Problem?.Code == InstallProblemCode.MadeForEden;

    public bool CanRetry => !this.CanAcceptRisk;

    public bool CanRestartAsAdministrator => this.Problem?.Code == InstallProblemCode.NoWriteAccess && AppRestart.CanElevate;

    partial void OnSelectedInstallChanged(UiInstall? value)
    {
        this.Problem = null;
        this.ResultText = "";
        this.RefreshBackups();
        if (value is not null)
        {
            this.InstallSelected?.Invoke(this, EventArgs.Empty);
        }
    }

    partial void OnIsFourKChanged(bool value)
    {
        this.Problem = null;
        this.RefreshOffer();
    }

    partial void OnIncludeBetaReleasesChanged(bool value)
    {
        if (this.isLoadingToolConfig)
        {
            return;
        }

        this.Problem = null;
        this.UpdateChannelChanged?.Invoke(this, EventArgs.Empty);
        _ = this.CheckForUpdatesAsync();
    }

    public void LoadToolConfig(ToolConfig config)
    {
        this.isLoadingToolConfig = true;
        this.IncludeBetaReleases = config.UpdateChannel == UpdateChannel.Beta;
        this.isLoadingToolConfig = false;
    }

    public void Load(CurrentState state)
    {
        this.installedUi = state.InstalledUi;
        this.IsFourK = this.installedUi.Kind is InstalledUiKind.TokaZerk or InstalledUiKind.DamagedTokaZerk
            ? this.installedUi.Size == UiSize.FourK
            : this.HasFourKMonitor?.Invoke() == true;
        this.RefreshOffer();
        this.RefreshBackups();
        if (state.IdentityError is not null)
        {
            this.InstalledText = "The installed UI cannot be read";
            this.Problem = InstallProblem.CannotReadUi(this.SelectedInstall?.CustomPath ?? "ui/custom", state.IdentityError);
        }
    }

    public void ShowReadError(Exception exception)
    {
        log.Write($"The installed UI cannot be shown: {exception}");
        this.Problem = InstallProblem.CannotReadUi(this.SelectedInstall?.CustomPath ?? "ui/custom", exception.ToString());
    }

    public async Task DetectAsync(CancellationToken ct)
    {
        this.Installs.Clear();
        this.RefreshOffer();

        try
        {
            foreach (var install in await detectInstalls.ExecuteAsync(ct))
            {
                this.Installs.Add(install);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Write($"Search for game folders failed: {ex}");
            this.Problem = InstallProblems.From(ex, "the game folders");
        }

        this.SelectedInstall = this.Installs.FirstOrDefault(install => install.Server == ServerKind.Eden) ?? this.Installs.FirstOrDefault();
    }

    public async Task CheckForUpdatesAsync()
    {
        var revision = ++this.checkRevision;
        this.AvailableText = "Looking for releases...";
        UpdateCheck? check = null;
        string? failure = null;
        try
        {
            check = await checkForUpdates.ExecuteAsync(this.IncludeBetaReleases, AppVersion.Current, AppVersion.Rid, CancellationToken.None);
        }
        catch (Exception ex)
        {
            log.Write($"Update check failed: {ex}");
            failure = InstallProblems.From(ex, "GitHub").What;
        }

        if (revision == this.checkRevision)
        {
            this.ApplyCheck(check, failure);
        }
    }

    private void ApplyCheck(UpdateCheck? check, string? failure)
    {
        this.updateCheck = check;
        this.updateCheckFailure = failure;
        this.IsToolUpdateAvailable = check?.ToolUpdateAvailable == true;
        this.ToolUpdateText = this.IsToolUpdateAvailable
            ? $"TokaZerk UI Manager {check!.ToolRelease!.Version} is available, you have {AppVersion.Display}"
            : "";
        this.RefreshOffer();
    }

    private void RefreshOffer()
    {
        var releases = this.updateCheck?.Ui[this.SelectedSize];
        this.AvailableText = releases switch
        {
            null => this.updateCheckFailure is null ? "Looking for releases..." : $"Unknown: {this.updateCheckFailure}",
            { Release: { } release } => InstallOffer.NameOf(release.Version, this.SelectedSize),
            { Beta: { } beta } => $"No stable release yet, beta {beta.Version} is available",
            _ => "No release found",
        };
        var offer = InstallOffer.For(this.installedUi, releases?.Release?.Version, this.SelectedSize);
        this.InstalledText = this.SelectedInstall is null ? "No game folder chosen" : offer.InstalledText;
        this.ButtonText = offer.ButtonText;
        this.Explanation = offer.Explanation;
    }

    private void RefreshBackups()
    {
        this.Backups.Clear();
        try
        {
            if (this.SelectedInstall is not null)
            {
                foreach (var backup in archiveStore.ListBackups(this.SelectedInstall.CustomPath))
                {
                    this.Backups.Add(new BackupRowViewModel(backup));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"Backups cannot be listed: {ex.Message}");
        }

        this.SelectedBackup = this.Backups.FirstOrDefault();
        this.HasBackups = this.Backups.Count > 0;
    }

    private bool CanBrowse() => !this.IsInstalling;

    [RelayCommand(CanExecute = nameof(CanBrowse))]
    private async Task BrowseAsync()
    {
        var path = this.PickFolder is null ? null : await this.PickFolder();
        if (path is null)
        {
            return;
        }

        var install = validateInstall.Execute(path);
        if (install is null)
        {
            this.Problem = InstallProblem.NotAGameFolder();
            return;
        }

        var existing = this.Installs.FirstOrDefault(i => string.Equals(i.GameRoot, install.GameRoot, PathComparison));
        if (existing is null)
        {
            this.Installs.Add(install);
        }

        this.SelectedInstall = existing ?? install;
        this.Problem = null;
    }

    private bool CanInstall() => this.SelectedInstall is not null && !this.IsInstalling && !this.IsApplyingChanges;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private Task InstallAsync() => this.InstallAsync(withoutNewMaps: false);

    [RelayCommand]
    private Task InstallWithoutMapsAsync() => this.InstallAsync(withoutNewMaps: true);

    [RelayCommand]
    private Task InstallBetaAsync()
    {
        this.IncludeBetaReleases = true;
        return this.InstallAsync(withoutNewMaps: false);
    }

    private Task InstallAsync(bool withoutNewMaps) => this.RunAsync(this.InstallWork(withoutNewMaps));

    private Func<UiInstall, IProgress<InstallProgress>, CancellationToken, Task<InstallResult>> InstallWork(bool withoutNewMaps)
    {
        var size = this.SelectedSize;
        return async (install, progress, ct) =>
        {
            progress.Report(new InstallProgress(InstallStep.Checking));
            var revision = ++this.checkRevision;
            var check = await checkForUpdates.ExecuteAsync(this.IncludeBetaReleases, AppVersion.Current, AppVersion.Rid, ct);
            if (revision == this.checkRevision)
            {
                this.ApplyCheck(check, null);
            }

            var releases = check.Ui[size];
            if (releases.Release is null)
            {
                return InstallResult.Fail(releases.Beta is { } beta ? InstallProblem.OnlyBetaRelease(beta.Version) : InstallProblem.NoRelease());
            }

            return await installUi.ExecuteAsync(install, releases.Release, withoutNewMaps, progress, ct);
        };
    }

    public async Task<AvailableUpdates?> FindUpdatesAsync(CancellationToken ct)
    {
        if (this.SelectedInstall is null || !this.CanInstall())
        {
            return null;
        }

        try
        {
            return await findUpdates.ExecuteAsync(this.SelectedInstall, this.updateCheck, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Write($"Updates cannot be looked up: {ex.Message}");
            return null;
        }
    }

    public Task StartUpdatesAsync(AvailableUpdates updates)
    {
        this.IsFourK = updates.Installed.Size == UiSize.FourK;
        return this.RunAsync(updates.Ui is not null
            ? this.InstallWork(withoutNewMaps: false)
            : (install, progress, ct) => updateMaps.ExecuteAsync(install, updates, progress, ct));
    }

    private bool CanRestore() => this.CanInstall() && this.SelectedBackup is not null;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task RestoreAsync()
    {
        var backup = this.SelectedBackup!.Backup;
        return this.RunAsync((install, progress, ct) => installUi.RestoreAsync(install, backup, progress, ct));
    }

    [RelayCommand]
    private Task AcceptRiskAsync()
    {
        if (this.SelectedInstall is null)
        {
            return Task.CompletedTask;
        }

        this.acceptedRisks.Add(this.SelectedInstall.GameRoot);
        return this.RetryAsync();
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        switch (this.Problem?.Code)
        {
            case InstallProblemCode.NotAGameFolder:
                await this.BrowseAsync();
                break;
            case InstallProblemCode.CannotReadUi:
                this.Problem = null;
                this.InstallSelected?.Invoke(this, EventArgs.Empty);
                break;
            default:
                await this.RunAsync(this.lastWork ?? this.InstallWork(withoutNewMaps: false));
                break;
        }
    }

    private async Task RunAsync(Func<UiInstall, IProgress<InstallProgress>, CancellationToken, Task<InstallResult>> work)
    {
        if (!this.CanInstall())
        {
            return;
        }

        this.lastWork = work;
        var selected = this.SelectedInstall!;
        var install = selected with { IsRiskAccepted = this.acceptedRisks.Contains(selected.GameRoot) };
        this.Problem = null;
        this.ResultText = "";
        this.IsReplacing = false;
        this.IsInstalling = true;
        using var cancellation = new CancellationTokenSource();
        this.running = cancellation;
        InstallResult result;
        try
        {
            result = await work(install, new Progress<InstallProgress>(this.ShowProgress), cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            result = InstallResult.Cancel();
        }
        catch (Exception ex)
        {
            log.Write($"Installation failed: {ex}");
            result = InstallResult.Fail(InstallProblems.From(ex, install.CustomPath));
        }
        finally
        {
            this.running = null;
            this.IsInstalling = false;
        }

        this.ShowResult(result);
    }

    private void ShowProgress(InstallProgress progress)
    {
        this.StepText = progress.Step switch
        {
            InstallStep.Checking => "Checking your game folder...",
            InstallStep.DownloadingUi => "Downloading the UI...",
            InstallStep.Preparing => "Preparing the UI...",
            InstallStep.InstallingMaps => "Downloading the maps...",
            InstallStep.BackingUp => "Saving your current UI as a zip...",
            _ => "Replacing the UI...",
        };
        this.IsReplacing = progress.Step == InstallStep.Replacing;
        this.IsStepOpenEnded = progress.Fraction is null or >= 1;
        this.StepFraction = progress.Fraction ?? 0;
    }

    private void ShowResult(InstallResult result)
    {
        this.RefreshBackups();
        if (result.Cancelled)
        {
            this.ResultText = "Cancelled. Nothing was changed.";
            return;
        }

        if (result.Problem is not null)
        {
            this.Problem = result.Problem;
            return;
        }

        var lines = new List<string> { "Done. Restart the game if it was open." };
        if (result.BackupPath is not null)
        {
            lines.Add($"Your previous UI is saved in {result.BackupPath}");
        }

        lines.AddRange(result.Warnings);
        this.ResultText = string.Join(Environment.NewLine, lines);
        this.Installed?.Invoke(this, EventArgs.Empty);
    }

    private bool CanCancel() => this.IsInstalling && !this.IsReplacing;

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        this.StepText = "Cancelling...";
        this.running?.Cancel();
    }

    [RelayCommand]
    private async Task CopyDetailsAsync()
    {
        if (this.Problem is null || this.CopyText is null)
        {
            return;
        }

        await this.CopyText(string.Join(
            Environment.NewLine,
            $"TokaZerk UI Manager {AppVersion.Display}, {AppVersion.Rid}",
            $"{this.Problem.Code}: {this.Problem.What}. {this.Problem.WhatToDo}",
            $"Folder: {this.SelectedInstall?.CustomPath}",
            $"Installed: {this.InstalledText}, available: {this.AvailableText}",
            $"Log: {log.FilePath}",
            this.Problem.Detail));
    }

    [RelayCommand]
    private void RestartAsAdministrator() => AppRestart.TryElevate();

    private bool CanUpdateTool() => this.IsToolUpdateAvailable && !this.IsInstalling && !this.IsDevelopmentBuild;

    [RelayCommand(CanExecute = nameof(CanUpdateTool))]
    private async Task UpdateToolAsync()
    {
        var release = this.updateCheck!.ToolRelease!;
        log.Write($"Update the tool from {AppVersion.Display} to {release.Tag}");
        this.ToolProgress = 0;
        this.ToolUpdateError = null;
        this.IsUpdatingTool = true;
        var result = await updateSelf.ExecuteAsync(release, new Progress<double>(value => this.ToolProgress = value), CancellationToken.None);
        if (result.Success)
        {
            AppRestart.ExitAfterUpdate();
            return;
        }

        this.IsUpdatingTool = false;
        log.Write($"Tool update failed: {result.Error}");
        this.ToolUpdateError = $"The update failed: {result.Error}";
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.App.ViewModels;

public sealed partial class SettingsViewModel : SectionViewModel
{
    private bool isLoading;

    public override string Title => "Settings";

    public event EventHandler? Changed;

    public string ToolText { get; } = $"TokaZerk UI Manager {AppVersion.Display}";

    [ObservableProperty]
    private bool includeUiBetas;

    [ObservableProperty]
    private bool includeToolBetas;

    [ObservableProperty]
    private bool isLoaded;

    [ObservableProperty]
    private string? error;

    public void Load(ToolConfig config)
    {
        this.isLoading = true;
        this.IncludeUiBetas = config.UpdateChannel == UpdateChannel.Beta;
        this.IncludeToolBetas = config.IncludeToolBetas;
        this.isLoading = false;
        this.IsLoaded = true;
    }

    public ToolConfig ApplyTo(ToolConfig config) => config with
    {
        UpdateChannel = this.IncludeUiBetas ? UpdateChannel.Beta : UpdateChannel.Stable,
        IncludeToolBetas = this.IncludeToolBetas,
    };

    partial void OnIncludeUiBetasChanged(bool value) => this.ReportChange();

    partial void OnIncludeToolBetasChanged(bool value) => this.ReportChange();

    private void ReportChange()
    {
        if (!this.isLoading)
        {
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

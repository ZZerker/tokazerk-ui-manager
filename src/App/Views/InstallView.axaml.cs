using Avalonia.Controls;
using Avalonia.Platform.Storage;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App.Views;

public partial class InstallView : UserControl
{
    public InstallView()
    {
        this.InitializeComponent();
        this.DataContextChanged += (_, _) =>
        {
            if (this.DataContext is InstallViewModel vm)
            {
                vm.PickFolder = this.PickFolderAsync;
                vm.CopyText = this.CopyTextAsync;
                vm.HasFourKMonitor = this.HasFourKMonitor;
            }
        };
    }

    private bool HasFourKMonitor() =>
        TopLevel.GetTopLevel(this)?.Screens?.Primary?.Bounds is { Width: >= 3840, Height: >= 2160 };

    private Task CopyTextAsync(string text) =>
        TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

    private async Task<string?> PickFolderAsync()
    {
        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider is null)
        {
            return null;
        }

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            Title = "Select the Dark Age of Camelot folder",
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }
}

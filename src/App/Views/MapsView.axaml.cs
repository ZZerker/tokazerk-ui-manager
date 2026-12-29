using Avalonia.Controls;
using TokaZerkUIConfig.App.ViewModels;

namespace TokaZerkUIConfig.App.Views;

public partial class MapsView : UserControl
{
    private MapsViewModel? shown;

    public MapsView()
    {
        this.InitializeComponent();
        this.Loaded += (_, _) =>
        {
            this.shown = this.DataContext as MapsViewModel;
            this.shown?.SetShown(true);
        };
        // The data context can already be gone here.
        this.Unloaded += (_, _) => this.shown?.SetShown(false);
    }
}

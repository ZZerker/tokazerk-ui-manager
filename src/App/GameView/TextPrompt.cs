using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TokaZerkUIConfig.App.GameView;

internal sealed class TextPrompt : Window
{
    private TextPrompt(string title, string label, string value, Func<string, string?> check)
    {
        this.Title = title;
        this.Width = 360;
        this.SizeToContent = SizeToContent.Height;
        this.CanResize = false;
        this.WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var box = new TextBox { Text = value };
        var problem = new TextBlock { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap };
        var ok = new Button { Content = "OK", IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true };

        box.TextChanged += (_, _) =>
        {
            problem.Text = check(box.Text ?? string.Empty);
            ok.IsEnabled = problem.Text is null && !string.IsNullOrWhiteSpace(box.Text);
        };
        ok.Click += (_, _) => this.Close(box.Text);
        cancel.Click += (_, _) => this.Close(null);
        this.Opened += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        this.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = label },
                box,
                problem,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 6,
                    Children = { ok, cancel },
                },
            },
        };
    }

    public static Task<string?> AskAsync(Window owner, string title, string label, string value, Func<string, string?> check) =>
        new TextPrompt(title, label, value, check).ShowDialog<string?>(owner);
}

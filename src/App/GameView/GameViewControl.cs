using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using SkiaSharp;
using TokaZerkUIConfig.App.ViewModels;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Infrastructure;

namespace TokaZerkUIConfig.App.GameView;

/// <summary>
/// A Full HD screen of the game with the windows of the UI, which behave as they do in
/// game: Escape brings up the main menu, buttons open windows, tabs switch, a right
/// click opens the context menu. Taken over from the game view of the DAoC UI Forge.
/// Nothing in here changes the installation.
/// </summary>
public sealed partial class GameViewControl : UserControl
{
    private const string MAIN_MENU = "main_menu_window";
    private const string FOURTH_BAR = "quickbar4";
    private const int SCREEN_WIDTH = 1920, SCREEN_HEIGHT = 1080;
    private const int RELOAD_DEBOUNCE_MS = 200;

    /// <summary>The backdrops, and the region whose zones the map window then lists.</summary>
    private static readonly IReadOnlyList<(string Name, string? File, int MapRegion)> Scenes =
    [
        ("Village", "scene_background.jpg", 1),
        ("Albion", "albion.jpg", 1),
        ("Midgard", "midgard.jpg", 100),
        ("Hibernia", "hibernia.jpg", 200),
        ("Plain", null, 1),
    ];

    private int scale = 1;

    private Size ScreenArea => new(SCREEN_WIDTH * this.scale, SCREEN_HEIGHT * this.scale);

    private readonly Stage stage;
    private readonly Button windowList;
    private readonly CheckBox play = BarSwitch("Play", "Let health, power, buffs and clocks move as if someone were playing (P)");
    private readonly CheckBox fourth = BarSwitch("4th quickbar", "Show the fourth quickbar of Eden (4). The options window has the same switch.");
    private readonly ComboBox scene;
    private readonly TextBlock status;
    private readonly Border bar;
    private readonly Button fullScreen;
    private readonly DockPanel view;
    private readonly Viewbox screen;

    public static readonly StyledProperty<bool> ShowsFontsProperty =
        AvaloniaProperty.Register<GameViewControl, bool>(nameof(ShowsFonts));

    /// <summary>Write the fonts of every open window over it.</summary>
    public bool ShowsFonts
    {
        get => GetValue(ShowsFontsProperty);
        set => SetValue(ShowsFontsProperty, value);
    }

    public static readonly StyledProperty<IReadOnlyList<string>?> HighlightedFilesProperty =
        AvaloniaProperty.Register<GameViewControl, IReadOnlyList<string>?>(nameof(HighlightedFiles));

    /// <summary>Point out the windows that come from these files, also those that are closed.</summary>
    public IReadOnlyList<string>? HighlightedFiles
    {
        get => GetValue(HighlightedFilesProperty);
        set => SetValue(HighlightedFilesProperty, value);
    }

    private readonly Simulation simulation = new(PreviewValues.Samples);
    private readonly DispatcherTimer playing = new() { Interval = TimeSpan.FromMilliseconds(250) };

    /// <summary>The adapters each window names.</summary>
    private readonly Dictionary<WindowDef, IReadOnlySet<string>> adapters = new();

    private readonly Dictionary<WindowDef, IReadOnlyList<FontTier>> fonts = new();

    // Set by the first Replace, before anything can be drawn or clicked.
    private GameViewModel model = null!;
    private RenderContext ctx = null!;
    private Package pkg = null!;
    private CancellationTokenSource? reload;
    private Window? fullScreenWindow;

    public GameViewControl()
    {
        this.stage = new Stage(this) { Width = SCREEN_WIDTH, Height = SCREEN_HEIGHT, ClipToBounds = true };

        this.windowList = BarButton("Windows", "Open or close any window of the UI");
        var windowFlyout = new Flyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        windowFlyout.Opening += (_, _) => windowFlyout.Content = BuildWindowList();
        windowFlyout.Closed += (_, _) => this.stage.Focus();
        this.windowList.Flyout = windowFlyout;

        var closeAll = BarButton("Close all", "Close every window (C)");
        closeAll.Click += (_, _) => { this.model.Stack.CloseAll(); Refill(); };

        var again = BarButton("Default layout", "Open and place the windows as at the start (R)");
        again.Click += (_, _) => Arrange();

        this.fullScreen = BarButton("Full screen", "Show the screen at its real size (F11)");
        this.fullScreen.Click += (_, _) => ToggleFullScreen();

        this.play.Click += (_, _) => Play(this.play.IsChecked == true);
        this.playing.Tick += (_, _) => Go();
        this.fourth.Click += (_, _) => ToggleBar(FOURTH_BAR);

        this.scene = new ComboBox
        {
            ItemsSource = Scenes.Select(s => s.Name).ToList(),
            FontSize = 12,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(this.scene, "Backdrop");
        this.scene.SelectionChanged += (_, _) =>
        {
            this.model.SceneIndex = this.scene.SelectedIndex;
            ShowScene();
        };
        this.scene.DropDownClosed += (_, _) => this.stage.Focus();

        this.status = new TextBlock
        {
            FontSize = 12,
            Foreground = Brushes.Silver,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { this.windowList, closeAll, again, this.play, this.fourth, this.scene, this.fullScreen },
        };
        DockPanel.SetDock(buttons, Dock.Left);

        this.bar = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1E1D1D")),
            Padding = new Thickness(10, 6),
            Child = new DockPanel { Children = { buttons, this.status } },
        };
        DockPanel.SetDock(this.bar, Dock.Top);

        this.screen = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            VerticalAlignment = VerticalAlignment.Top,
            Child = this.stage,
        };
        this.view = new DockPanel { Background = Brushes.Transparent, Children = { this.bar, this.screen } };

        this.view.KeyDown += OnKey;
        this.view.TextInput += (_, e) =>
        {
            if (this.typed is null || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
            {
                return;
            }

            Type(this.typed + e.Text);
            e.Handled = true;
        };
        // The scale decides how the pictures are drawn.
        this.view.SizeChanged += (_, _) => this.stage.InvalidateVisual();

        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    private void Start()
    {
        if (this.DataContext is not GameViewModel gameView)
        {
            return;
        }

        this.model = gameView;
        this.model.Changed += OnModelChanged;
        this.model.FontsChanged += OnFontsChanged;
        _ = LoadAsync(0);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HighlightedFilesProperty && this.ctx is not null)
        {
            this.stage.ShowClosed(this.DrawClosedHighlights());
        }

        if (change.Property == ShowsFontsProperty)
        {
            this.stage.InvalidateVisual();
        }
    }

    private void Stop()
    {
        if (this.model is null)
        {
            return;
        }

        this.model.Changed -= OnModelChanged;
        this.model.FontsChanged -= OnFontsChanged;
        this.reload?.Cancel();
        this.playing.Stop();
        this.fullScreenWindow?.Close();
        this.Content = null;
        this.stage.Backdrop = null;
        this.stage.Clear();
        this.ctx?.Dispose();
        this.ctx = null!;
    }

    private static Button BarButton(string text, string tip)
    {
        // Not focusable: a click would otherwise leave the button taking the keys.
        var button = new Button { Content = text, FontSize = 12, Padding = new Thickness(8, 3), Focusable = false };
        ToolTip.SetTip(button, tip);
        return button;
    }

    private static CheckBox BarSwitch(string text, string tip)
    {
        var box = new CheckBox { Content = text, FontSize = 12, Focusable = false };
        ToolTip.SetTip(box, tip);
        return box;
    }

    private Control BuildWindowList()
    {
        var rows = new StackPanel();
        var filter = new TextBox { Watermark = "Search" };

        foreach (var window in this.pkg.Windows.Concat(ClientBars.Quickbars).Append(ClientBars.Effects).OrderBy(w => w.Id, StringComparer.OrdinalIgnoreCase))
        {
            var row = new CheckBox { Content = new TextBlock { Text = window.Id }, Tag = window.Id, IsChecked = this.model.Stack.Contains(window.Id) };
            row.Click += (_, _) =>
            {
                Toggle(Find(window.Id));
                foreach (var other in rows.Children.OfType<CheckBox>())
                {
                    other.IsChecked = this.model.Stack.Contains((string)other.Tag!);
                }
            };
            rows.Children.Add(row);
        }

        filter.TextChanged += (_, _) =>
        {
            foreach (var row in rows.Children)
            {
                row.IsVisible = ((string)row.Tag!).Contains(filter.Text ?? "", StringComparison.OrdinalIgnoreCase);
            }
        };
        filter.AttachedToVisualTree += (_, _) => filter.Focus();

        DockPanel.SetDock(filter, Dock.Top);
        return new DockPanel
        {
            Width = 260,
            Height = 420,
            Children = { filter, new ScrollViewer { Content = rows, Margin = new Thickness(0, 6, 0, 0) } },
        };
    }

    private void ShowScene()
    {
        var (_, file, region) = Scenes[this.model.SceneIndex];
        Bitmap? backdrop = null;
        if (file is not null)
        {
            using var stream = AssetLoader.Open(new Uri($"avares://TokaZerkUIManager/Assets/{file}"));
            backdrop = new Bitmap(stream);
        }

        this.stage.Backdrop = backdrop;
        this.ctx.Options.MapRegion = region;
        // Another list of zones: the old choice says nothing about it.
        this.ctx.Options.Picked.Clear();
        Refill();
    }

    /// <summary>The whole view moves into a window of its own and back.</summary>
    private void ToggleFullScreen()
    {
        if (this.fullScreenWindow is { } open)
        {
            open.Close();
            return;
        }

        var window = new Window
        {
            Title = "Game view",
            SystemDecorations = SystemDecorations.None,
            WindowState = WindowState.FullScreen,
            Background = Brushes.Black,
        };
        window.Closed += (_, _) =>
        {
            window.Content = null;
            this.fullScreenWindow = null;
            this.fullScreen.Content = "Full screen";
            this.screen.VerticalAlignment = VerticalAlignment.Top;
            if (this.ctx is not null)
            {
                this.Content = this.view;
                this.stage.Focus();
            }
        };
        window.Opened += (_, _) => this.stage.Focus();

        this.fullScreenWindow = window;
        this.fullScreen.Content = "Leave full screen";
        this.screen.VerticalAlignment = VerticalAlignment.Center;
        this.Content = null;
        window.Content = this.view;
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            window.Show(owner);
        }
        else
        {
            window.Show();
        }
    }

    private void ShowStatus(string? error)
    {
        this.status.Text = error ?? "Esc: main menu  ·  Drag: move a window  ·  Right click: context menu  ·  Enter: chat  ·  H: hide this bar";
        this.status.Foreground = error is null ? Brushes.Silver : Brushes.IndianRed;
    }

    private void ShowMessage(string text) => this.Content = new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(16),
    };

    // Several options often change at once.
    private void OnModelChanged(object? sender, EventArgs e) => _ = LoadAsync(RELOAD_DEBOUNCE_MS);

    private void OnFontsChanged(object? sender, EventArgs e)
    {
        if (this.ctx is null)
        {
            return;
        }

        this.model.ApplyFonts(this.ctx);
        Refill();
    }

    private async Task LoadAsync(int delayMs)
    {
        this.reload?.Cancel();
        if (!this.model.IsEnabled)
        {
            return;
        }

        var loading = new CancellationTokenSource();
        this.reload = loading;
        if (this.ctx is null)
        {
            ShowMessage("Loading...");
        }

        try
        {
            await Task.Delay(delayMs, loading.Token);
            var variants = this.model.Variants;
            var loaded = await this.model.LoadAsync(variants, loading.Token);
            if (loading.IsCancellationRequested)
            {
                loaded.Dispose();
                return;
            }

            // The sizes can have changed while it was loading.
            this.model.ApplyFonts(loaded);
            Replace(loaded, variants);
            ShowStatus(null);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (loading.IsCancellationRequested)
            {
                return;
            }

            if (this.ctx is null)
            {
                ShowMessage($"The game view could not be opened: {ex.Message}");
            }
            else
            {
                ShowStatus($"The new settings could not be shown: {ex.Message}");
            }
        }
    }

    /// <summary>The same windows in the same places, drawn from the newly loaded UI.</summary>
    private void Replace(RenderContext loaded, VariantSelection variants)
    {
        var old = this.ctx;
        this.ctx = loaded;
        this.pkg = loaded.Package;
        loaded.Reference = this.simulation.Apply();
        this.adapters.Clear();
        this.fonts.Clear();
        this.chatLine = null;
        this.stage.CloseContext();
        this.scale = GameViewLoader.SizeOf(loaded).Scale();
        (this.stage.Width, this.stage.Height) = (ScreenArea.Width, ScreenArea.Height);
        MoveWindowsOfOtherVariants(variants);
        if (this.model.Stack.Count > 0 && this.model.ArrangedScale != this.scale)
        {
            Arrange();
        }

        if (old is not null)
        {
            loaded.Options.MapRegion = old.Options.MapRegion;
            foreach (var (label, color) in old.Options.ChatColors)
            {
                loaded.Options.ChatColors[label] = color;
            }

            Refill();
            old.Dispose();
            return;
        }

        this.Content = this.view;
        if (this.model.Stack.Count == 0)
        {
            Arrange();
        }

        // Showing the scene also draws the windows.
        if (this.scene.SelectedIndex == this.model.SceneIndex)
        {
            ShowScene();
        }
        else
        {
            this.scene.SelectedIndex = this.model.SceneIndex;
        }

        Play(true);
    }

    private void Play(bool on)
    {
        this.play.IsChecked = on;
        this.playing.IsEnabled = on;
    }

    private void Go()
    {
        var changed = this.simulation.Step(this.playing.Interval.TotalSeconds);
        if (changed.Count == 0)
        {
            return;
        }

        this.ctx.Reference = this.simulation.Apply();
        this.stage.Update(changed);
    }

    private void ToggleBar(string bar)
    {
        Toggle(Find(bar));
        if (bar == FOURTH_BAR)
        {
            this.model.ShowsFourthBar = this.model.Stack.Contains(bar);
        }
    }

    private bool Shows(WindowDef def, IReadOnlySet<string> changed)
    {
        if (def.Id.Equals("chat", StringComparison.OrdinalIgnoreCase) && changed.Contains(Simulation.LogChanged))
        {
            return true;
        }

        if (def == ClientBars.Effects)
        {
            return changed.Contains(Simulation.EffectsChanged);
        }

        if (!this.adapters.TryGetValue(def, out var names))
        {
            this.adapters[def] = names = PreviewValues.FindAdapters(def.Node);
        }

        return names.Overlaps(changed);
    }

    private string FontsOf(WindowDef def)
    {
        if (!this.fonts.TryGetValue(def, out var tiers))
        {
            this.fonts[def] = tiers = WindowFonts.Find(this.pkg, def.Node);
        }

        var sizes = this.model.Fonts;
        return string.Join(", ", tiers.Select(tier => $"{tier}\u00A0{sizes.Get(tier)}"));
    }

    /// <summary>Some windows have another place when another version of them is chosen.</summary>
    private void MoveWindowsOfOtherVariants(VariantSelection variants)
    {
        PlaceOpenWindows(SceneLayout.For(variants).Except(SceneLayout.For(this.model.ArrangedVariants)));
        this.model.ArrangedVariants = variants;
    }

    /// <summary>The layout names the corner of the picture, which can reach beyond the window.</summary>
    private void PlaceOpenWindows(IEnumerable<SceneWindow> windows)
    {
        foreach (var placed in windows)
        {
            if (this.model.Stack.Find(placed.WindowId, placed.Tab) is { } entry && Find(placed.WindowId) is { } def)
            {
                var picture = Draw(def, entry, null, false);
                picture.Image.Dispose();
                // The map window is as wide as the installed maps.
                double x = Math.Min(placed.X * this.scale, Math.Max(0, ScreenArea.Width - picture.Size.Width));
                entry.Position = new Point(x, placed.Y * this.scale) + picture.Origin;
            }
        }
    }

    /// <summary>The windows of the options in their places. All others open where the client has them.</summary>
    private IEnumerable<ScreenLayout.Place> Places()
    {
        var scene = SceneLayout.For(this.model.ArrangedVariants).ToList();
        var others = ScreenLayout.Default(this.pkg, SCREEN_WIDTH * this.scale, SCREEN_HEIGHT * this.scale)
            .Where(place => !scene.Any(window => window.WindowId.Equals(place.WindowId, StringComparison.OrdinalIgnoreCase)))
            .Select(place => place with { Open = false });
        return others.Concat(scene.Select(window => new ScreenLayout.Place(
            window.WindowId,
            window.X * this.scale,
            window.Y * this.scale,
            window.Open,
            window is { Width: { } width, Height: { } height } ? (width * this.scale, height * this.scale) : null,
            window.Tab is { } tab ? [tab] : [])));
    }

    /// <summary>The arrangement of the options, or the main menu when the package has none of it.</summary>
    private void Arrange()
    {
        this.stage.CloseContext();
        this.model.ArrangedScale = this.scale;
        this.model.Stack.Arrange(Places());
        this.model.Stack.Prune(this.pkg);
        PlaceOpenWindows(SceneLayout.For(this.model.ArrangedVariants));

        if (this.model.Stack.Count == 0)
        {
            Open(MAIN_MENU);
        }

        if (this.model.ShowsFourthBar)
        {
            this.model.Stack.Open(FOURTH_BAR);
        }

        Refill();
    }

    private WindowDef? Find(string id) => this.pkg.Windows.FirstOrDefault(w =>
        string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? ClientWindows.Find(this.pkg, id);

    /// <summary>Drawn by the client itself, so it has no menu.</summary>
    private static bool OfTheClient(WindowDef def) => def.File.Length == 0;

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (this.windowList.Flyout!.IsOpen)
        {
            return;
        }

        if (TypeKey(e.Key))
        {
            e.Handled = true;
            return;
        }
        // Letters arrive as text input; here they must only not act as shortcuts.
        if (this.typed is not null && e.Key != Key.F11)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape when this.stage.HasContext:
                this.stage.CloseContext();
                break;

            case Key.Escape when Find(MAIN_MENU) is { } menu:
                Toggle(menu);
                break;

            case Key.F11:
                ToggleFullScreen();
                break;

            case Key.Enter:
                StartTyping();
                break;

            case Key.C:
                this.model.Stack.CloseAll();
                Refill();
                break;

            case Key.R:
                Arrange();
                break;

            case Key.P:
                Play(!this.playing.IsEnabled);
                break;

            case Key.D4 or Key.NumPad4:
                ToggleBar(FOURTH_BAR);
                break;

            case Key.H:
                this.bar.IsVisible = !this.bar.IsVisible;
                break;

            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Open a closed window, close an open one: every such event is a toggle.</summary>
    private void Toggle(WindowDef? def)
    {
        if (def is null)
        {
            return;
        }

        var warMap = WindowEvents.IsWarMap(def.Id)
            ? this.model.Stack.Entries.FirstOrDefault(e => WindowEvents.IsWarMap(e.Id)) : null;

        if ((warMap ?? this.model.Stack.Find(def.Id)) is { } open)
        {
            this.model.Stack.Close(open);
        }
        else
        {
            if (WindowEvents.IsStatsPage(def.Id))
            {
                foreach (var page in this.model.Stack.Entries.Where(e => WindowEvents.IsStatsPage(e.Id)).ToList())
                {
                    this.model.Stack.Close(page);
                }
            }

            Open(def.Id);
        }
        Refill();
    }

    /// <summary>The first time in the middle of the screen, a step further for each one open.</summary>
    private void Open(string id)
    {
        if (Find(id) is not { } def)
        {
            return;
        }

        this.model.Stack.Open(id, Middle(def, 26 * (this.model.Stack.Count % 8)));
    }

    private Point Middle(WindowDef def, double step)
    {
        double w = RenderMath.Num(Xml.Tx(def.Node, "Width"), 300);
        double h = RenderMath.Num(Xml.Tx(def.Node, "Height"), 200);
        return new Point(
            Math.Max(0, Math.Round((ScreenArea.Width - w) / 2 + step)),
            Math.Max(0, Math.Round((ScreenArea.Height - h) / 3 + step)));
    }

    /// <summary>Draw every open window.</summary>
    private void Refill()
    {
        this.model.Stack.Prune(this.pkg);

        var shown = new List<Item>();
        foreach (var entry in this.model.Stack.Entries)
        {
            if (Find(entry.Id) is { } def)
            {
                // A check box that opens a window shows whether it is open.
                foreach (var box in def.Node.Elements("CheckBoxDef"))
                {
                    if ((WindowEvents.WarMapPage(this.pkg, box) ?? WindowEvents.Target(this.pkg, box)) is { } target)
                    {
                        if (this.model.Stack.Contains(target.Id))
                        {
                            this.ctx.Options.Checked.Add(box);
                        }
                        else
                        {
                            this.ctx.Options.Checked.Remove(box);
                        }
                    }
                }

                foreach (var (box, bar) in FourthQuickbar.BarSwitches(def.Node))
                {
                    if (this.model.Stack.Contains(bar) != ClientData.IsTicked(box))
                    {
                        this.ctx.Options.Checked.Add(box);
                    }
                    else
                    {
                        this.ctx.Options.Checked.Remove(box);
                    }
                }

                shown.Add(new Item(entry, def, Draw(def, entry, null, false)));
            }
        }

        this.fourth.IsChecked = this.model.Stack.Contains(FOURTH_BAR);

        this.stage.Show(shown);
        this.stage.ShowClosed(this.DrawClosedHighlights());
    }

    private bool IsHighlighted(WindowDef def) =>
        this.HighlightedFiles?.Contains(Path.GetFileName(def.File), StringComparer.OrdinalIgnoreCase) == true;

    private List<Item> DrawClosedHighlights()
    {
        var closed = new List<Item>();
        // The pages of the war map all have the same place, so one of them is enough.
        var hasWarMap = this.model.Stack.Entries.Any(entry => WindowEvents.IsWarMap(entry.Id));
        foreach (var def in this.pkg.Windows.Where(this.IsHighlighted))
        {
            var isWarMap = WindowEvents.IsWarMap(def.Id);
            if ((isWarMap && hasWarMap) || this.model.Stack.FindClosed(def.Id) is not { } entry)
            {
                continue;
            }

            hasWarMap |= isWarMap;
            closed.Add(new Item(entry, def, Draw(def, entry, null, false)));
        }

        return closed;
    }

    /// <summary>
    /// One window as the client shows it. The options belong to all windows, so
    /// they are put back after the call.
    /// </summary>
    private Picture Draw(WindowDef def, GameWindowStack.Entry entry, XElement? hovered, bool down)
    {
        var o = this.ctx.Options;
        if (ClientWindows.Render(this.ctx, def, entry.Page) is { } drawn)
        {
            using var page = drawn;
            var size = new Size(page.Width, page.Height);
            return new Picture(SkiaImage.ToAvalonia(page), size, default, Array.Empty<RenderedElement>(),
                SKRect.Empty, null, Array.Empty<(string, SKRect)>());
        }

        var was = (o.ActiveTab, o.ShowEditorHints, o.ShowZones, o.MarkMissing, o.FourthQuickbar);
        var values = this.ctx.Reference;
        try
        {
            var texts = TextsFor(entry);
            this.ctx.Reference = values.With(texts, null, texts).With(this.values);
            (o.Look, o.MenuLook) = (entry.Look, this.menuOwner?.Look ?? new WindowLook());
            o.ChatWindowAlpha = entry.Looks.FirstOrDefault()?.WindowAlpha ?? 100;
            (o.ChatInput, o.ChatLines) = (entry.Input, entry.Lines);
            (o.ActiveTab, o.ShowEditorHints, o.ShowZones, o.MarkMissing, o.FourthQuickbar) =
                (entry.ActiveTab ?? (GameWindowStack.IsCustom(def.Id) ? "" : null), false, false, false, true);
            (o.Hovered, o.MouseDown) = (hovered, down);
            using var r = WindowRenderer.Render(this.ctx, def, entry.Size, entry.Tabs);
            return new Picture(SkiaImage.ToAvalonia(r.Bitmap), new Size(r.Bitmap.Width, r.Bitmap.Height),
                new Point(r.Origin.X, r.Origin.Y), r.Elements, r.CloseBox,
                r.ActiveTab, r.ChatTabs);
        }
        finally
        {
            (o.ActiveTab, o.ShowEditorHints, o.ShowZones, o.MarkMissing, o.FourthQuickbar) = was;
            (o.Hovered, o.MouseDown) = (null, false);
            (o.Look, o.ChatInput, o.ChatLines) = (null, true, Array.Empty<string>());
            o.ChatWindowAlpha = null;
            this.ctx.Reference = values;
        }
    }

    /// <summary>A button, a check box or a tab was clicked.</summary>
    private void Click(Item item, XElement def, string? tab)
    {
        if (tab is not null)
        {
            item.Entry.ActiveTab = tab;
            Refill();
        }
        else if (ClickInChat(item, def)) { }
        else if (WindowEvents.WarMapPage(this.pkg, def) is { } page)
        {
            // The page of another realm comes up in the same place.
            if (page != item.Def)
            {
                this.model.Stack.Replace(item.Entry, page.Id);
            }

            Refill();
        }
        else if (WindowEvents.InfoCommand(def) is { } command)
        {
            ShowInfo(command);
        }
        else if (WindowEvents.Target(this.pkg, def) is { } target)
        {
            Toggle(target);
        }
        else if (FourthQuickbar.BarSwitches(item.Def.Node).FirstOrDefault(s => s.Box == def).Bar is { } bar)
        {
            ToggleBar(bar);
        }
        else if (WindowEvents.Closes(def))
        {
            this.model.Stack.Close(item.Entry);
            Refill();
        }
        else if (def.Name.LocalName == "CheckBoxDef" || ClientData.IsTicked(def))
        {
            if (!this.ctx.Options.Checked.Remove(def))
            {
                this.ctx.Options.Checked.Add(def);
            }
        }
    }

    /// <summary>Print the answer of a command into the info window, over what stands there.</summary>
    private void ShowInfo(string command)
    {
        if (Find("info") is not { } def)
        {
            return;
        }

        Open(def.Id);
        this.model.Stack.Find(def.Id)!.Info = command;
        foreach (var area in def.Node.Elements("TextAreaDef"))
        {
            this.ctx.Options.Scrolled.Remove(area);
        }

        Refill();
    }

    /// <summary>One drawing pass, copied out so the bitmap can go.</summary>
    private sealed record Picture(Bitmap Image, Size Size, Point Origin,
        IReadOnlyList<RenderedElement> Elements, SKRect CloseBox, string? ActiveTab,
        IReadOnlyList<(string Name, SKRect Cell)> ChatTabs);

    private sealed class Item(GameWindowStack.Entry entry, WindowDef def, Picture picture)
    {
        public GameWindowStack.Entry Entry { get; } = entry;
        public WindowDef Def { get; } = def;
        public Picture Picture { get; private set; } = picture;

        /// <summary>Many pictures are drawn per second, too many to wait for the garbage collector.</summary>
        public void Show(Picture next)
        {
            this.Picture.Image.Dispose();
            this.Picture = next;
        }

        /// <summary>Where the image goes; an overflowing window starts left of its position.</summary>
        public Rect Box => new(Entry.Position - Picture.Origin, Picture.Size);
    }
}

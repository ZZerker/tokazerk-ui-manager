using Avalonia;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;

namespace TokaZerkUIConfig.App.GameView;

/// <summary>
/// Which windows are open on the stage and where they sit.
/// The game remembers the positions itself, so they are not in the XML.
/// </summary>
internal sealed class GameWindowStack
{
    /// <summary>One entry: which window, and where its top-left corner is.</summary>
    public sealed class Entry
    {
        public required string Id { get; set; }

        public Point Position { get; set; }

        /// <summary>The size the player gave it, null for the declared one.</summary>
        public (int W, int H)? Size { get; set; }

        /// <summary>The chat tabs in this window, empty for all others.</summary>
        public List<string> Tabs { get; init; } = new();

        /// <summary>What was set in the context menu, one for each tab; null for a window left alone.</summary>
        public List<WindowLook?> Looks { get; init; } = new();

        /// <summary>What was said in this chat window since it opened.</summary>
        public List<string> Lines { get; } = new();

        /// <summary>Only the chat window of the main tab has the line to type in.</summary>
        public bool Input { get; init; } = true;

        /// <summary>The tab this window shows; null means its first.</summary>
        public string? ActiveTab { get; set; }

        /// <summary>The page of a quickbar, counted from 0.</summary>
        public int Page { get; set; }

        /// <summary>The command whose answer the info window shows, null for the first one.</summary>
        public string? Info { get; set; }

        /// <summary>The chat tab shown, 0 for all other windows.</summary>
        public int Tab => Math.Max(0, Tabs.FindIndex(t => t == ActiveTab));

        public WindowLook? Look
        {
            get => Looks.ElementAtOrDefault(Tab);
            set
            {
                while (Looks.Count <= Tab)
                {
                    Looks.Add(null);
                }

                Looks[Tab] = value;
            }
        }
    }

    /// <summary>Where a closed window was, so it comes back there as in game.</summary>
    private readonly Dictionary<string, Entry> closed = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<Entry> entries = new();

    /// <summary>The entries, back to front — the last one is on top.</summary>
    public IReadOnlyList<Entry> Entries => this.entries;

    public int Count => this.entries.Count;

    /// <summary>
    /// In one of the twenty custom windows the client selects no tab: everything is drawn
    /// until the first click, and that tab is still there when the window opens again.
    /// </summary>
    public static bool IsCustom(string id) => id.StartsWith("custom", StringComparison.OrdinalIgnoreCase);

    public bool Contains(string id) =>
        this.entries.Any(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Put a window on the stage, or raise it when it is already there.
    /// </summary>
    /// <param name="at">
    /// Where to place it the first time. Null cascades from the top left, which is what a stack
    /// of windows opened one after another should look like.
    /// </param>
    public Entry Open(string id, Point? at = null)
    {
        if (this.entries.FirstOrDefault(e =>
                string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) is { } there)
        {
            Raise(there);
            return there;
        }

        if (this.closed.TryGetValue(id, out var entry))
        {
            if (!IsCustom(id))
            {
                entry.ActiveTab = null;
            }
        }
        else
        {
            entry = new Entry { Id = id, Position = at ?? Cascade() };
        }

        this.entries.Add(entry);
        return entry;
    }

    /// <summary>Show another window in the place of an open one.</summary>
    public void Replace(Entry entry, string id)
    {
        this.entries[this.entries.IndexOf(entry)] = new Entry { Id = id, Position = entry.Position };
    }

    public void Close(Entry entry)
    {
        this.Remember(entry);
        this.entries.Remove(entry);
    }

    // The chat windows share one id. The one with the line to type in comes back.
    private void Remember(Entry entry)
    {
        if (entry.Input || !this.closed.ContainsKey(entry.Id))
        {
            this.closed[entry.Id] = entry;
        }
    }

    public Entry? Find(string id) =>
        this.entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>A window that is not open, with the place where it would open.</summary>
    public Entry? FindClosed(string id) => this.Contains(id) ? null : this.closed.GetValueOrDefault(id);

    /// <param name="tab">A tab of the second chat window, null for the first window of that id.</param>
    public Entry? Find(string id, string? tab) => this.entries.FirstOrDefault(e =>
        string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase) && (tab is null ? e.Input : e.Tabs.Contains(tab)));

    public void CloseAll()
    {
        foreach (var e in this.entries)
        {
            this.Remember(e);
        }

        this.entries.Clear();
    }

    /// <summary>
    /// Start over with a given arrangement. Windows that are closed in it
    /// are remembered, so each opens at its place in it.
    /// </summary>
    public void Arrange(IEnumerable<ScreenLayout.Place> places)
    {
        this.entries.Clear();
        this.closed.Clear();
        foreach (var p in places)
        {
            var entry = new Entry
            {
                Id = p.WindowId,
                Position = new Point(p.X, p.Y),
                Size = p.Size,
                Tabs = p.Tabs.ToList(),
                Looks = p.Looks?.ToList<WindowLook?>() ?? new(),
                Input = !this.Contains(p.WindowId),
            };
            if (p.Open)
            {
                this.entries.Add(entry);
            }
            else
            {
                this.closed[p.WindowId] = entry;
            }
        }
    }

    /// <summary>Bring one to the front. Drawing order is list order.</summary>
    public void Raise(Entry entry)
    {
        if (!this.entries.Remove(entry))
        {
            return;
        }

        this.entries.Add(entry);
    }

    /// <summary>
    /// Drop entries whose window is no longer in the package — a rename, a
    /// delete, or another package altogether.
    /// </summary>
    public void Prune(Package? pkg)
    {
        if (pkg is null)
        {
            this.entries.Clear();
            return;
        }

        this.entries.RemoveAll(e => ClientWindows.Find(pkg, e.Id) is null && !pkg.Windows.Any(w =>
            string.Equals(w.Id, e.Id, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Step of the cascade, in screen pixels.</summary>
    private const int STEP = 28;

    /// <summary>How far down the cascade goes before starting a new column.</summary>
    private const int WRAP = 12;

    private Point Cascade()
    {
        int n = this.entries.Count % WRAP;
        int column = this.entries.Count / WRAP;
        return new Point(60 + column * 220 + n * STEP, 60 + n * STEP);
    }
}

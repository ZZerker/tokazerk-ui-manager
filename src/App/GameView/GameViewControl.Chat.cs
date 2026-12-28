using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using DaocUiForge.Core.Editing;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;

namespace TokaZerkUIConfig.App.GameView;

/// <summary>The chat of the game view, the context menus and the sliders, as the client handles them.</summary>
public sealed partial class GameViewControl
{
    /// <summary>
    /// By command: the number of the channel in the chat settings, and what stands
    /// around its text: {0} the speaker, {1} the words.
    /// </summary>
    private static readonly Dictionary<string, (int Channel, string Format)> Channels = new()
    {
        ["say"] = (1, "You say, \"{1}\""),
        ["group"] = (3, "[Party] {0}: \"{1}\""),
        ["guild"] = (4, "[Guild] {0}: \"{1}\""),
        ["broadcast"] = (5, "[Broadcast] {0}: {1}"),
        ["emote"] = (EMOTE, "<{0} {1} >"),
        ["chat"] = (8, "[Chat] {0}: \"{1}\""),
        ["advice"] = (9, "[ADVICE Hib] {0}: \"{1}\""),
        ["osend"] = (10, "[Officers] {0}: \"{1}\""),
        ["asend"] = (11, "[Alliance] {0}: \"{1}\""),
        ["bchat"] = (12, "[BattleGroup] {0}: \"{1}\""),
    };

    private const int WHISPER = 2, EMOTE = 6;

    /// <summary>The entries of the default channel menu: how the line begins, and the command behind it.</summary>
    private static readonly Dictionary<string, (string Label, string Command)> Defaults = new()
    {
        ["Say"] = ("SAY", "say"),
        ["Group"] = ("GROUP", "group"),
        ["Guild"] = ("GUILD", "guild"),
        ["Officer"] = ("OFFICER", "osend"),
        ["Alliance"] = ("ALLIANCE", "asend"),
        ["Chat Group"] = ("CHAT", "chat"),
        ["Battle Group"] = ("BATTLEGROUP", "bchat"),
    };

    /// <summary>The text in the chat's line, null while it is closed.</summary>
    private string? typed;

    private bool hasTyped;

    /// <summary>The chat the buttons and the keyboard belong to.</summary>
    private GameWindowStack.Entry? Chat => this.model.Stack.Entries.FirstOrDefault(e => IsChat(e) && e.Input);

    private static bool IsChat(GameWindowStack.Entry e) => e.Id.Equals("chat", StringComparison.OrdinalIgnoreCase);

    /// <summary>The window whose settings the open context menu changes.</summary>
    private GameWindowStack.Entry? menuOwner;

    /// <summary>Values of adapters whose slider was moved.</summary>
    private readonly Dictionary<string, string> values = new();

    /// <summary>What the client would report while this window is drawn, over the sample values.</summary>
    private Dictionary<string, string> TextsFor(GameWindowStack.Entry entry)
    {
        var look = this.menuOwner?.Look ?? new WindowLook();
        var texts = new Dictionary<string, string>
        {
            ["window_alpha_value"] = look.WindowAlpha.ToString(),
            ["font_alpha_value"] = look.FontAlpha.ToString(),
        };
        if (this.hasTyped && entry == Chat)
        {
            texts["chat_entry"] = this.typed is null ? "" : $"{Channel(entry).Label}: {this.typed}|";
        }

        if (entry.Info is { } info && this.ctx.Reference.Infos.TryGetValue(info, out var answer))
        {
            (texts["info_title"], texts["info_text"]) = (answer[0], answer[1]);
        }

        return texts;
    }

    private static (string Label, string Command) Channel(GameWindowStack.Entry chat) =>
        Defaults.GetValueOrDefault(chat.Look?.Channel ?? "", Defaults["Say"]);

    private void Type(string? text)
    {
        this.typed = text;
        this.hasTyped = true;
        Refill();
    }

    private void StartTyping()
    {
        if (Chat is not null)
        {
            Type("");
        }
    }

    /// <summary>While the line is open it takes every key.</summary>
    private bool TypeKey(Key key)
    {
        if (this.typed is null || key == Key.F11)
        {
            return false;
        }

        switch (key)
        {
            case Key.Escape:
                Type(null);
                return true;
            case Key.Back:
                if (this.typed.Length > 0)
                {
                    Type(this.typed[..^1]);
                }

                return true;
            case Key.Enter:
                string text = this.typed.Trim();
                this.typed = null;
                if (text.Length > 0)
                {
                    Send(text);
                }

                Refill();
                return true;
            default:
                return false;
        }
    }

    private void Send(string text)
    {
        if (Chat is not { } chat)
        {
            return;
        }

        string command = Channel(chat).Command;
        if (text[0] == '/')
        {
            int cut = text.IndexOf(' ');
            command = (cut < 0 ? text[1..] : text[1..cut]).ToLowerInvariant();
            text = cut < 0 ? "" : text[(cut + 1)..].Trim();
            if (command is "bonuses" or "realm" or "relic")
            {
                ShowInfo(command);
                return;
            }
            if (command == "send")
            {
                cut = text.IndexOf(' ');
                if (cut > 0)
                {
                    Say(WHISPER, $"You send, \"{text[(cut + 1)..]}\" to {text[..cut]}.");
                }

                return;
            }
        }
        if (text.Length == 0 || !Channels.TryGetValue(command, out var line))
        {
            return;
        }

        Say(line.Channel, string.Format(line.Format, SampleData.For("stats_name", 0, this.ctx.Reference), text));
    }

    /// <summary>A line in the chat, unless its channel is switched off in the chat settings.</summary>
    private void Say(int channel, string text)
    {
        var config = Find("chat_config");
        var box = config?.Node.Elements("CheckBoxDef").FirstOrDefault(b => Xml.Tx(b, "ControlId") == $"{1000 + channel}");
        if (box is not null && ClientData.IsTicked(box) == this.ctx.Options.Checked.Contains(box))
        {
            return;
        }

        string label = $"{5000 + channel}";
        int color = this.ctx.Options.ChatColors.GetValueOrDefault(label, ClientData.ChatColor("chat_config", label) ?? 0);
        Chat?.Lines.Add($"~{this.ctx.Reference.Colors[$"index_color_{color}"]}{text}");
    }

    /// <summary>
    /// The chat settings: a click on a line selects it, one on a colour gives the
    /// line that colour.
    /// </summary>
    private bool ClickInChatConfig(XElement def, string id)
    {
        if (id.Length != 4 || !(id[0] == '3' || id[0] == '4' && this.chatLine is not null))
        {
            return false;
        }

        if (this.chatLine is not null)
        {
            this.ctx.Options.Checked.Remove(this.chatLine);
        }

        if (id[0] == '4')
        {
            this.ctx.Options.ChatColors["5" + Xml.Tx(this.chatLine, "ControlId")[1..]] = int.Parse(id) - 4000;
        }

        this.chatLine = id[0] == '3' ? def : null;
        if (this.chatLine is not null)
        {
            this.ctx.Options.Checked.Add(this.chatLine);
        }

        Refill();
        return true;
    }

    /// <summary>The line selected in the chat settings.</summary>
    private XElement? chatLine;

    /// <summary>The buttons of the chat, the channel and emoticon windows, and the context menus.</summary>
    private bool ClickInChat(Item item, XElement def)
    {
        string id = Xml.Tx(def, "ControlId");
        if (IsChat(item.Entry))
        {
            if (id is not ("1001" or "1004"))
            {
                return false;
            }

            if (Find(id == "1001" ? "emoticon" : "channel") is not { } window)
            {
                return false;
            }

            double height = RenderMath.Num(Xml.Tx(window.Node, "Height"));
            this.stage.OpenContext(window, new Point(this.stage.Mouse.X, this.stage.Mouse.Y - height));
            return true;
        }

        if (item.Def.Id.Equals("chat_config", StringComparison.OrdinalIgnoreCase))
        {
            return ClickInChatConfig(def, id);
        }

        if (item.Def.Id.Equals("channel", StringComparison.OrdinalIgnoreCase))
        {
            this.stage.CloseContext();
            Type(Chat is null ? null : Xml.TxDisplay(def, "Label").Trim() + " ");
            return true;
        }

        if (item.Def.Id.Equals("emoticon", StringComparison.OrdinalIgnoreCase))
        {
            if (ClientData.EmoteOf(def) is not { } line)
            {
                return true;
            }

            this.stage.CloseContext();
            Say(EMOTE, line);
            Refill();
            return true;
        }

        return this.stage.InContext(item) && ClickInMenu(item, def, XmlEdit.EventOf(def));
    }

    private void OpenContextMenu(Item item, Point at)
    {
        if (OfTheClient(item.Def))
        {
            return;
        }

        bool main = IsChat(item.Entry) && item.Entry.Input && item.Entry.Tab == 0;
        if (WindowEvents.ContextMenu(this.pkg, item.Def.Node, main) is not { } menu)
        {
            return;
        }

        this.menuOwner = item.Entry;
        this.stage.OpenContext(menu, at, this.stage.InContext(item) ? item : null);
    }

    private bool ClickInMenu(Item item, XElement def, string ev)
    {
        if (this.menuOwner is not { } owner)
        {
            return true;
        }

        var look = owner.Look ?? new WindowLook();
        string label = Xml.Tx(def, "Label");

        switch (ev)
        {
            case "ContextOnMessageAndChannel":
                this.stage.CloseContext();
                if (!this.model.Stack.Contains("chat_config"))
                {
                    Open("chat_config");
                }

                break;

            case "ContextOnAddChatWindow":
                this.stage.CloseContext();
                NameTabs(owner);
                string name = "New Window";
                for (int n = 2; owner.Tabs.Contains(name); n++)
                {
                    name = "New Window " + n;
                }

                owner.Tabs.Add(name);
                owner.ActiveTab = name;
                owner.Look = new WindowLook();
                break;

            case "ContextOnDeleteChatWindow":
                this.stage.CloseContext();
                if (owner.Tabs.Count <= 1)
                {
                    this.model.Stack.Close(owner);
                }
                else
                {
                    int tab = owner.Tab;
                    owner.Tabs.RemoveAt(tab);
                    if (tab < owner.Looks.Count)
                    {
                        owner.Looks.RemoveAt(tab);
                    }

                    owner.ActiveTab = owner.Tabs[Math.Min(tab, owner.Tabs.Count - 1)];
                }
                break;

            case "ContextOnRenameChatWindow":
                this.stage.CloseContext();
                Rename(owner);
                break;

            case "ContextSetFontSize" when int.TryParse(label, out int size):
                owner.Look = look with { FontSize = size };
                this.stage.CloseContext();
                break;

            case "ContextSetDefaultChannel":
                owner.Look = look with { Channel = label };
                this.stage.CloseContext();
                break;

            default:
                if (WindowEvents.SubMenu(this.pkg, def) is { } sub && item.Picture.Elements
                        .FirstOrDefault(el => ReferenceEquals(el.Def, def)) is { } row)
                {
                    this.stage.OpenContext(sub, new Point(item.Box.Right, item.Box.Y + row.Bounds.Bottom
                        - RenderMath.Num(Xml.Tx(sub.Node, "Height"))), item);
                }

                return true;
        }
        Refill();
        return true;
    }

    /// <summary>A chat outside the arrangement starts with the tab its XML declares.</summary>
    private void NameTabs(GameWindowStack.Entry chat)
    {
        if (chat.Tabs.Count == 0)
        {
            chat.Tabs.Add(Xml.Tx(Find(chat.Id)?.Node, "TabName"));
        }
    }

    private async void Rename(GameWindowStack.Entry chat)
    {
        if (TopLevel.GetTopLevel(this.stage) is not Window window)
        {
            return;
        }

        NameTabs(chat);
        int tab = chat.Tab;
        string? name = await TextPrompt.AskAsync(window, "Rename Window", "New Name:", chat.Tabs[tab],
            said => chat.Tabs.Where((_, i) => i != tab).Contains(said.Trim()) ? "There is already a tab of that name." : null);
        if (name is null)
        {
            return;
        }

        chat.Tabs[tab] = chat.ActiveTab = name.Trim();
        Refill();
    }

    /// <summary>A knob was moved to one of the places of its slider.</summary>
    private void Slide(Item item, RenderedElement slider, int tick)
    {
        string ev = XmlEdit.EventOf(slider.Def), adapter = SampleData.AdapterOf(slider.Def);
        if (this.menuOwner is { } owner && ev is "ContextSetWindowAlpha" or "ContextSetFontAlpha")
        {
            var look = owner.Look ?? new WindowLook();
            owner.Look = ev == "ContextSetWindowAlpha" ? look with { WindowAlpha = tick + 1 } : look with { FontAlpha = tick + 1 };
        }
        else if (adapter.Length > 0)
        {
            this.values[adapter] = tick.ToString();
        }
        else
        {
            this.ctx.Options.Slid[slider.Def] = tick / Math.Max(1, RenderMath.Num(Xml.Tx(slider.Def, "Numticks"), 100) - 1);
        }

        Refill();
    }
}

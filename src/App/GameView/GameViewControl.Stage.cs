using System.Globalization;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using SkiaSharp;

namespace TokaZerkUIConfig.App.GameView;

public sealed partial class GameViewControl
{
    /// <summary>
    /// The screen: a backdrop and the open windows on top of it. One control, because
    /// the drawing order is the stack order and the hit testing has to run from the front.
    /// </summary>
    private sealed class Stage : Control
    {
        private readonly GameViewControl host;

        private IReadOnlyList<Item> items = Array.Empty<Item>();

        /// <summary>Closed windows that are only shown while they are pointed out.</summary>
        private IReadOnlyList<Item> closed = Array.Empty<Item>();

        /// <summary>The open menus, each belonging to the one before it. A click beside them closes all.</summary>
        private readonly List<Item> context = new();

        /// <summary>The menus opened so far, which keep their transparency.</summary>
        private readonly Dictionary<string, GameWindowStack.Entry> looks = new();

        /// <summary>The slider whose knob is held.</summary>
        private (Item Item, RenderedElement Slider)? sliding;

        private GameWindowStack.Entry? dragging;
        private Point grabbedAt;

        private (Item Item, XElement Def)? hot;
        private bool down;

        /// <summary>The open menu of a combo box, <c>Row</c> being the one under the mouse.</summary>
        private (XElement Combo, IImage Image, Rect Box, int Row)? menu;

        /// <summary>The tooltip, and the element or the spell effect it belongs to.</summary>
        private (object Of, IImage Image, Rect Box)? tip;

        /// <summary>Where the mouse was last.</summary>
        public Point Mouse { get; private set; }

        public bool HasContext => this.context.Count > 0;

        public bool InContext(Item item) => this.context.Contains(item);

        public Stage(GameViewControl host)
        {
            this.host = host;
            Focusable = true;
        }

        private Bitmap? backdrop;

        public Bitmap? Backdrop
        {
            get => this.backdrop;
            set
            {
                this.backdrop?.Dispose();
                this.backdrop = value;
                InvalidateVisual();
            }
        }

        public void Show(IReadOnlyList<Item> items)
        {
            foreach (var old in this.items.Except(items))
            {
                old.Picture.Image.Dispose();
            }

            this.items = items;
            this.hot = null;
            this.menu = null;
            this.tip = null;
            for (int i = 0; i < this.context.Count; i++)
            {
                this.context[i].Show(this.host.Draw(this.context[i].Def, this.context[i].Entry, null, false));
            }

            InvalidateVisual();
        }

        public void ShowClosed(IReadOnlyList<Item> closed)
        {
            foreach (var old in this.closed)
            {
                old.Picture.Image.Dispose();
            }

            this.closed = closed;
            InvalidateVisual();
        }

        /// <summary>Other values: draw only the windows that show one of them.</summary>
        public void Update(IReadOnlySet<string> changed)
        {
            bool any = false;
            foreach (var item in this.items.Concat(this.context))
            {
                if (!this.host.Shows(item.Def, changed))
                {
                    continue;
                }

                bool hot = this.hot?.Item == item;
                item.Show(this.host.Draw(item.Def, item.Entry, hot ? this.hot!.Value.Def : null, hot && this.down));
                any = true;
            }
            if (!any)
            {
                return;
            }
            // The time left runs in the tooltip of an effect as well.
            if (this.tip?.Of is int)
            {
                ShowTip(WindowAt(Mouse), WindowAt(Mouse) is { } over ? Mouse - over.Box.Position : default, again: true);
            }

            InvalidateVisual();
        }

        /// <summary>Open a context menu, over the <paramref name="parent"/> it belongs to or alone.</summary>
        public void OpenContext(WindowDef def, Point at, Item? parent = null)
        {
            int keep = parent is null ? 0 : this.context.IndexOf(parent) + 1;
            this.RemoveContext(keep);

            if (!this.looks.TryGetValue(def.Id, out var entry))
            {
                this.looks[def.Id] = entry = new GameWindowStack.Entry { Id = def.Id };
            }

            var item = new Item(entry, def, this.host.Draw(def, entry, null, false));
            var size = item.Picture.Size;
            entry.Position = new Point(
                Math.Round(Math.Clamp(at.X, 0, Math.Max(0, Bounds.Width - size.Width))),
                Math.Round(Math.Clamp(at.Y, 0, Math.Max(0, Bounds.Height - size.Height))));
            this.context.Add(item);
            InvalidateVisual();
        }

        public void CloseContext()
        {
            if (this.context.Contains(this.hot?.Item!))
            {
                this.hot = null;
            }

            this.RemoveContext(0);
            InvalidateVisual();
        }

        /// <summary>Free all pictures, the view is no longer shown.</summary>
        public void Clear()
        {
            this.RemoveContext(0);
            this.Show([]);
            this.ShowClosed([]);
        }

        private void RemoveContext(int from)
        {
            foreach (var item in this.context.Skip(from))
            {
                item.Picture.Image.Dispose();
            }

            this.context.RemoveRange(from, this.context.Count - from);
        }

        public override void Render(DrawingContext context)
        {
            var full = new Rect(Bounds.Size);
            if (this.backdrop is { } picture)
            {
                DrawCovering(context, picture, full);
            }
            else
            {
                context.FillRectangle(PlainBackdrop, full);
            }

            using (context.PushRenderOptions(new Avalonia.Media.RenderOptions
                   {
                       BitmapInterpolationMode = IsPixelExact ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality,
                   }))
            {
                foreach (var item in this.items.Concat(this.context))
                {
                    context.DrawImage(item.Picture.Image, new Rect(item.Picture.Size), item.Box);
                }

                if (this.menu is { } menu)
                {
                    context.DrawImage(menu.Image, new Rect(menu.Box.Size), menu.Box);
                }

                if (this.tip is { } tip)
                {
                    context.DrawImage(tip.Image, new Rect(tip.Box.Size), tip.Box);
                }
            }

            this.DrawHighlights(context, full);

            if (this.host.ShowsFonts)
            {
                foreach (var item in this.items)
                {
                    this.DrawFonts(context, item);
                }
            }
        }

        private void DrawHighlights(DrawingContext context, Rect full)
        {
            var highlighted = this.items.Where(item => this.host.IsHighlighted(item.Def)).Concat(this.closed).ToList();
            if (highlighted.Count == 0)
            {
                return;
            }

            context.FillRectangle(HighlightDimming, full);
            foreach (var item in highlighted)
            {
                context.DrawImage(item.Picture.Image, new Rect(item.Picture.Size), item.Box);
                context.DrawRectangle(null, new Pen(HighlightBrush, 2 * this.host.scale), item.Box);
            }

            // Last, so that no window covers a name.
            foreach (var item in highlighted)
            {
                this.DrawFileName(context, item, highlighted, full);
            }
        }

        private void DrawFileName(DrawingContext context, Item item, IReadOnlyList<Item> highlighted, Rect full)
        {
            int scale = this.host.scale;
            var typeface = new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.Bold);
            var text = new FormattedText(
                Path.GetFileName(item.Def.File), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 15 * scale, Brushes.White);
            var size = new Size(text.Width + 12 * scale, text.Height + 4 * scale);

            // Beside flat windows, because they are often stacked. Above all others, or inside when there is no room.
            var at = item.Box.Height < 60 * scale
                ? new Point(item.Box.Right, item.Box.Center.Y - size.Height / 2)
                : new Point(item.Box.X, item.Box.Y < size.Height ? item.Box.Y : item.Box.Y - size.Height);
            if (at.X >= item.Box.Right && highlighted.Any(other => other != item && other.Box.Intersects(new Rect(at, size))))
            {
                at = at.WithX(item.Box.X - size.Width);
            }

            at = new Point(
                Math.Clamp(at.X, 0, Math.Max(0, full.Width - size.Width)),
                Math.Clamp(at.Y, 0, Math.Max(0, full.Height - size.Height)));
            context.FillRectangle(HighlightLabel, new Rect(at, size));
            context.DrawText(text, at + new Point(6 * scale, 2 * scale));
        }

        private static readonly IBrush HighlightDimming = new SolidColorBrush(Color.Parse("#90101010"));

        private static readonly IBrush HighlightBrush = new SolidColorBrush(Color.Parse("#38A59D"));

        private static readonly IBrush HighlightLabel = new SolidColorBrush(Color.Parse("#1F6B65"));

        private void DrawFonts(DrawingContext context, Item item)
        {
            string fonts = this.host.FontsOf(item.Def);
            if (fonts.Length == 0)
            {
                return;
            }

            var typeface = new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.Bold);
            var text = new FormattedText(fonts, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 16 * this.host.scale, Brushes.White)
            {
                MaxTextWidth = item.Box.Width,
                TextAlignment = TextAlignment.Center,
            };
            context.DrawRectangle(FontLabelBackground, FontLabelBorder, item.Box.Deflate(0.5));
            context.DrawText(text, new Point(item.Box.X, item.Box.Center.Y - text.Height / 2));
        }

        private static readonly IBrush FontLabelBackground = new SolidColorBrush(Color.Parse("#B0101010"));

        private static readonly IPen FontLabelBorder = new Pen(new SolidColorBrush(Color.Parse("#38A59D")));

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);

            var p = Mouse = e.GetPosition(this);
            this.tip = null;
            if (this.menu is { } menu)
            {
                // Any click closes it, one on a row picks that first.
                this.menu = null;
                if (menu.Box.Contains(p))
                {
                    FourthQuickbar.Pick(menu.Combo, RowAt(menu.Combo, menu.Box, p), this.host.ctx.Options);
                    // Another map no longer follows the character.
                    if (menu.Combo.Parent is { } map && Xml.NameOf(map) == "map_window"
                        && map.Elements("ButtonDef").FirstOrDefault(b => Xml.Tx(b, "ControlId") == "1006") is { } follow)
                    {
                        this.host.ctx.Options.Checked.Add(follow);
                    }
                }
                this.host.Refill();
                return;
            }
            bool right = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
            var hit = WindowAt(p);
            if (hit is not null && this.context.Contains(hit))
            {
                if (right)
                {
                    if (Xml.Tx(hit.Def.Node, "ContextTemplateName").Length > 0)
                    {
                        this.host.OpenContextMenu(hit, p);
                    }

                    return;
                }
                e.Pointer.Capture(this);
                if (SliderUnder(hit, p) is { } held)
                {
                    Slide(hit, held, p);
                }
                else if (ControlAt(hit, p - hit.Box.Position) is { } entry)
                {
                    this.down = true;
                    SetHot((hit, entry), force: true);
                }
                return;
            }
            CloseContext();
            if (hit is not { } item)
            {
                return;
            }

            var at = p - item.Box.Position;

            if (right)
            {
                this.host.OpenContextMenu(item, p);
                return;
            }

            e.Pointer.Capture(this);
            this.host.model.Stack.Raise(item.Entry);

            if (item.Picture.CloseBox.Contains((float)at.X, (float)at.Y))
            {
                this.host.model.Stack.Close(item.Entry);
                this.host.Refill();
                return;
            }

            this.pressedAt = p;

            // Raised: the list order changed, the pictures did not.
            this.items = this.items.Where(i => i != item).Append(item).ToList();
            InvalidateVisual();

            // Any spot moves the window, a control once it is dragged. With Shift also a
            // slider, a tab or whatever else reacts to the press alone.
            bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (!shift && item.Picture.ChatTabs.FirstOrDefault(t => t.Cell.Contains((float)at.X, (float)at.Y)).Name is { } chatTab)
            {
                item.Entry.ActiveTab = chatTab;
                this.host.Refill();
            }
            else if (!shift && ClientBars.PageStep(item.Def, at.X, at.Y) is var step and not 0)
            {
                item.Entry.Page = (item.Entry.Page + step + ClientBars.Pages) % ClientBars.Pages;
                this.host.Refill();
            }
            else if (!shift && Grip(item, at))
            {
                (this.resizing, this.grabbedAt) = (item, p);
            }
            else if (!shift && GroupUnder(item, at) is { } row)
            {
                if (!this.host.ctx.Options.Toggled.Remove(row))
                {
                    this.host.ctx.Options.Toggled.Add(row);
                }

                this.host.Refill();
            }
            else if (!shift && SliderUnder(item, p) is { } slider)
            {
                Slide(item, slider, p);
            }
            else if (!shift && ComboAt(item, at) is { } combo)
            {
                OpenMenu(item, combo);
            }
            else if (!shift && ControlAt(item, at) is { } def)
            {
                this.down = true;
                SetHot((item, def), force: true);
            }
            else
            {
                Take(item, p);
            }
        }

        /// <summary>Where the left button went down.</summary>
        private Point pressedAt;

        private void Take(Item item, Point p)
        {
            this.dragging = item.Entry;
            this.grabbedAt = p - item.Entry.Position;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var p = Mouse = e.GetPosition(this);

            // A control that is dragged takes the window along instead of being clicked.
            if (this.down && this.hot is { } held && !this.context.Contains(held.Item)
                && (Math.Abs(p.X - this.pressedAt.X) >= 5 || Math.Abs(p.Y - this.pressedAt.Y) >= 5))
            {
                this.down = false;
                SetHot(null, force: true);
                Take(held.Item, this.pressedAt);
            }

            if (this.dragging is not null)
            {
                // Whole pixels, or the image would be resampled.
                var to = p - this.grabbedAt;
                this.dragging.Position = new Point(Math.Round(to.X), Math.Round(to.Y));
                InvalidateVisual();
                return;
            }

            if (this.resizing is { } sized)
            {
                Resize(sized, p);
                return;
            }
            if (this.sliding is { } slide)
            {
                Slide(slide.Item, slide.Slider, p);
                return;
            }
            if (this.down)
            {
                return;
            }

            if (this.menu is { } menu)
            {
                int row = menu.Box.Contains(p) ? RowAt(menu.Combo, menu.Box, p) : menu.Row;
                if (row != menu.Row && MenuImage(menu.Combo, row) is { } image)
                {
                    this.menu = menu with { Image = image, Row = row };
                    InvalidateVisual();
                }
                return;
            }

            var item = WindowAt(p);
            ShowTip(item, item is null ? default : p - item.Box.Position);
            var def = item is null ? null : ControlAt(item, p - item.Box.Position);
            SetHot(def is null ? null : (item!, def), force: false);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            e.Pointer.Capture(null);
            this.dragging = null;
            this.sliding = null;
            this.resizing = null;

            if (!this.down || this.hot is not { } hot)
            {
                return;
            }

            this.down = false;

            // Let go somewhere else means changed one's mind.
            var at = e.GetPosition(this) - hot.Item.Box.Position;
            if (ReferenceEquals(ControlAt(hot.Item, at), hot.Def))
            {
                string? tab = hot.Item.Picture.Elements
                    .FirstOrDefault(el => ReferenceEquals(el.Def, hot.Def))
                    ?.TabAt((float)at.X, (float)at.Y);
                this.host.Click(hot.Item, hot.Def, tab);
            }
            if (this.hot is not null)
            {
                SetHot(this.hot, force: true);
            }
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            ShowTip(null, default);
        }

        /// <summary>The wheel scrolls the list under the mouse, the chat from its end.</summary>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            var p = e.GetPosition(this);
            if (WindowAt(p) is not { } item)
            {
                return;
            }

            var at = p - item.Box.Position;
            if (item.Picture.Elements.LastOrDefault(el => el.Visible && el.HiddenRows > 0
                    && el.Bounds.Contains((float)at.X, (float)at.Y)) is not { } list)
            {
                return;
            }

            int by = Math.Sign(e.Delta.Y) * (list.Tag == "ChatControlDef" ? 1 : -1);
            var scrolled = this.host.ctx.Options.Scrolled;
            scrolled[list.Def] = Math.Clamp(scrolled.GetValueOrDefault(list.Def) + by, 0, list.HiddenRows);
            item.Show(this.host.Draw(item.Def, item.Entry, null, false));
            InvalidateVisual();
            e.Handled = true;
        }

        private static (XElement, int)? GroupUnder(Item item, Point at)
        {
            foreach (var el in item.Picture.Elements)
            {
                if (el.Visible && el.GroupAt((float)at.X, (float)at.Y) is { } group)
                {
                    return (el.Def, group);
                }
            }

            return null;
        }

        private static RenderedElement? SliderUnder(Item item, Point p)
        {
            var at = p - item.Box.Position;
            return item.Picture.Elements.LastOrDefault(el => el.Visible
                && el.Tag is "HorizontalSliderDef" or "VerticalSliderDef" && el.Bounds.Contains((float)at.X, (float)at.Y));
        }

        private void Slide(Item item, RenderedElement slider, Point p)
        {
            this.sliding = (item, slider);
            var at = p - item.Box.Position;
            this.host.Slide(item, slider, ElementRenderer.SliderTick(this.host.ctx, slider, (float)at.X, (float)at.Y));
        }

        private Item? resizing;

        /// <summary>
        /// The grip of a window: the lower right corner where the window can be
        /// resized, on the chat the button in its upper right one.
        /// </summary>
        private static bool Grip(Item item, Point at)
        {
            if (item.Picture.Elements.Any(el => Xml.Tx(el.Def, "ControlId") == "TwoWayResizeTopRight"
                    && el.Bounds.Contains((float)at.X, (float)at.Y)))
            {
                return true;
            }

            var size = DeclaredSize(item);
            var inside = at - item.Picture.Origin;
            return Xml.Tx(item.Def.Node, "BottomRightResizeButton") == "true"
                && new Rect(size.Width - 16, size.Height - 16, 16, 16).Contains(inside);
        }

        private void Resize(Item item, Point p)
        {
            var entry = item.Entry;
            bool chat = item.Picture.ChatTabs.Count > 0;
            var size = DeclaredSize(item);
            int Least(string tag) => (int)Math.Max(40, RenderMath.Num(Xml.Tx(item.Def.Node, tag)));
            int w = Math.Max(Least("MinWidth"), (int)Math.Round(size.Width + p.X - this.grabbedAt.X));
            int h = Math.Max(Least("MinHeight"), (int)Math.Round(size.Height + (chat ? this.grabbedAt.Y - p.Y : p.Y - this.grabbedAt.Y)));
            // By the upper corner the lower edge stays where it is.
            if (chat)
            {
                entry.Position += new Point(0, size.Height - h);
            }

            this.grabbedAt += new Point(w - size.Width, chat ? size.Height - h : h - size.Height);
            entry.Size = (w, h);
            item.Show(this.host.Draw(item.Def, entry, null, false));
            InvalidateVisual();
        }

        /// <summary>
        /// The values of the character stand beside the window: left of it, or right where
        /// there is no room. A name stands below the middle of its button, or above it.
        /// </summary>
        private void ShowTip(Item? item, Point at, bool again = false)
        {
            if (item?.Def == ClientBars.Effects && ClientBars.EffectAt(this.host.ctx, at.X) is { } effect)
            {
                int place = (int)(at.X / item.Box.Height);
                if (!again && this.tip?.Of is int shown && shown == place)
                {
                    return;
                }

                using var bmp = Overlays.Tooltip(this.host.ctx, effect);
                this.tip = (place, SkiaImage.ToAvalonia(bmp), new Rect(
                    Math.Min(item.Box.X + place * item.Box.Height, Bounds.Width - bmp.Width),
                    item.Box.Bottom + bmp.Height < Bounds.Height ? item.Box.Bottom + 1 : item.Box.Y - bmp.Height, bmp.Width, bmp.Height));
                InvalidateVisual();
                return;
            }
            var over = item?.Picture.Elements.LastOrDefault(el => el.Visible
                && el.Bounds.Contains((float)at.X, (float)at.Y) && Xml.Tx(el.Def, "ToolTipID").Length > 0);
            if (ReferenceEquals(over?.Def, this.tip?.Of))
            {
                return;
            }

            this.tip = null;
            if (over is not null)
            {
                using var bmp = Overlays.Tooltip(this.host.ctx, over.Def);
                if (bmp is not null)
                {
                    double x = item!.Box.X - bmp.Width;
                    if (x < 0)
                    {
                        x = item.Entry.Position.X + Math.Max(DeclaredSize(item).Width, item.Picture.Size.Width);
                    }

                    double y = Math.Min(item.Box.Y + over.Bounds.Top + 1, Bounds.Height - bmp.Height);
                    if (!ClientData.IsValueTooltip(Xml.Tx(over.Def, "ToolTipID")))
                    {
                        x = Math.Min(item.Box.X + over.Bounds.MidX, Bounds.Width - bmp.Width);
                        y = item.Box.Y + over.Bounds.Bottom;
                        if (y + bmp.Height > Bounds.Height)
                        {
                            y = item.Box.Y + over.Bounds.Top - bmp.Height;
                        }
                    }
                    this.tip = (over.Def, SkiaImage.ToAvalonia(bmp), new Rect(x, y, bmp.Width, bmp.Height));
                }
            }
            InvalidateVisual();
        }

        private void OpenMenu(Item item, RenderedElement combo)
        {
            if (MenuImage(combo.Def, -1) is not { } image)
            {
                return;
            }

            double y = item.Box.Y + combo.Bounds.Bottom;
            if (y + image.Size.Height > Bounds.Height)
            {
                y = item.Box.Y + combo.Bounds.Top - image.Size.Height;
            }

            this.menu = (combo.Def, image, new Rect(new Point(item.Box.X + combo.Bounds.Left, y), image.Size), -1);
        }

        private IImage? MenuImage(XElement combo, int row)
        {
            this.host.ctx.Options.Look = this.items.FirstOrDefault(i => i.Def.Node == combo.Parent)?.Entry.Look;
            using var bmp = Overlays.Menu(this.host.ctx, combo, row);
            this.host.ctx.Options.Look = null;
            return bmp is null ? null : SkiaImage.ToAvalonia(bmp);
        }

        private int RowAt(XElement combo, Rect box, Point p) => (int)((p.Y - box.Y) / Overlays.MenuRow(this.host.ctx, combo));

        /// <summary>The combo box under the mouse, its arrow included.</summary>
        private static RenderedElement? ComboAt(Item item, Point at) =>
            item.Picture.Elements.LastOrDefault(el => el.Tag == "ComboBoxDef" && el.Visible
                && new SKRect(el.Bounds.Left, el.Bounds.Top, el.PaintedRight, el.Bounds.Bottom).Contains((float)at.X, (float)at.Y));

        /// <summary>Redraws only the window whose control changed.</summary>
        private void SetHot((Item Item, XElement Def)? hot, bool force)
        {
            if (!force && ReferenceEquals(this.hot?.Def, hot?.Def))
            {
                return;
            }

            if (this.hot is { } old && old.Item != hot?.Item)
            {
                old.Item.Show(this.host.Draw(old.Item.Def, old.Item.Entry, null, false));
            }

            this.hot = hot;
            if (hot is { } now)
            {
                // In game the rows of a context menu do not light up, only those of its submenus.
                now.Item.Show(this.host.Draw(now.Item.Def, now.Item.Entry, this.context.FirstOrDefault() == now.Item ? null : now.Def, this.down));
            }

            InvalidateVisual();
        }

        private Item? WindowAt(Point p) => this.items.Concat(this.context).LastOrDefault(i =>
            i.Box.Contains(p)
            && (new Rect(i.Entry.Position, DeclaredSize(i)).Contains(p)
                || TopmostAt(i.Picture.Elements, p - i.Box.Position) is not null));

        private static Size DeclaredSize(Item i) => i.Entry.Size is { } s ? new(s.W, s.H) : new(
            RenderMath.Num(Xml.Tx(i.Def.Node, "Width")), RenderMath.Num(Xml.Tx(i.Def.Node, "Height")));

        /// <summary>The control under the mouse that reacts to a click.</summary>
        private static XElement? ControlAt(Item item, Point at)
        {
            float x = (float)at.X, y = (float)at.Y;
            return item.Picture.Elements.LastOrDefault(el =>
                el.Visible && el.Bounds.Contains(x, y)
                && (el.Tag == "TabsDef" ? el.TabAt(x, y) is not null
                    : el.Tag is "CheckBoxDef" or "ButtonDef" or "InvisibleButtonDef"
                        or "HorizontalResizeButtonDef" or "HorizontalResizeImageButtonDef"))?.Def;
        }

        private static RenderedElement? TopmostAt(IReadOnlyList<RenderedElement> elements, Point at) =>
            elements.LastOrDefault(el => el.Visible && el.Bounds.Contains((float)at.X, (float)at.Y));

        /// <summary>Is one pixel of the game exactly one, two, … pixels of the monitor?</summary>
        private bool IsPixelExact
        {
            get
            {
                if (TopLevel.GetTopLevel(this) is not { } top || this.TransformToVisual(top) is not { } matrix)
                {
                    return true;
                }

                double scale = matrix.M11 * top.RenderScaling;
                return Math.Abs(scale - Math.Round(scale)) < 0.001;
            }
        }

        private static readonly IBrush PlainBackdrop = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#6a6a6a"), 0),
                new GradientStop(Color.Parse("#565656"), 0.45),
                new GradientStop(Color.Parse("#363636"), 0.70),
                new GradientStop(Color.Parse("#202020"), 1),
            },
        };

        private static void DrawCovering(DrawingContext context, IImage picture, Rect area)
        {
            double scale = Math.Max(area.Width / picture.Size.Width, area.Height / picture.Size.Height);
            var shown = area.Size / scale;
            context.DrawImage(picture, new Rect(picture.Size).CenterRect(new Rect(shown)), area);
        }
    }
}

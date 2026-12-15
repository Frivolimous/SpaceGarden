using Godot;

namespace SpaceGarden;

// The Crawlers view's list (step 7c; DESIGN.md, Crawlers > Display), in the Crawlers window (CrawlersWindow) while
// that view is on: a row per crawler, lowest health first (the old list had no order), updating live. Each row: its
// type, its health as a percentage in the health gradient, its action in its command's colour ("Frustrated by X"
// with a cause) and "Loves to X" in the preference's colour, in columns. Hovering a row rings that crawler in the
// garden (Hovered); tapping it selects the crawler and opens its card (Picked). Past MaxRows it scrolls.
public partial class CrawlerList : MarginContainer
{
    const double RefreshSeconds = 0.25;
    const int MaxRows = 12;
    static readonly Color ShamanInk = Colors.White, EliteInk = new(0xF2C14EFF);
    const string MarkTip = "Mark this crawler for the Shaman to execute. You can take it back until a Shaman starts the job.";
    const string UnmarkTip = "Take the mark back. No Shaman has started the job yet.";

    public event Action<Crawler?>? Hovered;
    public event Action<Crawler>? Picked;

    readonly List<Row> rows = new();
    ScrollContainer scroll = null!;
    VBoxContainer column = null!;
    Label empty = null!;
    double refreshTimer;
    Row? hovered;
    readonly List<Crawler> sorted = new();

    // The garden shown (the Execute buttons mark in it).
    Garden? shown;

    // The crawler selected now (its row lit).
    public Crawler? Selected;

    sealed partial class Row : PanelContainer
    {
        public Crawler? Crawler;
        public Label Type = null!, Health = null!, Action = null!, Loves = null!;
        public TextureRect Blessed = null!; // the Shaman's sparkle, while blessed
        public ConfirmButton Mark = null!; // Execute: a faint ✕ that asks first while it can be marked, red once marked
    }

    public CrawlerList()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        Build();
    }

    // At a new text size: built again.
    public void Restyle()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        rows.Clear();
        hovered = null;
        Build();
        refreshTimer = 0;
    }

    void Build()
    {
        // In the card's own padding (as Card.Inline), the rows' hover ground reaching a little into it.
        int x = UiStyle.Px(12) - UiStyle.Space1, y = UiStyle.Px(10) - UiStyle.Hair;
        AddThemeConstantOverride("margin_left", x);
        AddThemeConstantOverride("margin_right", x);
        AddThemeConstantOverride("margin_top", y);
        AddThemeConstantOverride("margin_bottom", y);
        var outer = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        outer.AddThemeConstantOverride("separation", 0);
        AddChild(outer);
        scroll = new ScrollContainer
        {
            MouseFilter = MouseFilterEnum.Pass,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        outer.AddChild(scroll);
        column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 0);
        scroll.AddChild(column);
        empty = new Label
        {
            Text = "No crawlers live now.", MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            LabelSettings = UiStyle.FontSmall(UiStyle.TextDim),
        };
        outer.AddChild(UiStyle.Padded(empty, UiStyle.Space1, 0, 0, 0));
    }

    Row MakeRow()
    {
        var row = new Row { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
        row.AddThemeStyleboxOverride("panel", Ground(Colors.Transparent));
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", UiStyle.Space2);
        row.AddChild(line);
        Label Cell(LabelSettings look, float width, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            var label = new Label
            {
                MouseFilter = MouseFilterEnum.Ignore, LabelSettings = look, HorizontalAlignment = align,
                CustomMinimumSize = new Vector2(width, 0),
            };
            line.AddChild(label);
            return label;
        }
        row.Type = Cell(UiStyle.FontBody(UiStyle.TextDim), UiStyle.Px(70));
        // Blessed by a Shaman: a small white sparkle (the Shrine's shape, in Bless's white) after its type, in a slot
        // kept when not, so the columns hold (Jeremy, playtest 3, Dec 13).
        row.Blessed = new TextureRect
        {
            Texture = Textures.Shape(Shape.Sparkle), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(UiStyle.Px(10), UiStyle.Px(10)), SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        line.AddChild(row.Blessed);
        row.Health = Cell(UiStyle.FontBody(), UiStyle.Px(50), HorizontalAlignment.Right); // (room for "150%")
        // (The action takes the room left, so "Loves to X" lines up on the right whatever the action says.)
        row.Action = Cell(UiStyle.FontBody(), UiStyle.Px(96));
        row.Action.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.Loves = Cell(UiStyle.FontBody(), 0, HorizontalAlignment.Right);
        // Execute (7e): a faint ✕ at the row's end, red once marked; here rather than on the crawler's card, and one
        // click marks it, with no confirm step (Jeremy, playtest 3, Dec 14: the confirm widened it into a word). A
        // second click takes the mark back until a Shaman starts the job (Jeremy, playtest 3, Dec 14). Kept in place,
        // unseen, when it can't be marked, so the columns hold.
        row.Mark = new ConfirmButton("", "Execute?", MarkTip, ConfirmButton.Glyph.Cross, asks: false);
        row.Mark.Confirmed += () =>
        {
            if (row.Crawler is not { } c || shown is not { } g) return;
            if (c.Flagged ? g.UnflagCrawler(c) : g.FlagCrawler(c)) refreshTimer = 0;
        };
        line.AddChild(row.Mark);
        row.MouseEntered += () => Hover(row);
        row.MouseExited += () =>
        {
            if (hovered == row) Hover(null);
        };
        row.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
            row.AcceptEvent();
            if (row.Crawler is { Dead: false } crawler) Picked?.Invoke(crawler); // (Widget selects it and pulses it)
        };
        column.AddChild(row);
        rows.Add(row);
        return row;
    }

    static StyleBoxFlat Ground(Color colour) => new()
    {
        BgColor = colour,
        CornerRadiusTopLeft = UiStyle.RadiusPopup, CornerRadiusTopRight = UiStyle.RadiusPopup,
        CornerRadiusBottomLeft = UiStyle.RadiusPopup, CornerRadiusBottomRight = UiStyle.RadiusPopup,
        ContentMarginLeft = UiStyle.Space1, ContentMarginRight = UiStyle.Space1,
        ContentMarginTop = UiStyle.Hair, ContentMarginBottom = UiStyle.Hair,
    };

    void Hover(Row? row)
    {
        hovered = row;
        Hovered?.Invoke(row?.Crawler);
        Paint();
    }

    // The hovered row on the hover ground, the selected one on the pressed ground (ui-style.md 2.3, States).
    void Paint()
    {
        foreach (var row in rows)
        {
            var colour = row == hovered ? UiStyle.HoverFill : row.Crawler != null && row.Crawler == Selected ? UiStyle.PressFill : Colors.Transparent;
            ((StyleBoxFlat)row.GetThemeStylebox("panel")).BgColor = colour;
        }
    }

    public void RefreshNow() => refreshTimer = 0;

    public void Update(Garden garden, double delta)
    {
        shown = garden;
        if (!Visible || (refreshTimer -= delta) > 0) return;
        refreshTimer = RefreshSeconds;
        sorted.Clear();
        sorted.AddRange(garden.Colony.Crawlers);
        sorted.Sort((a, b) => a.Health != b.Health ? a.Health.CompareTo(b.Health) : a.Id.CompareTo(b.Id));
        for (int i = 0; i < sorted.Count; i++)
        {
            var row = i < rows.Count ? rows[i] : MakeRow();
            var c = sorted[i];
            row.Visible = true;
            row.Crawler = c;
            row.Type.Text = Card.CrawlerName(c.Type.Kind);
            // A crawler flagged for Execute (7e): its type in Danger. A Shaman's in white and an Elite's in gold, so the
            // special crawlers stand out (Jeremy, playtest 3, Dec 13 and 15).
            row.Type.LabelSettings.FontColor = c.Flagged ? UiStyle.Danger : c.Type.Kind switch
            {
                CrawlerKind.Shaman => ShamanInk,
                CrawlerKind.Elite => EliteInk,
                _ => UiStyle.TextDim,
            };
            row.Blessed.Modulate = c.Blessed > 0 ? Colors.White : Colors.Transparent;
            row.Health.Text = Card.HealthText(c.Health);
            row.Health.LabelSettings.FontColor = Card.HealthInk(c.Health);
            row.Action.Text = CommandLook.Action(c);
            row.Action.LabelSettings.FontColor = Card.CommandInk(c.Command);
            row.Loves.Text = CommandLook.Loves(c);
            row.Loves.LabelSettings.FontColor = Card.CommandInk(c.Preference);
            bool markable = garden.Colony.CanFlag(c), takeBack = garden.Colony.CanUnflag(c);
            row.Mark.Disabled = !markable && !takeBack;
            row.Mark.MouseFilter = markable || takeBack ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            row.Mark.TooltipText = takeBack ? UnmarkTip : MarkTip;
            row.Mark.Lit = c.Flagged;
            row.Mark.Modulate = markable || c.Flagged ? Colors.White : Colors.Transparent;
        }
        for (int i = sorted.Count; i < rows.Count; i++)
        {
            rows[i].Visible = false;
            rows[i].Crawler = null;
        }
        empty.GetParent<Control>().Visible = empty.Visible = sorted.Count == 0;
        scroll.Visible = sorted.Count > 0;
        // As tall as its rows, up to MaxRows (then it scrolls).
        float rowHeight = rows.Count > 0 ? rows[0].GetCombinedMinimumSize().Y : 0;
        scroll.CustomMinimumSize = new Vector2(0, rowHeight * Math.Min(sorted.Count, MaxRows));
        // The hovered row's crawler may have changed places: the ring follows the row under the pointer.
        if (hovered != null) Hovered?.Invoke(hovered.Visible ? hovered.Crawler : null);
        Paint();
    }

    // Shown or hidden (it forgets its hover when hidden).
    public void SetShown(bool shown)
    {
        if (Visible == shown) return;
        Visible = shown;
        refreshTimer = 0;
        if (!shown && hovered != null) Hover(null);
    }
}

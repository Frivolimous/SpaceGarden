using Godot;

namespace SpaceGarden;

// The Hub's panel (DESIGN.md, The Hub): a window of its own (see FloatingWindow), opened by the upgrades button on the
// Hub's toolbar and closed by it or its ✕ (or the Hub pruned). Its header shows the points to spend; under it, the
// pool's progress to the next point as a bar across the window and a line saying it. Then a row for every kind's path
// (Hubs.Paths) under Parts, Wildflowers and Hub, each section a grid two rows wide: the kind's shape and name in its
// ink, what its next level gives ("Next: +20% genes", or its milestone), its levels as pips (a milestone's larger),
// and a button to buy the next, its cost in points. A kind the garden hasn't grown yet is a quiet "Not discovered"
// line in a slot as high as a row. Reset levels sits in a footer. Buying is the rules' (Garden.BuyHubLevel): the widget does it on BuyPressed.
// Its look: ui-style.md 3.9.
public partial class HubPanel : FloatingWindow
{
    public event Action<NodeKind>? BuyPressed;
    // Respec (Jeremy, Nov 3): every path back to 0, the points refunded but a level's worth (Garden.RespecHub).
    public event Action? RespecPressed;
    ConfirmButton respec = null!;
    Control footer = null!;

    const double RefreshSeconds = 0.25;
    // (At the text size.)
    static float RowWidth => UiStyle.Px(320);
    static float BuyWidth => UiStyle.Px(44);
    static int ColumnGap => UiStyle.Px(8);
    static int RowGap => UiStyle.Px(4);
    static int RowPadX => UiStyle.Px(8);
    static int RowPadY => UiStyle.Px(6);
    static int LabelAbove => UiStyle.Px(12);
    static int LabelBelow => UiStyle.Px(6);

    public static readonly Color HueInk = UiStyle.KindInk(NodeKind.Hub);

    sealed class PathRow
    {
        public required HubPath Path;
        public required Color Ink;
        public required PanelContainer Row;
        public required StyleBoxFlat Style;
        public required PathGlyph Glyph;
        public required Label Name, Detail;
        public required LevelPips Pips;
        public required Button Buy;
        public required string Milestones;
        public bool? Known; // how it is dressed now
    }

    // When the Hub's next point comes, at the rate genes find it now (GardenStats.HubGenesPerHour): "25m", or nothing
    // while no genes are finding it.
    // Under a minute it counts down live, steadily, through the countdown given (each readout keeps its own).
    public static string? NextPointEta(Garden garden, double growthSpeed, Countdown? countdown = null)
    {
        double perSecond = GardenStats.HubGenesPerHour(garden) / 3600 * growthSpeed;
        double? wait = perSecond > 0 ? Math.Max(0, garden.NextPointCost - garden.HubPool) / perSecond : null;
        if (countdown != null) wait = countdown.Track(wait, Card.Clock);
        return wait is { } seconds ? Card.Eta(seconds) : null;
    }

    // The same as an aside: " (in 25m)", or "".
    public static string NextPointIn(Garden garden, double growthSpeed, Countdown? countdown = null) =>
        NextPointEta(garden, growthSpeed, countdown) is { } eta ? $" (in {eta})" : "";

    readonly Countdown pointCountdown = new();

    readonly List<PathRow> rows = new();
    VBoxContainer sections = null!;
    MarginContainer rowsBox = null!;

    // Between the rows and the scrollbar while it shows.
    static int BarGap => UiStyle.Px(8);
    ScrollContainer scroll = null!;
    Label poolText = null!;
    PoolBar poolBar = null!;
    double refreshTimer;

    public HubPanel() : base("Hub", "Close the Hub") { }

    protected override void Restyled() => refreshTimer = 0;

    protected override void BuildPage()
    {
        rows.Clear();
        Note.LabelSettings = UiStyle.FontSmallStrong(HueInk);
        Note.HorizontalAlignment = HorizontalAlignment.Right;

        // The pool: how far it is to the next point, as a bar and a line under it.
        var pool = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        pool.AddThemeConstantOverride("separation", UiStyle.Px(6));
        pool.AddChild(poolBar = new PoolBar());
        pool.AddChild(poolText = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontSmall(Dim) });
        Column.AddChild(pool);

        // The sections, stacked: Parts, Wildflowers, Hub (the paths keep their order within each). They scroll, with
        // the Almanac's thin bar, when the window would be higher than the screen allows (see Fit); the header, the
        // pool and the footer stay put.
        sections = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sections.AddThemeConstantOverride("separation", 0);
        scroll = new ScrollContainer
        {
            MouseFilter = MouseFilterEnum.Pass,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        // (The rows end BarGap short of the bar while it shows: see Fit.)
        rowsBox = UiStyle.Padded(sections, 0, 0, 0, 0);
        rowsBox.MouseFilter = MouseFilterEnum.Pass;
        rowsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(rowsBox);
        Column.AddChild(scroll);
        void Section(string title, Func<NodeSpec, bool> which)
        {
            var paths = Hubs.Paths.Where(p => which(NodeSpecs.All[p.Kind])).ToList();
            if (paths.Count == 0) return;
            var label = UiStyle.SectionLabel(new Label { Text = title, MouseFilter = MouseFilterEnum.Ignore });
            // (The first sits a body gap under the pool's line already.)
            sections.AddChild(UiStyle.Padded(label, 0, sections.GetChildCount() == 0 ? LabelAbove - BodyGap : LabelAbove, 0, LabelBelow));
            var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
            grid.AddThemeConstantOverride("h_separation", ColumnGap);
            grid.AddThemeConstantOverride("v_separation", RowGap);
            foreach (var path in paths) grid.AddChild(Row(path));
            // (A lone last row keeps to its column: an empty one beside it.)
            if (paths.Count % 2 == 1)
                grid.AddChild(new Control { CustomMinimumSize = new Vector2(RowWidth, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
            sections.AddChild(grid);
        }
        Section("Parts", s => !s.IsWild && s.Kind != NodeKind.Hub);
        Section("Wildflowers", s => s.IsWild);
        Section("Hub", s => s.Kind == NodeKind.Hub);

        // The footer: Reset levels, at the bottom right.
        respec = new ConfirmButton("Reset levels", "Confirm reset",
            $"Every path back to level 0, its points refunded but {UiStyle.Num(Tuning.HubRespecCost)} (a level's worth)");
        respec.Confirmed += () => RespecPressed?.Invoke();
        var foot = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        foot.AddChild(respec);
        Column.AddChild(footer = UiStyle.Padded(foot, 0, UiStyle.Space1, 0, 0));
        scroll.CustomMinimumSize = sections.GetCombinedMinimumSize(); // (until Fit)
    }

    // The most of the screen's height it takes (Jeremy, playtest 3, Dec 13: "max height of panel to 70% of screen height").
    const float ScreenShare = 0.7f;

    // Its height for a screen this size: all of its sections while they fit (no bar), else ScreenShare of the screen
    // (and never past FloatingWindow.MaxHeight), the sections scrolling, the window as much wider as the bar and a gap need so
    // the bar never sits on the rows.
    public void Fit(Vector2 screen)
    {
        var content = sections.GetCombinedMinimumSize();
        float others = GetCombinedMinimumSize().Y - scroll.CustomMinimumSize.Y;
        // (Whole pixels: a fraction here left its bottom edge and Reset levels flickering a pixel up and down.)
        float high = Mathf.Floor(Mathf.Min(content.Y, Mathf.Max(UiStyle.Px(120), Mathf.Min(MaxHeight(screen), screen.Y * ScreenShare) - others)));
        bool scrolls = high < content.Y;
        int gap = scrolls ? BarGap : 0;
        if (rowsBox.GetThemeConstant("margin_right") != gap) rowsBox.AddThemeConstantOverride("margin_right", gap);
        float wide = content.X + (scrolls ? UiStyle.ScrollWidth + gap : 0);
        var size = new Vector2(wide, high);
        if (scroll.CustomMinimumSize != size) scroll.CustomMinimumSize = size;
    }

    // A kind's path: its glyph, name and what its levels give, its pips, and the button for the next level.
    Control Row(HubPath path)
    {
        var spec = NodeSpecs.All[path.Kind];
        var ink = UiStyle.KindInk(GardenView.Rgb(spec.Rgb));
        // (The white kinds, the passive ones and the Amplifier and Resistor, get the plain raised look: an ink-tinted
        // border in white would be the brightest thing in the panel.)
        var style = RowStyle(UiStyle.IsWhite(ink) ? null : ink);
        var row = new TipPanel
        {
            MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(RowWidth, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        row.AddThemeStyleboxOverride("panel", style);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", UiStyle.Px(8));
        row.AddChild(line);

        var glyph = new PathGlyph(spec.Shape, ink);
        line.AddChild(glyph);
        var words = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center,
        };
        words.AddThemeConstantOverride("separation", 0);
        var name = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontBodyStrong(ink) };
        var detail = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, // (never cut mid-word: the whole of it is in the tooltip)
            LabelSettings = UiStyle.FontSmall(Dim),
        };
        words.AddChild(name);
        words.AddChild(detail);
        line.AddChild(words);
        var pips = new LevelPips(path, ink) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        line.AddChild(pips);

        var buy = new Button
        {
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(BuyWidth, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        UiStyle.Style(buy, UiStyle.ButtonKind.PrimarySmall, HueInk);
        buy.Pressed += () => BuyPressed?.Invoke(path.Kind);
        line.AddChild(buy);

        // Its milestones, in the row's tooltip.
        string milestones = $"Each level: {path.PerLevel}.\n"
            + string.Join("\n", path.Milestones.Select(m => $"Level {m.Level} ({path.Cost(m.Level)} points): {m.Text}."));
        rows.Add(new PathRow
        {
            Path = path, Ink = ink, Row = row, Style = style, Glyph = glyph, Name = name, Detail = detail, Pips = pips, Buy = buy,
            Milestones = milestones,
        });
        return row;
    }

    static StyleBoxFlat RowStyle(Color? ink)
    {
        var style = UiStyle.Raised(ink);
        style.ContentMarginLeft = style.ContentMarginRight = RowPadX;
        style.ContentMarginTop = style.ContentMarginBottom = RowPadY;
        return style;
    }

    // An undiscovered kind's row: no box, only its padding at the sides.
    static StyleBoxEmpty Bare => new() { ContentMarginLeft = RowPadX, ContentMarginRight = RowPadX };

    // A discovered row's height (its name over one line of detail, in its padding). An undiscovered row's slot is as
    // high, its one line in the middle, so a section's grid keeps an even rhythm whichever rows are known.
    static float RowHeight => RowPadY * 2 + Mathf.Ceil(UiStyle.SemiBold.GetHeight(UiStyle.SizeBody)) + Mathf.Ceil(UiStyle.Medium.GetHeight(UiStyle.SizeSmall));

    protected override void Opened() => refreshTimer = 0;

    // Shows at once: a level just bought.
    public void RefreshNow() => refreshTimer = 0;

    // Every frame: follows the pointer while its header is held, keeps it on the screen, and refreshes the rows a few
    // times a second.
    public void Update(Garden garden, double growthSpeed, Vector2 pointer, Vector2 screen, double delta)
    {
        Fit(screen);
        Place(pointer, screen, GetCombinedMinimumSize());
        if (!IsOpen || !Visible || (refreshTimer -= delta) > 0) return;
        refreshTimer = RefreshSeconds;
        Note.Text = $"{OfCap(garden.HubPoints, Tuning.HubPointCap)} points";
        NoteFull(garden.HubPoints >= Tuning.HubPointCap ? UiStyle.KindInk(NodeKind.Hub) : null);
        NoteGauge(garden.HubPoints, Tuning.HubPointCap, UiStyle.KindInk(NodeKind.Hub));
        footer.Visible = garden.HubLevelsBought > 0;
        poolBar.Progress = (float)Math.Clamp(garden.HubPool / garden.NextPointCost, 0, 1);
        // One line: "8,112 / 20,000 genes to the next point · 0.2/s · 37m" (the rate genes find the Hub now, and when
        // the point comes at it).
        double perSecond = GardenStats.HubGenesPerHour(garden) / 3600;
        poolText.Text = $"{UiStyle.Num(Math.Floor(garden.HubPool), garden.NextPointCost)} genes to the next point · {UiStyle.Rate(perSecond)}/s"
            + (NextPointEta(garden, growthSpeed, pointCountdown) is { } eta ? $" · {eta}" : "");
        foreach (var row in rows)
        {
            var kind = row.Path.Kind;
            bool found = garden.Tracking.Discovered.ContainsKey(kind);
            int level = garden.HubLevel(kind);
            if (row.Known != found)
            {
                // (An unknown kind gives nothing away, not even its hue: no box, one faint line.)
                row.Known = found;
                row.Glyph.Known = found;
                row.Row.AddThemeStyleboxOverride("panel", found ? row.Style : Bare);
                row.Row.CustomMinimumSize = new Vector2(RowWidth, found ? 0 : RowHeight);
                row.Name.Text = NodeSpecs.All[kind].Name;
                row.Name.Visible = row.Pips.Visible = row.Buy.Visible = found;
                row.Detail.LabelSettings.FontColor = found ? Dim : UiStyle.TextFaint;
            }
            row.Pips.Level = level;
            if (!found)
            {
                row.Detail.Text = row.Row.TooltipText = "Not discovered";
                continue;
            }
            // What the next level gives: its milestone, or each level's share.
            int max = row.Path.MaxLevel;
            // (Complete: everything the path now gives, a line each; Jeremy, Nov 7. No "Complete:" heading since playtest 3,
            // Dec 14: it took too much room, and Max on the button says it.)
            row.Detail.Text = level >= max ? string.Join("\n", row.Path.CompleteLines())
                : row.Path.MilestoneAt(level + 1) is { } next ? $"Next: {next.Text}" : $"Next: {row.Path.PerLevel}";
            // (The row's line may be clipped: the tooltip has the whole of it, then the path's milestones.)
            string tip = level >= max ? row.Milestones : $"{row.Detail.Text}.\n{row.Milestones}";
            if (row.Row.TooltipText != tip) row.Row.TooltipText = tip;
            if (level >= max)
            {
                row.Buy.Text = "Max";
                row.Buy.Disabled = true;
                continue;
            }
            int cost = row.Path.Cost(level + 1);
            row.Buy.Text = cost == 1 ? "1 pt" : $"{UiStyle.Num(cost)} pts";
            row.Buy.Disabled = !garden.CanBuyHubLevel(kind);
        }
    }
}

// A kind's shape in its ink (16 px), or a faint "?" in a ring while the garden hasn't grown one.
public partial class PathGlyph : Control
{
    readonly Shape shape;
    readonly Color ink;
    bool known = true;

    public bool Known
    {
        get => known;
        set
        {
            if (value == known) return;
            known = value;
            QueueRedraw();
        }
    }

    public PathGlyph(Shape shape, Color ink)
    {
        this.shape = shape;
        this.ink = ink;
        CustomMinimumSize = new Vector2(UiStyle.Px(18), UiStyle.Px(18));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        if (!known)
        {
            var faint = UiStyle.TextFaint;
            DrawArc(c, 6.5f, 0, Mathf.Tau, 28, faint, ToolButton.Stroke, true);
            UiStyle.ResetScale(this); // (the ? is sized already)
            var font = UiStyle.SemiBold;
            var extent = font.GetStringSize("?", HorizontalAlignment.Left, -1, UiStyle.SizeLabel);
            DrawString(font, c + new Vector2(-extent.X / 2, font.GetAscent(UiStyle.SizeLabel) - extent.Y / 2), "?",
                HorizontalAlignment.Left, -1, UiStyle.SizeLabel, faint);
            return;
        }
        ToolButton.DrawShape(this, c, shape, 9, UiStyle.GlyphShade);
        ToolButton.DrawShape(this, c, shape, 8, ink);
    }
}

// A path's levels as a row of pips (ui-style.md 3.9): 6 px circles 4 px apart, a bought level's filled in the ink, the
// rest a faint ring; a milestone's pip is larger (8 px).
public partial class LevelPips : Control
{
    // (At the text size.)
    static float Pip => 6 * UiStyle.Scale;
    static float Milestone => 8 * UiStyle.Scale;
    static float Gap => 4 * UiStyle.Scale;
    static float Ring => 1.5f * UiStyle.Scale;
    readonly HubPath path;
    readonly Color ink;
    int level = -1;

    public int Level
    {
        get => level;
        set
        {
            if (value == level) return;
            level = value;
            QueueRedraw();
        }
    }

    public LevelPips(HubPath path, Color ink)
    {
        this.path = path;
        this.ink = ink;
        // (Every row's alike: room for the longest path, with a milestone's extra at each end.)
        CustomMinimumSize = new Vector2(UiStyle.Px((6 + 4) * Hubs.Paths.Max(p => p.MaxLevel) - 4 + (8 - 6)), UiStyle.Px(12));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        for (int i = 1; i <= path.MaxLevel; i++)
        {
            // (Set against the right, beside the button, so a short path's pips don't leave a hole there.)
            var c = new Vector2(Size.X - (Milestone - Pip) / 2 - Pip / 2 - (Pip + Gap) * (path.MaxLevel - i), Size.Y / 2);
            float radius = (path.MilestoneAt(i) != null ? Milestone : Pip) / 2;
            if (i <= level) DrawCircle(c, radius, ink, true, -1, true);
            else DrawArc(c, radius - Ring / 2, 0, Mathf.Tau, 20, UiStyle.TextFaint, Ring, true);
        }
    }
}

// The pool's progress to the next point: a 6 px bar across the window, a sunken track (edged, so it shows while
// empty) filled in the Hub's ink.
public partial class PoolBar : Control
{
    float progress;

    public float Progress
    {
        get => progress;
        set
        {
            if (Mathf.IsEqualApprox(value, progress)) return;
            progress = value;
            QueueRedraw();
        }
    }

    public PoolBar()
    {
        CustomMinimumSize = new Vector2(UiStyle.Px(120), UiStyle.Px(6));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw() => UiStyle.DrawProgress(this, new Rect2(Vector2.Zero, Size), progress, HubPanel.HueInk, edged: false);
}

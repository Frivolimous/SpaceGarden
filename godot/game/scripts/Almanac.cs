using Godot;

namespace SpaceGarden;

// The Almanac (DESIGN.md, Step 4): a window of its own over the desktop (see FloatingWindow), opened and closed by its
// slot in the core's menu or its ✕, moved by dragging its header and resized by the grip in its corner. It keeps its
// place and size until the garden quits.
//
// Tabs across the top: the Journal, Basics, the Codex (step 5d) and Evolutions (5c), Stats if player-facing graphs come. The Journal is the
// garden's moments, newest first, under a heading for each day of its life ("Day 2"), each with the time on that day.
// The Codex lists the kinds the garden has discovered (only those: a kind is discovered the first time it grows), each
// with what it does and when it was first found, under Structure, Flowers, Wildflowers and Fruit, then the crawler
// types born (step 7f). Evolutions lists the
// garden's evolutions (see RefreshEvolutions). Basics is the garden's general rules, a heading and a paragraph each
// (Core's Basics, Jeremy's words of Dec 3), the same for every garden. The page scrolls under the wheel, by its bar, or dragged from anywhere on
// it (Jeremy, Dec 1; see DragScroll).
public partial class Almanac : FloatingWindow
{
    const double RefreshSeconds = 1;
    // As it first opens, and its least size (at the text size).
    public static float Width => UiStyle.Px(420);
    public static float Height => UiStyle.Px(520);
    static Vector2 MinSize => new(UiStyle.Px(300), UiStyle.Px(240));

    static readonly Color GeneInk = UiStyle.Gene;
    // A wild flower discovered: the accent, in the Journal and the away note.
    public static readonly Color DiscoveryInk = UiStyle.Accent;
    static readonly Color EvolutionInk = UiStyle.KindInk(NodeKind.Bloomling); // a Bloomling's green

    VBoxContainer list = null!, basics = null!, codex = null!, evolutions = null!;
    ScrollContainer scroll = null!;
    Button journalTab = null!, basicsTab = null!, codexTab = null!, evolutionsTab = null!;
    Page page;
    Tracking? shownFor; // whose journal it shows (a new garden has a new one), and how much of it
    int shownEntries, shownKinds = -1;
    double refreshTimer;
    (Vector2 Pointer, Vector2 Size)? resize; // while the grip is held: where the pointer and the size started
    Vector2 size = new(Width, Height);
    float sizeScale = UiStyle.Scale; // the text size its size was set at

    // Drag to scroll: a press on the page (not its bar) that moves past DragThreshold scrolls it; less is a click.
    DragScroll pageDrag = new(DragThreshold);
    static float DragThreshold => UiStyle.Px(6);
    bool wasDown; // the left button, last frame (polled, as the pointer is)

    // Being moved, resized or its page dragged: it takes the pointer even off its edge.
    public override bool Dragging => base.Dragging || resize != null || pageDrag.Dragging;

    public Almanac() : base("Almanac", "Close the Almanac") { }

    // Built again at a new text size: as large for its text as it was, on the page it was showing, its lists made again.
    protected override void Restyled()
    {
        size = (size * UiStyle.Scale / sizeScale).Round().Max(MinSize);
        sizeScale = UiStyle.Scale;
        pageDrag = new DragScroll(DragThreshold);
        shownFor = null;
        codexFor = null;
        evolutionsShown = null;
        ShowPage(page);
    }

    protected override void BuildPage()
    {
        CustomMinimumSize = MinSize;

        // The tabs (above the header's divider, the first tab's name under the title), then the page.
        var tabs = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        tabs.AddThemeConstantOverride("separation", 0);
        AddTabs(UiStyle.Padded(tabs, HeaderLeft - WindowTab.Pad, 0, HeaderRight, 0));
        var group = new ButtonGroup();
        tabs.AddChild(journalTab = Tab("Journal", group, () => ShowPage(Page.Journal)));
        tabs.AddChild(basicsTab = Tab("Basics", group, () => ShowPage(Page.Basics)));
        tabs.AddChild(codexTab = Tab("Codex", group, () => ShowPage(Page.Codex)));
        tabs.AddChild(evolutionsTab = Tab("Evolutions", group, () => ShowPage(Page.Evolutions)));
        journalTab.SetPressedNoSignal(true);
        // The page scrolls up under the divider; its bar keeps 4 px to the window's edge, its room always held so
        // the page is as wide whether or not it scrolls.
        // (Under the page, room for the grip on the corner, so the bar ends above it.)
        PadBody(BodyPad, 0, ScrollEdge, AlmanacGrip.Side + 2 * GripInset);
        scroll = new ScrollContainer
        {
            MouseFilter = MouseFilterEnum.Pass,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        Column.AddChild(scroll);
        var pages = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        // (The page ends 8 px short of the bar, as the Hub's rows do.)
        var padded = UiStyle.Padded(pages, 0, PageTop, UiStyle.Px(8), 0);
        padded.MouseFilter = MouseFilterEnum.Pass;
        padded.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(padded);
        list = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", EntryGap);
        pages.AddChild(list);
        basics = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        basics.AddThemeConstantOverride("separation", 0);
        pages.AddChild(basics);
        BuildBasics();
        codex = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        codex.AddThemeConstantOverride("separation", 0);
        pages.AddChild(codex);
        evolutions = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        evolutions.AddThemeConstantOverride("separation", 0);
        pages.AddChild(evolutions);

        // The resize grip, on the window's bottom right corner.
        var grip = new AlmanacGrip();
        grip.AnchorLeft = grip.AnchorRight = grip.AnchorTop = grip.AnchorBottom = 1;
        grip.OffsetLeft = grip.OffsetTop = -(AlmanacGrip.Side + GripInset);
        grip.OffsetRight = grip.OffsetBottom = -GripInset;
        grip.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
            resize = (grip.GetGlobalRect().Position + press.Position, size);
            AcceptEvent();
        };
        Overlay.AddChild(grip);
    }

    // The page's measures (ui-style.md 3.10).
    static int GripInset => UiStyle.Px(2);
    static int ScrollEdge => UiStyle.Px(4);
    static int PageTop => UiStyle.Px(8);
    static int EntryGap => UiStyle.Px(4);
    static int HeadingAbove => UiStyle.Px(16);
    static int HeadingBelow => UiStyle.Px(4);
    static int TimeWidth => UiStyle.Px(40);
    static int TimeGap => UiStyle.Px(10);
    static int CardGap => UiStyle.Px(8);

    // A heading on a page ("DAY 4", "PARTS"): a section label with HeadingAbove over it (but the page's first, which
    // has the page's top) and HeadingBelow under. gap: what its column already puts between its children.
    static Control Heading(string text, Color? colour, bool first, int gap)
    {
        var label = UiStyle.SectionLabel(new Label { Text = text, MouseFilter = MouseFilterEnum.Pass }, colour);
        var box = UiStyle.Padded(label, 0, first ? 0 : HeadingAbove - gap, 0, HeadingBelow - gap);
        box.MouseFilter = MouseFilterEnum.Pass;
        return box;
    }

    public enum Page { Journal, Basics, Codex, Evolutions }

    // Basics: each topic's heading, then its paragraph in the body text. Built once; it never changes.
    void BuildBasics()
    {
        foreach (var (title, text) in Basics.Topics)
        {
            basics.AddChild(Heading(title, null, basics.GetChildCount() == 0, 0));
            basics.AddChild(new Label
            {
                Text = text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Pass,
                LabelSettings = UiStyle.FontBody(Ink),
            });
        }
    }

    // Shows a page, its tab chosen.
    public void ShowPage(Page page)
    {
        this.page = page;
        list.Visible = page == Page.Journal;
        basics.Visible = page == Page.Basics;
        codex.Visible = page == Page.Codex;
        evolutions.Visible = page == Page.Evolutions;
        // (Set quietly, so the others are let go by hand: the group only does that for a click.)
        journalTab.SetPressedNoSignal(page == Page.Journal);
        basicsTab.SetPressedNoSignal(page == Page.Basics);
        codexTab.SetPressedNoSignal(page == Page.Codex);
        evolutionsTab.SetPressedNoSignal(page == Page.Evolutions);
        scroll.ScrollVertical = 0;
        refreshTimer = 0;
    }

    // A tab across the top (see WindowTab).
    static Button Tab(string name, ButtonGroup group, Action picked)
    {
        var tab = new WindowTab(name, group);
        tab.Toggled += on =>
        {
            if (on) picked();
        };
        return tab;
    }

    protected override void Opened()
    {
        refreshTimer = 0;
        scroll.ScrollVertical = 0; // the newest at the top
    }

    // Dev aid (--almanacsize): its size, at 100% text.
    public void Resize(Vector2 to)
    {
        size = (to * UiStyle.Scale).Max(MinSize);
        sizeScale = UiStyle.Scale;
    }

    protected override void LetGo()
    {
        base.LetGo();
        resize = null;
        pageDrag.Release();
    }

    // Every frame: follows the pointer while its header or grip is held, keeps it on the screen, and refreshes its
    // moments now and then.
    public void Update(Garden garden, Vector2 pointer, Vector2 screen, double delta)
    {
        if (resize is var (from, start) && Input.IsMouseButtonPressed(MouseButton.Left))
        {
            size = (start + pointer - from).Max(MinSize);
            sizeScale = UiStyle.Scale;
        }
        Place(pointer, screen, size);
        FollowDrag(pointer);

        if (!IsOpen || (refreshTimer -= delta) > 0) return;
        refreshTimer = RefreshSeconds;
        var tracking = garden.Tracking;
        Note.Text = $"Day {Tracking.DayOf(tracking.Age)}, {Tracking.ClockOf(tracking.Age)}";
        if (basics.Visible) return; // (the same always)
        if (codex.Visible)
        {
            RefreshCodex(tracking);
            return;
        }
        if (evolutions.Visible)
        {
            RefreshEvolutions(garden);
            return;
        }
        if (tracking == shownFor && tracking.Journal.Count == shownEntries) return;
        shownFor = tracking;
        shownEntries = tracking.Journal.Count;
        foreach (var child in list.GetChildren()) child.QueueFree();
        int day = 0;
        // (The time, smaller, drops to its moment's first line's baseline.)
        int drop = UiStyle.BaselineDrop(UiStyle.Medium, UiStyle.SizeBody, UiStyle.Medium, UiStyle.SizeSmall);
        for (int i = tracking.Journal.Count - 1; i >= 0; i--)
        {
            var entry = tracking.Journal[i];
            if (Tracking.DayOf(entry.Age) != day)
            {
                day = Tracking.DayOf(entry.Age);
                list.AddChild(Heading($"Day {day}", Tint, list.GetChildCount() == 0, EntryGap));
            }
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
            row.AddThemeConstantOverride("separation", TimeGap);
            var time = UiStyle.Padded(new Label
            {
                Text = Tracking.ClockOf(entry.Age),
                CustomMinimumSize = new Vector2(TimeWidth, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                MouseFilter = MouseFilterEnum.Pass,
                LabelSettings = UiStyle.FontSmall(UiStyle.TextFaint),
            }, 0, drop, 0, 0);
            time.SizeFlagsVertical = SizeFlags.ShrinkBegin; // level with its moment's first line
            row.AddChild(time);
            row.AddChild(new Label
            {
                // (Saves from before the text pass, Nov 9, hold "Wild flower discovered: …": shown in today's word.)
                Text = entry.Text.Replace("Wild flower", "Wildflower"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Pass,
                LabelSettings = UiStyle.FontBody(Colour(entry.Kind)),
            });
            list.AddChild(row);
        }
    }

    // Drag to scroll: a press that starts on the page (not its bar, the header or the grip) holds it; past the
    // threshold the page follows the pointer until it's let go.
    void FollowDrag(Vector2 pointer)
    {
        bool down = Input.IsMouseButtonPressed(MouseButton.Left);
        if (down && !wasDown && IsOpen && Visible && resize == null && !base.Dragging && OnPage(pointer))
            pageDrag.Press(pointer.Y, scroll.ScrollVertical);
        else if (!down && pageDrag.Held)
            pageDrag.Release();
        wasDown = down;
        if (pageDrag.Move(pointer.Y) is not float to) return;
        scroll.ScrollVertical = Mathf.RoundToInt(to);
        // (At the page's top or foot it stops short: held from there, so turning back moves it at once.)
        if (Math.Abs(scroll.ScrollVertical - to) > 1) pageDrag.Stopped(pointer.Y, scroll.ScrollVertical);
    }

    bool OnPage(Vector2 point) =>
        scroll.GetGlobalRect().HasPoint(point)
        && !(scroll.GetVScrollBar() is { Visible: true } bar && bar.GetGlobalRect().HasPoint(point));

    // A press on the page that turned into a drag isn't a click (a card's bin, let go over it after a drag).
    bool DragNotClick() => pageDrag.Dragging;

    // The Codex: the kinds discovered, under Structure, Flowers, Wildflowers and Fruit (NodeSpecs.SectionOf), each in the order first found, as cards two
    // to a row (see EntryCard): its shape and name in its hue, what it does (and a wild flower's quirk), and when it was
    // first found.
    void RefreshCodex(Tracking tracking)
    {
        int kinds = tracking.Discovered.Count + tracking.CrawlersFound.Count;
        if (tracking == codexFor && kinds == shownKinds) return;
        codexFor = tracking;
        shownKinds = kinds;
        foreach (var child in codex.GetChildren()) child.QueueFree();
        var found = tracking.Discovered.OrderBy(d => d.Value).ThenBy(d => d.Key).Select(d => (Spec: NodeSpecs.All[d.Key], Age: d.Value)).ToList();
        void Section(string title, CodexSection section)
        {
            var kinds = found.Where(f => NodeSpecs.SectionOf(f.Spec) == section).ToList();
            if (kinds.Count == 0) return;
            codex.AddChild(Heading(title, null, codex.GetChildCount() == 0, 0));
            var grid = Cards();
            bool sharedShown = false;
            foreach (var (spec, age) in kinds)
            {
                string when = spec.Kind == NodeKind.Core ? "From the start" : $"Found day {Tracking.DayOf(age)}, {Tracking.ClockOf(age)}";
                // The fruits that all do the same (burr, note, Watts, Berries) share one card, where the first of them
                // found would be: all four named, each one's shape in its hue (Jeremy, Dec 2).
                if (spec.Description == NodeBase.FruitText)
                {
                    if (sharedShown) continue;
                    sharedShown = true;
                    var same = NodeSpecs.All.Values.Where(s => s.Description == NodeBase.FruitText).OrderBy(s => s.Name).ToList();
                    grid.AddChild(EntryCard(string.Join(", ", same.Select(s => s.Name)), spec.Shape, UiStyle.Text,
                        spec.Description, when, icons: same.Select(s => (s.Shape, GardenView.Rgb(s.Rgb))).ToList()));
                    continue;
                }
                grid.AddChild(EntryCard(spec.Name, spec.Shape, GardenView.Rgb(spec.Rgb),
                    spec.Description, // (a wildflower's quirk is its card's alone: Jeremy, Nov 4)
                    when));
            }
            codex.AddChild(grid);
        }
        // (Jeremy, Dec 1: the parts split in two, structure and flowers.)
        Section("Structure", CodexSection.Structure);
        Section("Flowers", CodexSection.Flowers);
        Section("Wildflowers", CodexSection.Wildflowers);
        Section("Fruit", CodexSection.Fruit);
        // The crawler types born so far (step 7f), in the order first born: a circle in the newborn's orange, as every
        // body starts (its colour after that is its command's, not its type's).
        if (tracking.CrawlersFound.Count == 0) return;
        codex.AddChild(Heading("Crawlers", null, codex.GetChildCount() == 0, 0));
        var crawlers = Cards();
        foreach (var (kind, age) in tracking.CrawlersFound.OrderBy(f => f.Value).ThenBy(f => f.Key))
            crawlers.AddChild(EntryCard(Card.CrawlerName(kind), Shape.Circle, GardenView.BornTint,
                CrawlerTypes.All[kind].Description, $"First born day {Tracking.DayOf(age)}, {Tracking.ClockOf(age)}"));
        codex.AddChild(crawlers);
    }

    Tracking? codexFor;

    // Evolutions (step 5c; Jeremy, Oct 31): every level the garden has chosen, in the order chosen ("Pulsar Power", then
    // "Pulsar Power II"), as cards two to a row: the shape of the flower it blooms into and its name in its role hue,
    // its effect in all at that level ("Core power ×2"), and when it was chosen.
    // Respec (Jeremy, Nov 3): a bloomed evolution's card has Delete, which asks once more, then takes it back (see
    // Garden.Respec).
    public event Action<Evolution>? RespecPressed;

    void RefreshEvolutions(Garden garden)
    {
        var shown = (garden, garden.Evolved.Count, garden.Blooms);
        if (shown == evolutionsShown) return;
        evolutionsShown = shown;
        foreach (var child in evolutions.GetChildren()) child.QueueFree();
        if (garden.Evolved.Count == 0)
        {
            evolutions.AddChild(new Label
            {
                Text = "None yet. Grow a Bloomling, fill it with power, and choose its evolution.",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Pass,
                LabelSettings = UiStyle.FontBody(Dim),
            });
            return;
        }
        var grid = Cards();
        foreach (var evolution in garden.Evolved)
        {
            var spec = evolution.Spec;
            // (A bloomed evolution's bin, beside its date.)
            ConfirmButton? delete = null;
            if (evolution.Bloomed)
            {
                delete = new ConfirmButton("", "Delete?",
                    "Take this evolution back: grow a new Bloomling to choose a different evolution");
                delete.Confirmed += () => RespecPressed?.Invoke(evolution);
                delete.Ignore = DragNotClick;
            }
            var card = EntryCard(evolution.Name, NodeSpecs.All[spec.Becomes].Shape, GardenView.Rgb(spec.Rgb),
                // (Its flower named, as the choice menu does: Jeremy, Dec 2.)
                spec.Effect.At(evolution.Level).Text + ".\n" + BloomsInto(spec.Becomes),
                $"Chosen day {Tracking.DayOf(evolution.ChosenAt)}, {Tracking.ClockOf(evolution.ChosenAt)}", delete,
                // (Chosen, its Bloomling still filling: its effect waits for the bloom. Jeremy, Dec 1.)
                evolution.Bloomed ? null : "Not active yet: fill its Bloomling to max power.");
            grid.AddChild(card);
        }
        evolutions.AddChild(grid);
    }

    (Garden, int, int)? evolutionsShown;

    // "Blooms into a Buffer." (an evolution's card).
    static string BloomsInto(NodeKind flower)
    {
        string name = NodeSpecs.All[flower].Name;
        return $"Blooms into {Tracking.Article(name).ToLowerInvariant()} {name}.";
    }

    // Cards two to a row, each half the page wide.
    static GridContainer Cards()
    {
        var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", CardGap);
        grid.AddThemeConstantOverride("v_separation", CardGap);
        return grid;
    }

    // One entry as a small card (the Codex's and Evolutions' pages; ui-style.md 3.10): its shape and name in its
    // kind's ink, then a few words on what it does, then when (faint), pinned to the card's foot with its action (an
    // evolution's bin) at the right. A note (an evolution not active yet) goes under the words, small and dim. Icons:
    // several shapes, each in its own hue, in place of the one (the fruits' shared card).
    static PanelContainer EntryCard(string name, Shape shape, Color hue, string text, string when, Control? action = null,
        string? note = null, IReadOnlyList<(Shape Shape, Color Hue)>? icons = null)
    {
        var ink = UiStyle.KindInk(hue);
        var card = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Pass,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.Fill, // the row's height, so cards side by side line up
        };
        card.AddThemeStyleboxOverride("panel", UiStyle.Raised());
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        column.AddThemeConstantOverride("separation", UiStyle.Px(4));
        card.AddChild(column);
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        top.AddThemeConstantOverride("separation", UiStyle.Px(8));
        if (icons == null) top.AddChild(new ShapeIcon(shape, ink));
        else
        {
            // (Side by side, closer than the name's gap.)
            var shapes = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            shapes.AddThemeConstantOverride("separation", UiStyle.Px(2));
            foreach (var (s, h) in icons) shapes.AddChild(new ShapeIcon(s, UiStyle.KindInk(h)));
            top.AddChild(shapes);
        }
        top.AddChild(new Label
        {
            Text = name,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Pass,
            LabelSettings = UiStyle.FontBodyStrong(ink),
        });
        column.AddChild(top);
        column.AddChild(new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, // pushes the date to the card's foot
            MouseFilter = MouseFilterEnum.Pass,
            LabelSettings = UiStyle.FontBody(Ink),
        });
        if (note != null)
            column.AddChild(new Label
            {
                Text = note,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Pass,
                LabelSettings = UiStyle.FontSmall(UiStyle.TextDim),
            });
        var foot = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        foot.AddChild(new Label
        {
            Text = when,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass,
            LabelSettings = UiStyle.FontSmall(UiStyle.TextFaint),
        });
        if (action != null) foot.AddChild(action);
        column.AddChild(foot);
        return card;
    }

    // A moment's colour: upgrades bought (and the old track's unlocks) in the genes' purple, shaping tools gained in
    // the tools' blue, wild flowers discovered in a pale gold, skills learned in the Home's ink.
    static Color Colour(JournalKind kind) => kind switch
    {
        JournalKind.Purchase or JournalKind.Unlock => GeneInk,
        JournalKind.Tool => UiStyle.Tool,
        JournalKind.Discovery => DiscoveryInk,
        JournalKind.Ended => Dim,
        JournalKind.Chosen or JournalKind.Bloomed => EvolutionInk,
        JournalKind.Learned => UiStyle.KindInk(NodeKind.Home),
        _ => Ink,
    };
}

// The corner grip: three short diagonal strokes.
public partial class AlmanacGrip : Control
{
    public static int Side => UiStyle.Px(14);

    public AlmanacGrip()
    {
        CustomMinimumSize = new Vector2(Side, Side);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Fdiagsize;
    }

    public override void _Draw()
    {
        var ink = UiStyle.TextFaint;
        UiStyle.ScaleAround(this, Vector2.Zero); // (drawn in its 14 px units)
        for (int i = 1; i <= 3; i++)
            DrawLine(new Vector2(14 - i * 4, 13), new Vector2(13, 14 - i * 4), ink, ToolButton.Stroke, true);
    }
}

// A part's shape in its kind's ink, 14 px, as the cards in the Almanac show it (a wildflower's from its own texture too).
public partial class ShapeIcon : Control
{
    readonly Shape shape;
    readonly Color hue;

    public ShapeIcon(Shape shape, Color hue)
    {
        this.shape = shape;
        this.hue = hue;
        CustomMinimumSize = new Vector2(UiStyle.Px(16), UiStyle.Px(16));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Pass;
    }

    public override void _Draw()
    {
        UiStyle.ScaleAround(this, Size / 2);
        ToolButton.DrawShape(this, Size / 2, shape, 8, UiStyle.GlyphShade);
        ToolButton.DrawShape(this, Size / 2, shape, 7, hue);
    }
}

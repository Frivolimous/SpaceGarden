using Godot;

namespace SpaceGarden;

// The Expansions panel (Research in code; DESIGN.md, Upgrade tracks): a window of its own (see FloatingWindow), opened
// and closed by the Research slot in the core's menu or its ✕. Three cards, Stems, Generators and Core, each tinted in
// its kind's ink with a glyph of its part, showing only its track's next upgrade, its cost and a Buy button (a
// progress pill while the gene balance falls short); the balance shows in the header, with the genes a second reaching
// the core. A card the balance covers glows softly; under the pointer, a Buy it doesn't cover says how long until it
// will at that rate. Buying is the rules' (Garden.Buy): the widget does it on BuyPressed. Its look: ui-style.md 3.8.
public partial class ResearchPanel : FloatingWindow
{
    public event Action<Track>? BuyPressed;

    const double RefreshSeconds = 0.25;
    static float CardWidth => UiStyle.Px(148);
    static int CardGap => UiStyle.Space2;

    sealed record TrackCard(Color Ink, StyleBoxFlat Style, TrackGlyph Glyph, InfoMark Info, Label Name, Control Cost,
        Label Price, Control BuyRow, BuyFill Fill, Button Buy)
    {
        public bool Affordable, Hovered;
        public bool? Short; // how its Buy is dressed now: Progress or Primary
    }

    readonly Dictionary<Track, TrackCard> cards = new();
    Label rate = null!;

    // The (i)'s hint: in the tooltip's look (ui-style.md 3.11), but drawn by the panel so it shows the moment the
    // pointer is on the (i) (Jeremy, Nov 13: a native tooltip waits half a second).
    PanelContainer? hint;
    Label? hintText;
    InfoMark? hinted;
    // Dev aid (--research=hint): a card whose hint shows as if the pointer were on its (i), for a screenshot.
    public Track? Hinting;
    double refreshTimer;

    public ResearchPanel() : base("Expansions", "Close Expansions") { }

    protected override void Restyled()
    {
        SetMinimised(Minimised);
        refreshTimer = 0;
    }

    protected override void BuildPage()
    {
        cards.Clear();
        smallBuys.Clear();
        beckons.Clear();
        hint = null; // (it lived on the overlay)
        hintText = null;
        hinted = null;
        smallHovered = null;
        // The balance in the genes' purple, then the rate in brackets, as on the Garden card (Jeremy, Dec 4: the dim
        // grey was hard to see): "1,840 genes (+0.9/s)", the rate in Text.
        Note.LabelSettings = UiStyle.FontSmallStrong(UiStyle.Gene);
        Note.HorizontalAlignment = HorizontalAlignment.Right;
        rate = AddNote(UiStyle.FontSmallStrong(UiStyle.Text));

        var cardsRow = full = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        cardsRow.AddThemeConstantOverride("separation", CardGap);
        Column.AddChild(cardsRow);
        var stemInk = UiStyle.KindInk(NodeKind.Stem);
        var generatorInk = UiStyle.KindInk(NodeKind.Generator);
        var coreInk = UiStyle.KindInk(UiStyle.CoreTrack);
        cardsRow.AddChild(Card(Track.Stems, "Stems", stemInk));
        cardsRow.AddChild(Card(Track.Generators, "Generators", generatorInk));
        cardsRow.AddChild(Card(Track.Core, "Core", coreInk));

        // Minimised (Jeremy, Nov 3): only the header (the genes) and a small Buy per track, saying how many genes it
        // still needs while it falls short.
        // (As wide as the cards' row, three equal Buys, so the panel keeps its width either way and as their text changes.)
        compact = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            CustomMinimumSize = new Vector2(3 * CardWidth + 2 * CardGap, UiStyle.PrimarySmallHeight),
        };
        compact.AddThemeConstantOverride("separation", CardGap);
        compact.AddChild(SmallBuy(Track.Stems, stemInk));
        compact.AddChild(SmallBuy(Track.Generators, generatorInk));
        compact.AddChild(SmallBuy(Track.Core, coreInk));
        Column.AddChild(compact);
        minimise = HeaderButton(WindowGlyph.Minimise, "Minimize");
        minimise.Pressed += () => SetMinimised(!Minimised);
    }

    HBoxContainer full = null!;
    HBoxContainer compact = null!;
    WindowControl minimise = null!;
    readonly Dictionary<Track, (Button Buy, BuyFill Fill)> smallBuys = new();
    Track? smallHovered;

    // When a track's next upgrade is affordable at the rate genes reach the core now ("25m"; under a minute counted
    // down live, steadily: Countdown, one a track), or null with no genes coming.
    readonly Dictionary<Track, Countdown> countdowns = new();

    string? Wait(Track track, double lacking, double perSecond)
    {
        if (!countdowns.TryGetValue(track, out var countdown)) countdowns[track] = countdown = new Countdown();
        return countdown.Track(perSecond > 0 ? lacking / perSecond : null, SpaceGarden.Card.Clock) is { } wait
            ? SpaceGarden.Card.Eta(wait) : null;
    }

    public bool Minimised { get; private set; }

    public void SetMinimised(bool value)
    {
        Minimised = value;
        full.Visible = !value;
        compact.Visible = value;
        minimise.Glyph = value ? WindowGlyph.Restore : WindowGlyph.Minimise;
        minimise.TooltipText = value ? "Show the cards" : "Minimize";
        refreshTimer = 0;
        Size = Vector2.Zero; // shrinks to fit
    }

    // A track's small Buy, for the minimised panel: a Primary small in its ink, or a Progress pill showing how close
    // the balance is while it falls short (as the cards' Buy); under the pointer, how long until it won't.
    Control SmallBuy(Track track, Color ink)
    {
        // (A container, so it grows to fit the button's text and the fill sits behind it, the same size.)
        var holder = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, UiStyle.PrimarySmallHeight),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var fill = new BuyFill(ink);
        holder.AddChild(fill);
        var buy = new Button
        {
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            ClipText = true, // (its text never widens it)
        };
        holder.AddChild(buy);
        buy.MouseEntered += () => { smallHovered = track; refreshTimer = 0; };
        buy.MouseExited += () => { if (smallHovered == track) smallHovered = null; refreshTimer = 0; };
        UiStyle.Style(buy, UiStyle.ButtonKind.PrimarySmall, track == Track.Core ? UiStyle.Text : ink);
        UiStyle.Progress(buy, true, small: true);
        buy.Pressed += () => BuyPressed?.Invoke(track);
        smallBuys[track] = (buy, fill);
        return holder;
    }

    // A track's card: its glyph and title, then its next upgrade, the cost and Buy.
    Control Card(Track track, string title, Color ink)
    {
        var style = UiStyle.Raised(ink);
        style.ShadowColor = ink with { A = 0 };
        style.ShadowSize = UiStyle.GlowSize;
        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(CardWidth, 0) };
        card.AddThemeStyleboxOverride("panel", style);
        var page = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        page.AddThemeConstantOverride("separation", 0);
        card.AddChild(page);

        var glyph = new TrackGlyph(track, ink) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        page.AddChild(glyph);
        page.AddChild(UiStyle.Gap(UiStyle.Px(8)));
        // The title, and beside it an (i) whose tooltip says what the next upgrade gives.
        var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        heading.AddThemeConstantOverride("separation", UiStyle.Px(4));
        heading.AddChild(UiStyle.SectionLabel(Text(title, UiStyle.FontLabel()), ink));
        var info = new InfoMark { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        info.MouseEntered += () => hinted = info;
        info.MouseExited += () => { if (hinted == info) hinted = null; };
        heading.AddChild(info);
        page.AddChild(heading);
        page.AddChild(UiStyle.Gap(UiStyle.Px(8)));
        page.AddChild(UiStyle.Divider());
        page.AddChild(UiStyle.Gap(UiStyle.Px(10)));
        var name = Text("", UiStyle.FontTitle(UiStyle.Text));
        page.AddChild(name);

        // The cost: a gene, then how many.
        var cost = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        cost.AddThemeConstantOverride("separation", UiStyle.Px(5));
        cost.AddChild(new GeneDot { SizeFlagsVertical = SizeFlags.ShrinkCenter });
        var price = Text("", UiStyle.FontBody(UiStyle.Gene));
        cost.AddChild(price);
        var costRow = UiStyle.Padded(cost, 0, UiStyle.Px(4), 0, 0);
        page.AddChild(costRow);

        // Buy, over a fill that grows left to right as the balance nears the cost (seen while it falls short).
        var buyRow = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, UiStyle.PrimaryHeight) };
        var fill = new BuyFill(ink);
        fill.SetAnchorsPreset(LayoutPreset.FullRect);
        buyRow.AddChild(fill);
        var buy = new Button
        {
            Text = "Buy",
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        // (The Core track's Buy is near-white Text, not its pale grey ink, which reads as disabled.)
        UiStyle.Style(buy, UiStyle.ButtonKind.Primary, track == Track.Core ? UiStyle.Text : ink);
        buy.SetAnchorsPreset(LayoutPreset.FullRect);
        buy.Pressed += () => BuyPressed?.Invoke(track);
        buyRow.AddChild(buy);
        var beckon = new BeckonFrame();
        buyRow.AddChild(beckon);
        beckons[track] = beckon;
        var buyBox = UiStyle.Padded(buyRow, 0, UiStyle.Px(12), 0, 0);
        page.AddChild(buyBox);

        var made = new TrackCard(ink, style, glyph, info, name, costRow, price, buyBox, fill, buy);
        cards[track] = made;
        // Under the pointer, a Buy the balance falls short of shows how long until it won't (see Update).
        buy.MouseEntered += () => { made.Hovered = true; refreshTimer = 0; };
        buy.MouseExited += () => { made.Hovered = false; refreshTimer = 0; };
        return card;
    }

    static Label Text(string text, LabelSettings settings) => new()
    {
        Text = text,
        HorizontalAlignment = HorizontalAlignment.Center,
        MouseFilter = MouseFilterEnum.Ignore,
        LabelSettings = settings,
    };

    protected override void Opened() => refreshTimer = 0;

    // A small rate: one decimal under 10, whole above.
    static string PerSecond(double rate) => UiStyle.Rate(rate);

    // Shows at once: an upgrade just bought.
    public void RefreshNow() => refreshTimer = 0;

    // The tutorial's beckon on a track's Buy (Research Stems), or none.
    readonly Dictionary<Track, BeckonFrame> beckons = new();

    public void Beckon(Track? track)
    {
        foreach (var (t, frame) in beckons) frame.Visible = t == track;
    }

    // The hint of the (i) under the pointer (or the dev aid's), under it and kept on the screen; none otherwise.
    void PlaceHint(Vector2 screen)
    {
        var mark = !IsOpen || !Visible || Minimised ? null : hinted ?? (Hinting is { } dev ? cards[dev].Info : null);
        if (mark == null || mark.Hint == "")
        {
            if (hint != null) hint.Visible = false;
            return;
        }
        if (hint == null)
        {
            hint = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            hint.AddThemeStyleboxOverride("panel", GetThemeStylebox("panel", "TooltipPanel"));
            hint.AddChild(hintText = UiStyle.TooltipLabel(""));
            hintText.AutowrapMode = TextServer.AutowrapMode.Off;
            Overlay.AddChild(hint);
        }
        if (hintText!.Text != mark.Hint)
        {
            // (Wrapped at the tooltips' width, as UiStyle.Tooltip does.)
            bool wide = UiStyle.Medium.GetStringSize(mark.Hint, HorizontalAlignment.Left, -1, UiStyle.SizeSmall).X > UiStyle.TooltipWidth;
            hintText.AutowrapMode = wide ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            hintText.CustomMinimumSize = new Vector2(wide ? UiStyle.TooltipWidth : 0, 0);
            hintText.Text = mark.Hint;
        }
        hint.Visible = true;
        var size = hint.GetCombinedMinimumSize();
        hint.Size = size;
        var at = mark.GlobalPosition + new Vector2(mark.Size.X / 2 - size.X / 2, mark.Size.Y + UiStyle.Px(6));
        hint.GlobalPosition = at.Clamp(new Vector2(4, 4), (screen - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
    }

    // Every frame: follows the pointer while its header is held, keeps it on the screen, breathes the glow of the
    // cards the balance covers, and refreshes the cards a few times a second.
    public void Update(Garden garden, double growthSpeed, Vector2 pointer, Vector2 screen, double delta)
    {
        Place(pointer, screen, GetCombinedMinimumSize());
        PlaceHint(screen);
        if (!IsOpen || !Visible) return;
        // An affordable card: a firmer border and a glow breathing with every other looping cue (ui-style.md 3.8).
        float breath = UiStyle.Breath();
        foreach (var card in cards.Values)
        {
            var border = card.Ink with { A = card.Affordable ? UiStyle.BorderAffordable : UiStyle.BorderShort };
            var glow = card.Ink with { A = card.Affordable ? Mathf.Lerp(UiStyle.GlowLow, UiStyle.GlowHigh, breath) : 0 };
            if (card.Style.BorderColor != border) card.Style.BorderColor = border;
            if (card.Style.ShadowColor != glow) card.Style.ShadowColor = glow;
            card.Glyph.Glow = card.Affordable ? 0.35f + 0.45f * breath : 0;
        }

        if ((refreshTimer -= delta) > 0) return;
        refreshTimer = RefreshSeconds;
        // Genes a real second, reaching the core now (the garden card's rate: GardenStats.GenesPerHour).
        double perSecond = GardenStats.Of(garden).GenesPerHour / 3600 * growthSpeed;
        double cap = garden.GeneCap;
        Note.Text = $"{OfCap(garden.GeneBalance, cap)} genes";
        NoteFull(garden.GeneBalance >= cap ? UiStyle.Gene : null);
        NoteGauge(garden.GeneBalance, cap, UiStyle.Gene);
        rate.Text = $"(+{PerSecond(perSecond)}/s)";
        foreach (var (track, card) in cards)
        {
            var next = garden.Next(track);
            card.Glyph.Done = next == null;
            card.Name.Text = next?.Name ?? "All bought";
            card.Info.Hint = next?.Does ?? "Every upgrade on this track is bought.";
            card.Cost.Visible = card.BuyRow.Visible = next != null;
            card.Affordable = next != null && garden.CanSpend(next.Cost);
            if (next == null) continue;
            card.Price.Text = UiStyle.Num(next.Cost);
            card.Buy.Disabled = !card.Affordable;
            if (card.Short != !card.Affordable) UiStyle.Progress(card.Buy, (card.Short = !card.Affordable).Value);
            double lacking = next.Cost - garden.GeneBalance;
            card.Buy.Text = card.Affordable ? "Buy"
                : !card.Hovered ? $"{UiStyle.NumShort(Math.Ceiling(lacking))} more"
                : Wait(track, lacking, perSecond) is { } wait ? $"in {wait}" : "no genes coming";
            card.Fill.Progress = card.Affordable ? 1 : (float)Math.Clamp(garden.GeneBalance / next.Cost, 0, 1);
            card.Fill.Visible = !card.Affordable;
        }
        foreach (var (track, (buy, fill)) in smallBuys)
        {
            var next = garden.Next(track);
            string name = track switch { Track.Stems => "Stem", Track.Generators => "Generator", _ => "Core" };
            buy.Disabled = next == null || !garden.CanSpend(next.Cost);
            double lacking = next == null ? 0 : next.Cost - garden.GeneBalance;
            buy.Text = next == null ? $"{name}: done" : !buy.Disabled ? $"{name}: Buy"
                : smallHovered == track ? (Wait(track, lacking, perSecond) is { } wait ? $"{name}: in {wait}" : $"{name}: no genes coming")
                : $"{name}: {UiStyle.NumShort(Math.Ceiling(lacking))} more";
            fill.Visible = next != null && buy.Disabled;
            fill.Progress = next == null ? 1 : (float)Math.Clamp(garden.GeneBalance / next.Cost, 0, 1);
        }
    }
}

// A track's glyph, in its parts' outline look (a faint tint of the ink inside, a crisp outline in the ink) over a soft halo: a stem's
// circle, a generator's pentagon, or the core, ringed. Glow (0 to 1) brightens the halo; Done ticks it.
public partial class TrackGlyph : Control
{
    readonly Track track;
    readonly Color hue;
    float glow;
    bool done;

    public float Glow
    {
        get => glow;
        set
        {
            if (Mathf.IsEqualApprox(value, glow)) return;
            glow = value;
            QueueRedraw();
        }
    }

    public bool Done
    {
        get => done;
        set
        {
            if (value == done) return;
            done = value;
            QueueRedraw();
        }
    }

    public TrackGlyph(Track track, Color hue)
    {
        this.track = track;
        this.hue = hue;
        CustomMinimumSize = new Vector2(UiStyle.Px(52), UiStyle.Px(46));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        // The halo: a few soft rings, brighter as it glows.
        for (int i = 4; i >= 1; i--)
            DrawCircle(c, 12 + i * 4, hue with { A = (0.025f + 0.05f * glow) * (5 - i) / 4 });
        var fill = hue with { A = 0.20f }; // a tint of the ink inside, never a black hole
        var line = done ? hue with { A = 0.5f } : hue;
        switch (track)
        {
            case Track.Stems:
                // A stem's three links (its parent's and two branches), each ending in a small bud.
                for (int i = 0; i < 3; i++)
                {
                    var u = Vector2.FromAngle(Mathf.Pi / 2 + i * Mathf.Tau / 3);
                    DrawLine(c + u * 9, c + u * 18, line with { A = line.A * 0.7f }, 1.5f, true);
                    DrawCircle(c + u * 20, 2.6f, fill);
                    DrawArc(c + u * 20, 2.6f, 0, Mathf.Tau, 12, line, 1.3f, true);
                }
                DrawCircle(c, 9, fill);
                DrawArc(c, 9, 0, Mathf.Tau, 40, line, 2, true);
                break;
            case Track.Generators:
                var points = new Vector2[6];
                for (int i = 0; i < 5; i++) points[i] = c + Vector2.FromAngle(-Mathf.Pi / 2 + i * Mathf.Tau / 5) * 14;
                points[5] = points[0];
                DrawColoredPolygon(points[..5], fill);
                DrawPolyline(points, line, 2, true);
                break;
            default:
                DrawCircle(c, 13, fill);
                DrawArc(c, 13, 0, Mathf.Tau, 48, line, 2, true);
                DrawArc(c, 18, 0, Mathf.Tau, 48, line with { A = line.A * 0.4f }, 1, true);
                DrawCircle(c, 3.5f, line);
                break;
        }
        if (done) DrawPolyline([c + new Vector2(-5, 0), c + new Vector2(-1.5f, 4), c + new Vector2(6, -5)], hue, 2.2f, true);
    }
}

// A gene, as the cost's unit: a small purple dot with a bright core.
public partial class GeneDot : Control
{
    public GeneDot()
    {
        CustomMinimumSize = new Vector2(UiStyle.Px(10), UiStyle.Px(10));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        DrawCircle(c, 5, UiStyle.Gene with { A = 0.35f });
        DrawCircle(c, 3.2f, UiStyle.Gene);
        DrawCircle(c, 1.3f, UiStyle.Text);
    }
}

// Behind a Buy button the balance falls short of, the Progress look (ui-style.md 3.6): a faint Track pill, edged, and over
// it a fill in the ink growing left to right with Progress (the balance against the cost), so how close the upgrade
// is reads at a glance.
public partial class BuyFill : Control
{
    readonly Color ink;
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

    public BuyFill(Color ink)
    {
        this.ink = ink;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw() =>
        UiStyle.DrawProgress(this, new Rect2(Vector2.Zero, Size), progress, ink with { A = UiStyle.ProgressFill }, edged: true);
}

// A small (i) in a ring: under the pointer, the panel shows its Hint (what the track's next upgrade gives) at once,
// in the tooltip's look (ui-style.md 3.8, 3.11).
public partial class InfoMark : Control
{
    public string Hint = "";

    public InfoMark()
    {
        CustomMinimumSize = new Vector2(UiStyle.Px(16), UiStyle.Px(16));
        MouseFilter = MouseFilterEnum.Stop; // for its hint
        MouseDefaultCursorShape = CursorShape.Help;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        bool hovered = GetGlobalRect().HasPoint(GetGlobalMousePosition());
        // A 6.5 px ring with a stem and a dot, at the icons' 1.6 px (ui-style.md 2.6); TextDim, Text under the pointer.
        var ink = hovered ? UiStyle.Text : UiStyle.TextDim;
        DrawArc(c, 6.5f, 0, Mathf.Tau, 28, ink, ToolButton.Stroke, true);
        DrawCircle(c + new Vector2(0, -3), 1, ink);
        DrawLine(c + new Vector2(0, -0.6f), c + new Vector2(0, 3.4f), ink, ToolButton.Stroke, true);
    }
}

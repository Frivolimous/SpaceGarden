using Godot;

namespace SpaceGarden;

// The crawlers' skill map (step 7d; DESIGN.md, Crawlers > Wisdom and the skill map) in a window of its own, opened from
// a Home's toolbar or the Crawlers window's header. It shows the garden's colony: its wisdom in the header, its nodes
// owned, buyable or locked. The graph is laid out as a ring (Jeremy, Dec 16; it replaced his first sketch,
// docs/crawler-skill-map.png): the four main jobs on a cross round the hub, a second job on each diagonal, passives
// between. A node shows one of three states: owned (filled in its branch's colour), buyable (next to an owned one:
// ringed in it) or locked (sunken, faintly ringed in it). Since Dec 15 (Jeremy: "make skill map more pretty", picking
// the Vines look): links curve gently, all the same way round the hub, in their branches' colours (faint while locked);
// each branch lies on a soft wash of its colour, stronger as more of it is learned; and the hub is a flower, a petal for
// each of its four jobs, evenly spaced, and a small one behind for each second job, filled once learned. Hovering or tapping a node shows its name, effect and cost under the
// graph; Buy (or a second tap on a selected node) buys it, if the wisdom covers it (Garden.BuySkill, through BuyPressed).
public partial class SkillMapPanel : FloatingWindow
{
    // How node names show (--skilllabels): under every node, short labels inside the circles only, or a mix (names
    // under the jobs and each chain's first node, II and III inside the rest).
    public enum Labels { Mixed, Names, Short }

    // Buy pressed on a node the wisdom covers.
    public event Action<Skill>? BuyPressed;

    Garden? garden;
    static readonly SkillState None = new(); // (before a garden is shown)
    public SkillState State => garden?.Colony.Skills ?? None;
    double Wisdom => garden?.Colony.Wisdom ?? 0;
    public Labels LabelMode { get; set; } = Labels.Mixed;

    SkillGraph graph = null!;
    Label name = null!, effect = null!, status = null!;
    Button buy = null!;
    Skill? shown; // what the strip shows now
    (Garden?, int) drawn; // the garden and purchases the graph was drawn for

    public SkillMapPanel() : base("Skill map", "Close the skill map") { }

    // Shows this garden's colony (before opening, so it's measured with its numbers).
    public void ShowGarden(Garden garden)
    {
        this.garden = garden;
        RefreshNow();
    }

    public void Select(Skill? id)
    {
        graph.Selected = id;
        shown = null;
    }

    // As if the pointer were on a node (--skillhover, for screenshots).
    public void Hover(Skill? id) => graph.Hover(id);

    // (Built again at a new text size: the selection and hover come back.)
    protected override void Restyled() => shown = null;

    Skill? keptSelected, keptHovered;

    protected override void LetGo()
    {
        base.LetGo();
        if (graph == null) return;
        keptSelected = graph.Selected;
        keptHovered = graph.Hovered;
    }

    protected override void BuildPage()
    {
        Note.LabelSettings = UiStyle.FontSmallStrong(UiStyle.Text);
        Note.HorizontalAlignment = HorizontalAlignment.Right;
        graph = new SkillGraph(this) { Selected = keptSelected };
        graph.Hover(keptHovered);
        Column.AddChild(graph);

        // The strip under the graph: the node's name, what it gives, and its cost or state with Buy. As high whatever
        // it shows, so the window never jumps.
        var strip = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        strip.AddThemeConstantOverride("separation", UiStyle.Px(2));
        name = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontBodyStrong() };
        effect = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontSmall(UiStyle.Text) };
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", UiStyle.Space2);
        status = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontSmall(), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        buy = new Button
        {
            Text = "Buy", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(UiStyle.Px(56), 0),
        };
        buy.Pressed += () => { if (graph.Selected is { } id) Buy(id); };
        line.AddChild(status);
        line.AddChild(buy);
        strip.AddChild(name);
        strip.AddChild(effect);
        strip.AddChild(line);
        strip.CustomMinimumSize = new Vector2(0, strip.GetCombinedMinimumSize().Y);
        Column.AddChild(strip);
    }

    // A node bought if the wisdom covers it (the garden buys it, through BuyPressed; see Widget).
    public void Buy(Skill id)
    {
        if (!State.CanBuy(id, Wisdom)) return;
        BuyPressed?.Invoke(id);
        RefreshNow();
    }

    double tick;

    // As high as the screen allows (FloatingWindow.MaxHeight): the graph's spacing gives way, not its words.
    public void Fit(Vector2 screen)
    {
        float others = GetCombinedMinimumSize().Y - graph.CustomMinimumSize.Y;
        graph.FitHeight(MaxHeight(screen) - others);
    }

    public void Update(Garden garden, Vector2 pointer, Vector2 screen, double delta)
    {
        this.garden = garden;
        Fit(screen);
        Place(pointer, screen, GetCombinedMinimumSize());
        if (!IsOpen) return;
        if ((tick -= delta) <= 0 || shown != (graph.Hovered ?? graph.Selected) || drawn != (garden, State.Bought)) RefreshNow();
    }

    // The header and strip brought up to date now, and the graph redrawn if what's owned changed.
    public void RefreshNow()
    {
        tick = 0.25;
        if (drawn != (garden, State.Bought))
        {
            drawn = (garden, State.Bought);
            graph.QueueRedraw();
        }
        double rate = garden?.Colony.WisdomPerMinute ?? 0;
        double cap = garden?.Colony.WisdomCap ?? 0;
        Note.Text = $"Wisdom: {OfCap(Wisdom, cap)} (+{(rate % 1 == 0 ? UiStyle.Num(rate) : UiStyle.Rate(rate))}/min)";
        NoteFull(garden != null && Wisdom >= cap ? UiStyle.KindInk(NodeKind.Home) : null);
        NoteGauge(Wisdom, cap, UiStyle.KindInk(NodeKind.Home));
        var id = shown = graph.Hovered ?? graph.Selected;
        double cost = State.NextCost;
        if (id is not { } at)
        {
            name.Text = $"{State.Bought} / {SkillMap.Nodes.Count - 1} learned";
            name.LabelSettings.FontColor = UiStyle.Text;
            effect.Text = "Tap a node to see what it gives";
            status.Text = State.AnyAffordable(double.MaxValue) ? $"The next node costs {UiStyle.Num(Math.Ceiling(cost))} wisdom" : "Every node learned";
            status.LabelSettings.FontColor = UiStyle.TextDim;
            buy.Visible = false;
            return;
        }
        var node = SkillMap.Node(at);
        name.Text = node.Name + (node.Kind == SkillKind.Job ? "  ·  job" : "");
        name.LabelSettings.FontColor = SkillGraph.Ink(node);
        effect.Text = node.Effect;
        buy.Visible = false;
        if (State.Owns(at))
        {
            status.Text = at == Skill.Crawlers ? "The hub: every path starts here" : "Learned";
            status.LabelSettings.FontColor = UiStyle.TextDim;
        }
        else if (State.CanReach(at))
        {
            bool afford = Wisdom >= cost;
            status.Text = $"Cost {UiStyle.Num(Math.Ceiling(cost))} wisdom"
                + (afford ? "" : $" · {UiStyle.Num(Math.Ceiling(cost - Wisdom))} more");
            status.LabelSettings.FontColor = afford ? UiStyle.Text : UiStyle.TextDim;
            buy.Visible = at == graph.Selected;
            buy.Disabled = !afford;
            UiStyle.Style(buy, UiStyle.ButtonKind.PrimarySmall, SkillGraph.Ink(node));
        }
        else
        {
            status.Text = "Locked: learn a node next to it first";
            status.LabelSettings.FontColor = UiStyle.TextFaint;
        }
    }
}

// The graph itself, drawn: edges, then nodes in their states, then labels.
public partial class SkillGraph : Control
{
    readonly SkillMapPanel panel;
    public Skill? Hovered { get; private set; }
    Skill? selected;

    public void Hover(Skill? id)
    {
        Hovered = id;
        QueueRedraw();
    }

    public Skill? Selected
    {
        get => selected;
        set
        {
            selected = value;
            QueueRedraw();
        }
    }

    // Where each node sits: the ring (Jeremy, Dec 16), as an angle (degrees, 0 to the right, clockwise) and a distance
    // from the hub. The four main jobs on the cross (Research up, Charge right, Dance down, Breed left), a second job on
    // each diagonal, a passive between each two; chains run outward, side nodes a little off their line.
    static readonly Dictionary<Skill, (float Angle, float R)> Ring = new()
    {
        [Skill.Crawlers] = (0, 0),
        [Skill.Research] = (-90, 95), [Skill.Research2] = (-90, 160), [Skill.Research3] = (-86, 240), [Skill.Learning] = (-104, 215),
        [Skill.Power] = (0, 95), [Skill.Power2] = (0, 160), [Skill.Power3] = (0, 220),
        [Skill.Dance] = (90, 95), [Skill.Dance2] = (90, 160), [Skill.Dance3] = (94, 240), [Skill.Chorus] = (77, 215),
        [Skill.Breed] = (180, 95), [Skill.Breed2] = (180, 160),
        [Skill.Tend] = (-45, 150), [Skill.Tend2] = (-50, 210), [Skill.Tend3] = (-50, 270), [Skill.TendRefresh] = (-35, 225),
        [Skill.Shaman] = (45, 150), [Skill.Buff] = (45, 205), [Skill.Execute] = (35, 250), [Skill.LastRites] = (36, 305),
        [Skill.Bless2] = (55, 250), [Skill.ExtraShaman] = (56, 305),
        [Skill.Elite] = (135, 150), [Skill.EliteSpeed] = (124, 215), [Skill.EliteHealth] = (141, 220), [Skill.ExtraElite] = (135, 265),
        [Skill.Ponder] = (225, 150), [Skill.Ponder2] = (225, 210), [Skill.Ponder3] = (225, 270), [Skill.IdleToPonder] = (238, 215),
        [Skill.Greenstep1] = (-67.5f, 140), [Skill.Greenstep2] = (-68, 195),
        [Skill.StrongBacks1] = (-22.5f, 140), [Skill.StrongBacks2] = (-20, 200),
        [Skill.Speed1] = (22.5f, 140), [Skill.Speed2] = (22.5f, 200), [Skill.Speed3] = (22.5f, 260),
        [Skill.Devotion] = (67.5f, 140),
        [Skill.Sturdy1] = (112.5f, 140), [Skill.Sturdy2] = (112.5f, 200), [Skill.Sturdy3] = (112.5f, 260),
        [Skill.Longevity1] = (160, 140), [Skill.Longevity2] = (165, 200), [Skill.Longevity3] = (167, 260),
        [Skill.Eating1] = (202.5f, 140), [Skill.Eating2] = (202.5f, 200), [Skill.Eating3] = (202.5f, 260),
        [Skill.Wisdom] = (250, 180), // (out a little, off the Ponder–Research link)
    };

    // The ring in sketch units (RingScale of a ring unit each), every node but the hub nudged by a fixed roll of its own,
    // so the map looks grown rather than drawn (Jeremy, Dec 16: "too tidy and symmetric"). MOCKS for Jeremy to pick
    // from (Dec 16: "even less symmetric, try 3 ways"), by the dev flag --skilllayout: 0 the first jitter (up to 6°
    // round, 16 units out or in); 1 Wild, a stronger jitter (14°, 34 units); 2 Swirl, the whole map turned off the
    // cross and every branch bending further round the further out it reaches, with the jitter; 3 Uneven, each of the
    // sixteen slots turned and stretched by its own roll (some branches reach further, groups bunch and spread), with
    // the jitter.
    const float RingScale = 1.8f;
    public static int Organic = 0;
    static Dictionary<Skill, Vector2> Sketch = MakeSketch();

    public static void UseLayout(int organic)
    {
        Organic = organic;
        Sketch = MakeSketch();
        Origin = Sketch.Values.Aggregate(new Vector2(float.MaxValue, float.MaxValue), (m, p) => m.Min(p));
        Extent = Sketch.Values.Aggregate(Vector2.Zero, (m, p) => m.Max(p)) - Origin;
    }

    // The layout's points, scaled to the plain ring's width and height (the window keeps its size), then eased apart
    // where two came too close (MinGap sketch units between centres: a few rounds of pushing each pair apart).
    const float MinGap = 80;

    static Dictionary<Skill, Vector2> MakeSketch()
    {
        var points = Placed();
        var plain = Ring.Values.Select(v => Vector2.FromAngle(Mathf.DegToRad(v.Angle)) * v.R * RingScale).ToArray();
        Vector2 Size(IEnumerable<Vector2> ps) => ps.Aggregate(Vector2.Zero, (m, p) => m.Max(p)) - ps.Aggregate(Vector2.Zero, (m, p) => m.Min(p));
        Vector2 want = Size(plain), got = Size(points.Values);
        float fit = Mathf.Min(want.X / got.X, want.Y / got.Y);
        foreach (var id in points.Keys.ToArray()) points[id] *= fit;
        var ids = points.Keys.Where(id => id != Skill.Crawlers).ToArray();
        for (int round = 0; round < 60; round++)
            for (int i = 0; i < ids.Length; i++)
                for (int j = i + 1; j < ids.Length; j++)
                {
                    var d = points[ids[j]] - points[ids[i]];
                    float gap = d.Length();
                    if (gap >= MinGap || gap < 1e-3f) continue;
                    var push = d / gap * (MinGap - gap) / 2;
                    points[ids[i]] -= push;
                    points[ids[j]] += push;
                }
        return points;
    }

    static Dictionary<Skill, Vector2> Placed() => Ring.ToDictionary(e => e.Key, e =>
    {
        var (angle, r) = e.Value;
        if (r == 0) return Vector2.Zero;
        var roll = new Random(7919 * (int)e.Key + 13);
        float Roll() => 2 * (float)roll.NextDouble() - 1;
        float jitterAngle = Organic == 1 ? 14 : 6, jitterR = Organic == 1 ? 34 : 16;
        if (Organic == 3)
        {
            // Its slot's own roll: the slot the node's angle falls in, one of sixteen.
            int slot = (int)Mathf.PosMod(Mathf.Round(angle / 22.5f), 16);
            var slotRoll = new Random(104729 * slot + 7);
            angle += 9 * (2 * (float)slotRoll.NextDouble() - 1);
            float stretch = 0.8f + 0.5f * (float)slotRoll.NextDouble();
            r = 95 + (r - 95) * stretch + 12 * (2 * (float)slotRoll.NextDouble() - 1);
        }
        angle += jitterAngle * Roll();
        r += jitterR * Roll();
        if (Organic == 2) angle += 17 + 0.09f * r;
        return Vector2.FromAngle(Mathf.DegToRad(angle)) * r * RingScale;
    });

    // The sketch scaled to the panel (at 100%), and the room kept round it for radii and labels.
    const float Fit = 0.56f;
    static Vector2 Origin = Sketch.Values.Aggregate(new Vector2(float.MaxValue, float.MaxValue), (m, p) => m.Min(p));
    const float PadLeft = 44, PadTop = 18, PadRight = 40, PadBottom = 34;
    const float HubRadius = 27, JobRadius = 15, BoostRadius = 11;

    static Vector2 Extent = Sketch.Values.Aggregate(Vector2.Zero, (m, p) => m.Max(p)) - Origin;

    // How far the spacing shrinks to fit a short screen (1: none). The nodes and words keep their size.
    float zoom = 1;

    public SkillGraph(SkillMapPanel panel)
    {
        this.panel = panel;
        MouseFilter = MouseFilterEnum.Stop;
        Resize();
    }

    void Resize() => CustomMinimumSize = new Vector2(Extent.X * Fit * zoom + PadLeft + PadRight, Extent.Y * Fit * zoom + PadTop + PadBottom) * UiStyle.Scale;

    // Fits the graph to this much height: its spacing shrinks (down to 60%) until it does.
    public void FitHeight(float height)
    {
        float want = Mathf.Clamp((height / UiStyle.Scale - PadTop - PadBottom) / (Extent.Y * Fit), 0.6f, 1);
        if (Mathf.Abs(want - zoom) < 0.005f) return;
        zoom = want;
        Resize();
        QueueRedraw();
    }

    Vector2 At(Skill id) => ((Sketch[id] - Origin) * Fit * zoom + new Vector2(PadLeft, PadTop)) * UiStyle.Scale;

    static float Radius(SkillNode node) => UiStyle.Scale * node.Kind switch
    {
        SkillKind.Hub => HubRadius,
        SkillKind.Job => JobRadius,
        _ => BoostRadius,
    };

    // Each branch's colour (the command colours; DESIGN.md): purple Research, gold Charge, brown Tend, blue Breed, grey
    // Shaman and Elite. Ponder and Dance take their crawlers' colours, pink-purple and pale yellow (Jeremy, playtest 3,
    // Dec 15). The ring's passives (Dec 16) a neighbour's colour or their own: Speed gold, Strong backs brown, Wisdom
    // purple, Eating and Longevity blue, Greenstep green, Sturdy red (health), Devotion coral. Jobs take its ink;
    // boosts a lighter tint.
    static Color Hue(string group) => group switch
    {
        "Ponder" or "Idle to Ponder" => GardenView.Rgb(CommandLook.Rgb(CommandKind.Ponder)),
        "Dance" => GardenView.Rgb(CommandLook.Rgb(CommandKind.Dance)),
        "Research" or "Wisdom" => new Color(0x8A4FE0FF),
        "Charge" or "Speed" => new Color(0xC9A227FF),
        "Tend" or "Tend Refresh" or "Strong backs" => new Color(0xA0582EFF),
        "Greenstep" => new Color(0x4E9A4EFF),
        "Sturdy" => new Color(0xC04848FF),
        "Devotion" => new Color(0xD9734EFF),
        "Breed" or "Eating" or "Longevity" => new Color(0x4466CCFF),
        "Crawlers" => new Color(0xB8BEC8FF),
        _ => new Color(0x9097A3FF), // the Shaman's and the Elite's
    };

    public static Color Ink(SkillNode node) => node.Kind == SkillKind.Boost
        ? Hue(node.Group).Lerp(Colors.White, 0.58f)
        : UiStyle.KindInk(Hue(node.Group));

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            var under = NodeAt(motion.Position);
            if (under != Hovered)
            {
                Hovered = under;
                QueueRedraw();
            }
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press)
        {
            var under = NodeAt(press.Position);
            // A tap on a buyable node that is already selected buys it; any other tap selects.
            if (under is { } id && id == selected && panel.State.CanReach(id)) panel.Buy(id);
            Selected = under;
            panel.Select(under);
            AcceptEvent();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit && Hovered != null)
        {
            Hovered = null;
            QueueRedraw();
        }
    }

    Skill? NodeAt(Vector2 point)
    {
        foreach (var node in SkillMap.Nodes)
            if (At(node.Id).DistanceTo(point) <= Radius(node) + UiStyle.Px(3)) return node.Id;
        return null;
    }

    // A soft round light: white at the middle fading evenly to nothing at the rim (alpha 1 − d / R), tinted when drawn.
    static readonly Texture2D Soft = MakeSoft();

    static Texture2D MakeSoft()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(1, 1, 1, 1));
        gradient.SetColor(1, new Color(1, 1, 1, 0));
        return new GradientTexture2D
        {
            Gradient = gradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f), Width = 128, Height = 128,
        };
    }

    // The washes laid on the ground this frame, so a name's patch can match the ground under it.
    readonly List<(Vector2 C, float R, Color Colour)> washes = new();

    void Wash(Vector2 c, float r, Color colour)
    {
        washes.Add((c, r, colour));
        DrawTextureRect(Soft, new Rect2(c - new Vector2(r, r), new Vector2(2 * r, 2 * r)), false, colour);
    }

    Color Ground(Vector2 at) => washes.Aggregate(UiStyle.SurfaceOpaque,
        (g, w) => g.Lerp(w.Colour with { A = 1 }, w.Colour.A * Mathf.Max(0, 1 - at.DistanceTo(w.C) / w.R)));

    // How many links each node lies from the hub, so a link knows which end is further out.
    static readonly Dictionary<Skill, int> Depth = MakeDepth();

    static Dictionary<Skill, int> MakeDepth()
    {
        var depth = new Dictionary<Skill, int> { [Skill.Crawlers] = 0 };
        var queue = new Queue<Skill>([Skill.Crawlers]);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var n in SkillMap.Neighbours(at))
                if (depth.TryAdd(n, depth[at] + 1)) queue.Enqueue(n);
        }
        return depth;
    }

    // A link's points, inner end first: a gentle curve that always bends the same way round the hub, so the branches
    // swirl a little, like vines.
    Vector2[] Path(Skill a, Skill b)
    {
        if (Depth[a] > Depth[b]) (a, b) = (b, a);
        Vector2 p = At(a), q = At(b);
        var d = q - p;
        var ctrl = (p + q) / 2 + new Vector2(-d.Y, d.X) * 0.16f;
        var points = new Vector2[17];
        for (int i = 0; i <= 16; i++)
        {
            float t = i / 16f;
            points[i] = p * (1 - t) * (1 - t) + ctrl * 2 * t * (1 - t) + q * t * t;
        }
        return points;
    }

    // A line fading from one colour to the other along its points.
    void Line(Vector2[] points, Color from, Color to, float width)
    {
        var colours = new Color[points.Length];
        for (int i = 0; i < points.Length; i++) colours[i] = from.Lerp(to, i / (float)(points.Length - 1));
        DrawPolylineColors(points, colours, width, true);
    }

    // Each branch's colour family (its hue) and its nodes, for the washes.
    static readonly (Color Hue, Skill[] Nodes)[] Families = SkillMap.Nodes.Where(n => n.Kind != SkillKind.Hub)
        .GroupBy(n => Hue(n.Group)).Select(g => (g.Key, g.Select(n => n.Id).ToArray())).ToArray();

    // The hub's petals: a large one for each main job it touches, evenly spaced (a quarter turn apart) and turned as near
    // as they can be to their jobs (Jeremy, Dec 15: "even out the petals"), and behind them a small one between each two
    // for the second job on that diagonal (Dec 16: eight petals, four and four).
    (Skill Job, float Angle, bool Main)[] Petals()
    {
        var c = At(Skill.Crawlers);
        var jobs = SkillMap.Neighbours(Skill.Crawlers).Select(n => (Job: n, Angle: (At(n) - c).Angle())).OrderBy(j => j.Angle).ToArray();
        float step = Mathf.Tau / jobs.Length;
        var sum = jobs.Select((j, i) => Vector2.FromAngle(j.Angle - i * step)).Aggregate(Vector2.Zero, (m, v) => m + v);
        float start = sum.Angle();
        var main = jobs.Select((j, i) => (j.Job, start + i * step, true));
        var between = Seconds.Select(id => (Job: id, Angle: (At(id) - c).Angle()))
            .Select(j => (j.Job, start + step / 2 + step * Mathf.PosMod(Mathf.Round((j.Angle - start - step / 2) / step), jobs.Length), false));
        return [.. between, .. main];
    }

    static readonly Skill[] Seconds = [Skill.Tend, Skill.Shaman, Skill.Elite, Skill.Ponder];

    // A leaf-shaped petal from the hub's heart outward.
    static Vector2[] Petal(Vector2 c, float angle, float from, float length, float half)
    {
        const int n = 16; // (the two tips once each, so the outline has no doubled point)
        var points = new List<Vector2>();
        for (int i = 0; i <= n; i++) points.Add(new Vector2(from + length * i / n, half * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Pi * i / n)), 0.8f)));
        for (int i = n - 1; i >= 1; i--) points.Add(new Vector2(from + length * i / n, -half * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Pi * i / n)), 0.8f)));
        return points.Select(p => c + p.Rotated(angle)).ToArray();
    }

    public override void _Draw()
    {
        var state = panel.State;
        float s = UiStyle.Scale;
        washes.Clear();

        // The ground: each branch's own soft wash, stronger as more of it is learned.
        foreach (var (hue, nodes) in Families)
        {
            var c = nodes.Aggregate(Vector2.Zero, (m, n) => m + At(n)) / nodes.Length;
            float r = nodes.Max(n => At(n).DistanceTo(c)) + 34 * s;
            float learned = nodes.Count(state.Owns) / (float)nodes.Length;
            Wash(c, r, UiStyle.KindInk(hue) with { A = 0.06f + 0.12f * learned });
        }

        // Links, curved and in their branches' colours: full between owned nodes, half to a buyable one, faint among
        // the locked.
        foreach (var (a, b) in SkillMap.Edges)
        {
            bool ownA = state.Owns(a), ownB = state.Owns(b);
            var (inner, outer) = Depth[a] <= Depth[b] ? (a, b) : (b, a);
            Color inkIn = Ink(SkillMap.Node(inner)), inkOut = Ink(SkillMap.Node(outer));
            var path = Path(a, b);
            if (ownA && ownB) Line(path, inkIn with { A = 0.95f }, inkOut with { A = 0.95f }, 2.6f * s);
            else if (ownA || ownB) Line(path, inkIn with { A = 0.5f }, inkOut with { A = 0.5f }, 1.8f * s);
            else Line(path, inkIn with { A = 0.18f }, inkOut with { A = 0.18f }, 1.4f * s);
        }

        // Names, over the links and under the nodes: on the node's side with no link (below if it can), each on a
        // patch of the ground's colour, so a line never runs through a word.
        var mode = panel.LabelMode;
        var nameFont = UiStyle.Medium;
        int nameSize = UiStyle.SizeSmall;
        var placed = new List<Rect2>();
        foreach (var node in SkillMap.Nodes)
        {
            if (node.Kind == SkillKind.Hub || !Named(node, mode)) continue;
            var box = NameBox(node, nameFont, nameSize, placed);
            placed.Add(box);
            DrawRect(box.Grow(1 * s), Ground(box.GetCenter()));
            bool owned = state.Owns(node.Id), open = state.CanReach(node.Id);
            var colour = owned ? UiStyle.Text : open ? UiStyle.TextDim : UiStyle.TextFaint;
            DrawString(nameFont, box.Position + new Vector2(0, nameFont.GetAscent(nameSize)), node.Name, HorizontalAlignment.Left, -1, nameSize, colour);
        }

        var font = UiStyle.SemiBold;
        foreach (var node in SkillMap.Nodes)
        {
            var c = At(node.Id);
            float r = Radius(node);
            var ink = Ink(node);
            bool owned = state.Owns(node.Id), open = state.CanReach(node.Id);
            Color text = UiStyle.TextFaint;
            if (node.Kind == SkillKind.Hub)
            {
                // A flower: a petal for each job round the hub (small ones behind for the second jobs), filled once
                // it's learned, round a dark heart.
                foreach (var (job, angle, main) in Petals())
                {
                    var petal = main ? Petal(c, angle, r * 0.28f, r * 1.1f, r * 0.4f) : Petal(c, angle, r * 0.28f, r * 0.82f, r * 0.3f);
                    var jobInk = Ink(SkillMap.Node(job));
                    if (state.Owns(job))
                    {
                        DrawColoredPolygon(petal, jobInk);
                        DrawPolyline([.. petal, petal[0]], jobInk, 1 * s, true); // (smooths the fill's edge)
                    }
                    else
                    {
                        DrawColoredPolygon(petal, UiStyle.SurfaceRaised.Lerp(jobInk, 0.18f));
                        DrawPolyline([.. petal, petal[0]], jobInk with { A = 0.8f }, 1.2f * s, true);
                    }
                }
                DrawCircle(c, r * 0.4f, UiStyle.SurfaceRaised, true, -1, true);
                DrawArc(c, r * 0.4f - 0.75f * s, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.7f }, 1.5f * s, true);
                r *= 1.38f; // (the selection ring goes round the petals)
            }
            else if (owned)
            {
                DrawCircle(c, r + 1.5f * s, UiStyle.DiscShadow, true, -1, true);
                DrawCircle(c, r, ink, true, -1, true);
                DrawArc(c, r - 2.5f * s, 0, Mathf.Tau, 40, Colors.White with { A = 0.35f }, 1 * s, true);
                text = UiStyle.OnFill;
            }
            else if (open)
            {
                DrawCircle(c, r, UiStyle.SurfaceRaised.Lerp(ink, 0.22f), true, -1, true);
                DrawArc(c, r - 1 * s, 0, Mathf.Tau, 40, ink, 2 * s, true);
                text = ink;
            }
            else
            {
                DrawCircle(c, r, UiStyle.SurfaceSunken, true, -1, true);
                DrawArc(c, r - 0.5f * s, 0, Mathf.Tau, 40, ink with { A = 0.35f }, 1 * s, true);
            }
            if (node.Id == selected) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Accent, 1.6f * s, true);
            else if (node.Id == Hovered) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.7f }, 1.6f * s, true);

            if (node.Kind != SkillKind.Hub && Inside(node, mode)) Centred(font, UiStyle.SizeLabel, node.Short, c, text);
        }
    }

    // Each chain's II and III, which the mixed mode marks inside the circle and leaves unnamed.
    static bool Chained(SkillNode node) => node.Short is "II" or "III";
    static bool Named(SkillNode node, SkillMapPanel.Labels mode) =>
        mode == SkillMapPanel.Labels.Names || (mode == SkillMapPanel.Labels.Mixed && !Chained(node));
    static bool Inside(SkillNode node, SkillMapPanel.Labels mode) =>
        mode == SkillMapPanel.Labels.Short || (mode == SkillMapPanel.Labels.Mixed && Chained(node));

    // Where a node's name goes: below, above, right or left of it, whichever lies furthest from its edges (below
    // and above preferred a little, as they read best).
    Rect2 NameBox(SkillNode node, Font font, int size, List<Rect2> placed)
    {
        var c = At(node.Id);
        float r = Radius(node), gap = 2 * UiStyle.Scale;
        var extent = new Vector2(font.GetStringSize(node.Name, HorizontalAlignment.Left, -1, size).X, font.GetHeight(size));
        var ways = SkillMap.Neighbours(node.Id).Select(n => (At(n) - c).Normalized()).ToList();
        (Vector2 Dir, float Bonus)[] sides = [(Vector2.Down, 0.35f), (Vector2.Up, 0.25f), (Vector2.Right, 0), (Vector2.Left, 0)];
        var bounds = new Rect2(Vector2.Zero, Size == Vector2.Zero ? CustomMinimumSize : Size);
        Rect2 Box(Vector2 dir) => new(dir == Vector2.Down ? new Vector2(c.X - extent.X / 2, c.Y + r + gap)
            : dir == Vector2.Up ? new Vector2(c.X - extent.X / 2, c.Y - r - gap - extent.Y)
            : dir == Vector2.Right ? new Vector2(c.X + r + 2 * gap, c.Y - extent.Y / 2)
            : new Vector2(c.X - r - 2 * gap - extent.X, c.Y - extent.Y / 2), extent);
        // Clear of the edges it leaves by, inside the graph, and off other nodes and the names already set down.
        float Score((Vector2 Dir, float Bonus) side)
        {
            var box = Box(side.Dir);
            float score = side.Bonus + (ways.Count == 0 ? 0 : ways.Min(w => Mathf.Abs(side.Dir.AngleTo(w))));
            if (!bounds.Encloses(box)) score -= 10;
            foreach (var other in SkillMap.Nodes)
                if (other.Id != node.Id && Touches(box.Grow(2 * UiStyle.Scale), At(other.Id), Radius(other))) score -= 3;
            foreach (var name in placed)
                if (name.Grow(2 * UiStyle.Scale).Intersects(box)) score -= 3;
            return score;
        }
        return Box(sides.MaxBy(Score).Dir);
    }

    static bool Touches(Rect2 box, Vector2 c, float r) => c.Clamp(box.Position, box.End).DistanceTo(c) < r;

    void Centred(Font font, int size, string text, Vector2 c, Color colour)
    {
        var extent = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        DrawString(font, c + new Vector2(-extent.X / 2, font.GetAscent(size) - extent.Y / 2), text, HorizontalAlignment.Left, -1, size, colour);
    }
}

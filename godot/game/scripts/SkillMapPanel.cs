using Godot;

namespace SpaceGarden;

// The crawlers' skill map (step 7d; DESIGN.md, Crawlers > Wisdom and the skill map) in a window of its own, opened from
// a Home's toolbar or the Crawlers window's header. It shows the garden's colony: its wisdom in the header, its nodes
// owned, buyable or locked. The graph is laid out as Jeremy's sketch (docs/crawler-skill-map.png), its coordinates
// scaled down. A node shows one of three states: owned (filled in its branch's colour), buyable (next to an owned one:
// ringed in it) or locked (sunken and faint). Hovering or tapping a node shows its name, effect and cost under the
// graph; Buy (or a second tap on a selected node) buys it, if the wisdom covers it (Garden.BuySkill, through BuyPressed).
public partial class SkillMapPanel : FloatingWindow
{
    // How node names show (--skilllabels): under every node, short labels inside the circles only, or a mix (names
    // under the jobs and each chain's first node, II and III inside the rest).
    public enum Labels { Mixed, Names, Short }

    // Mock looks for the prettier map (--skillstyle, Dec 15, for Jeremy to pick from): Now (as it was), Lit (glowing
    // owned nodes and lit paths), Vines (curved branch-coloured links over soft branch washes) or Tidy (flat rings).
    public enum Looks { Now, Lit, Vines, Tidy }
    public Looks Look { get; set; } = Looks.Now;

    // Buy pressed on a node the wisdom covers.
    public event Action<Skill>? BuyPressed;

    Garden? garden;
    static readonly SkillState None = new(); // (before a garden is shown)
    public SkillState State => garden?.Colony.Skills ?? None;
    double Wisdom => garden?.Colony.Wisdom ?? 0;
    public double WisdomNow => Wisdom;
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

    // Where each node sits in the sketch (docs/crawler-skill-map.png, 1077 × 1035 px), read off it by eye; a few nudged
    // (Idle to Ponder, Sturdy I, and the Shaman's four) so their names don't collide. Dance and Tend swapped places,
    // links and all, Tend Refresh going with Tend (Jeremy, playtest 3, Dec 13: "swap dance and tend").
    static readonly Dictionary<Skill, Vector2> Sketch = new()
    {
        [Skill.Crawlers] = new(468, 560),
        [Skill.Research] = new(362, 444), [Skill.Research2] = new(290, 385), [Skill.Research3] = new(220, 338),
        [Skill.Ponder] = new(352, 289), [Skill.Ponder2] = new(280, 229), [Skill.Ponder3] = new(210, 183),
        [Skill.IdleToPonder] = new(362, 172), [Skill.Wisdom] = new(279, 541),
        [Skill.Sturdy1] = new(462, 176), [Skill.Sturdy2] = new(520, 124), [Skill.Sturdy3] = new(586, 44),
        [Skill.Tend] = new(540, 264), [Skill.Tend2] = new(628, 205), [Skill.Tend3] = new(710, 132),
        [Skill.Power] = new(562, 398), [Skill.Power2] = new(676, 338), [Skill.Power3] = new(783, 265),
        [Skill.Elite] = new(749, 435), [Skill.EliteSpeed] = new(897, 338), [Skill.EliteHealth] = new(912, 435),
        [Skill.ExtraElite] = new(1026, 316),
        [Skill.Speed1] = new(726, 575), [Skill.Speed2] = new(863, 575), [Skill.Speed3] = new(1008, 560),
        [Skill.Dance] = new(655, 693), [Skill.Dance2] = new(786, 693), [Skill.Dance3] = new(932, 679), [Skill.TendRefresh] = new(651, 290),
        [Skill.Breed] = new(468, 712), [Skill.Breed2] = new(485, 827),
        [Skill.Eating1] = new(597, 771), [Skill.Eating2] = new(643, 856), [Skill.Eating3] = new(677, 944),
        [Skill.Longevity1] = new(350, 800), [Skill.Longevity2] = new(315, 884), [Skill.Longevity3] = new(244, 970),
        [Skill.Shaman] = new(220, 673), [Skill.Buff] = new(70, 650), [Skill.Bless2] = new(120, 760),
        [Skill.ExtraShaman] = new(50, 860), [Skill.Execute] = new(190, 862),
    };

    // The sketch scaled to the panel (at 100%), and the room kept round it for radii and labels.
    const float Fit = 0.56f;
    static readonly Vector2 Origin = Sketch.Values.Aggregate(new Vector2(float.MaxValue, float.MaxValue), (m, p) => m.Min(p));
    const float PadLeft = 44, PadTop = 18, PadRight = 40, PadBottom = 34;
    const float HubRadius = 27, JobRadius = 15, BoostRadius = 11;

    static readonly Vector2 Extent = Sketch.Values.Aggregate(Vector2.Zero, (m, p) => m.Max(p)) - Origin;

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

    // Each branch's colour (the command colours; DESIGN.md): purple Research, gold Power, brown Tend, blue Breed, grey
    // Shaman and Elite; Sturdy brown and Speed gold since Dance and Tend swapped. Ponder and Dance take their crawlers' colours, pink-purple and pale yellow (Jeremy, playtest 3,
    // Dec 15). Jobs take its ink; boosts a lighter tint.
    static Color Hue(string group) => group switch
    {
        "Ponder" or "Idle to Ponder" => GardenView.Rgb(CommandLook.Rgb(CommandKind.Ponder)),
        "Dance" => GardenView.Rgb(CommandLook.Rgb(CommandKind.Dance)),
        "Research" or "Wisdom" => new Color(0x8A4FE0FF),
        "Charge" or "Speed" => new Color(0xC9A227FF),
        "Tend" or "Tend Refresh" or "Sturdy" => new Color(0xA0582EFF),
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

    // The soft lights laid on the ground this frame, so a name's patch can match the ground under it.
    readonly List<(Vector2 C, float R, Color Colour)> washes = new();

    void Wash(Vector2 c, float r, Color colour)
    {
        washes.Add((c, r, colour));
        DrawTextureRect(Soft, new Rect2(c - new Vector2(r, r), new Vector2(2 * r, 2 * r)), false, colour);
    }

    Color Ground(Vector2 at) => washes.Aggregate(UiStyle.SurfaceOpaque,
        (g, w) => g.Lerp(w.Colour with { A = 1 }, w.Colour.A * Mathf.Max(0, 1 - at.DistanceTo(w.C) / w.R)));

    void Glow(Vector2 c, float r, Color colour) => Wash(c, r, colour);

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

    // A link's points, inner end first: straight, or (Vines) a gentle curve that always bends the same way round the
    // hub, so the branches swirl a little.
    Vector2[] Path(Skill a, Skill b, bool curved)
    {
        if (Depth[a] > Depth[b]) (a, b) = (b, a);
        Vector2 p = At(a), q = At(b);
        if (!curved) return [p, q];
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

    void Line(Vector2[] points, Color from, Color to, float width)
    {
        var colours = new Color[points.Length];
        for (int i = 0; i < points.Length; i++) colours[i] = from.Lerp(to, points.Length == 1 ? 0 : i / (float)(points.Length - 1));
        DrawPolylineColors(points, colours, width, true);
    }

    // The colour family a node belongs to (its branch's hue), for the Vines washes.
    static readonly (Color Hue, Skill[] Nodes)[] Families = SkillMap.Nodes.Where(n => n.Kind != SkillKind.Hub)
        .GroupBy(n => Hue(n.Group)).Select(g => (g.Key, g.Select(n => n.Id).ToArray())).ToArray();

    public override void _Process(double delta)
    {
        // Lit: a node the wisdom covers breathes, so the map is redrawn while one shows (about 20 times a second).
        if (panel.Look != SkillMapPanel.Looks.Lit || !IsVisibleInTree()) return;
        if ((breathTick -= delta) > 0) return;
        breathTick = 0.05;
        if (panel.State.AnyAffordable(panel.WisdomNow)) QueueRedraw();
    }

    double breathTick;

    public override void _Draw()
    {
        var state = panel.State;
        var look = panel.Look;
        float s = UiStyle.Scale;
        washes.Clear();
        double wisdom = panel.WisdomNow;
        bool canPay = wisdom >= state.NextCost;

        // The ground: a faint pool of light round the hub (Lit), or each branch's own soft wash, stronger as more of it
        // is learned (Vines).
        if (look == SkillMapPanel.Looks.Lit)
            Wash(At(Skill.Crawlers), Mathf.Max(Size.X, Size.Y) * 0.62f, new Color(1, 1, 1, 0.045f));
        else if (look == SkillMapPanel.Looks.Vines)
            foreach (var (hue, nodes) in Families)
            {
                var c = nodes.Aggregate(Vector2.Zero, (m, n) => m + At(n)) / nodes.Length;
                float r = nodes.Max(n => At(n).DistanceTo(c)) + 34 * s;
                float learned = nodes.Count(state.Owns) / (float)nodes.Length;
                Wash(c, r, UiStyle.KindInk(hue) with { A = 0.06f + 0.12f * learned });
            }

        // Lit: the glows, under everything else: soft round owned nodes, breathing round one the wisdom covers.
        if (look == SkillMapPanel.Looks.Lit)
            foreach (var node in SkillMap.Nodes)
            {
                var c = At(node.Id);
                float r = Radius(node);
                if (node.Kind == SkillKind.Hub) Glow(c, r * 2.4f, UiStyle.Text with { A = 0.16f });
                else if (state.Owns(node.Id)) Glow(c, r * 2.6f, Ink(node) with { A = 0.30f });
                else if (canPay && state.CanReach(node.Id)) Glow(c, r * 2.6f, Ink(node) with { A = 0.10f + 0.22f * UiStyle.Breath() });
            }

        // Edges.
        foreach (var (a, b) in SkillMap.Edges)
        {
            bool ownA = state.Owns(a), ownB = state.Owns(b);
            var (inner, outer) = Depth[a] <= Depth[b] ? (a, b) : (b, a);
            Color inkIn = Ink(SkillMap.Node(inner)), inkOut = Ink(SkillMap.Node(outer));
            switch (look)
            {
                case SkillMapPanel.Looks.Lit:
                {
                    var path = Path(a, b, false);
                    if (ownA && ownB)
                    {
                        Line(path, inkIn with { A = 0.16f }, inkOut with { A = 0.16f }, 7 * s);
                        Line(path, inkIn, inkOut, 2.2f * s);
                    }
                    else if (ownA || ownB)
                    {
                        var open = ownA ? b : a;
                        var from = At(ownA ? a : b);
                        DrawDashedLine(from, At(open), Ink(SkillMap.Node(open)) with { A = 0.6f }, 1.5f * s, 4 * s, true, true);
                    }
                    else DrawLine(path[0], path[1], new Color(1, 1, 1, 0.10f), 1 * s, true);
                    break;
                }
                case SkillMapPanel.Looks.Vines:
                {
                    var path = Path(a, b, true);
                    if (ownA && ownB) Line(path, inkIn with { A = 0.95f }, inkOut with { A = 0.95f }, 2.6f * s);
                    else if (ownA || ownB) Line(path, inkIn with { A = 0.5f }, inkOut with { A = 0.5f }, 1.8f * s);
                    else Line(path, inkIn with { A = 0.18f }, inkOut with { A = 0.18f }, 1.4f * s);
                    break;
                }
                case SkillMapPanel.Looks.Tidy:
                {
                    if (ownA && ownB) DrawLine(At(a), At(b), inkOut, 2.5f * s, true);
                    else if (ownA || ownB) DrawLine(At(a), At(b), Ink(SkillMap.Node(ownA ? b : a)) with { A = 0.5f }, 1.5f * s, true);
                    else DrawLine(At(a), At(b), new Color(1, 1, 1, 0.10f), 1 * s, true);
                    break;
                }
                default:
                {
                    var colour = ownA && ownB ? UiStyle.Text with { A = 0.55f }
                        : ownA || ownB ? UiStyle.TextDim with { A = 0.45f }
                        : new Color(1, 1, 1, 0.16f);
                    DrawLine(At(a), At(b), colour, (ownA && ownB ? 2f : 1.5f) * s, true);
                    break;
                }
            }
        }

        // Names, over the edges and under the nodes: on the node's side with no edge (below if it can), each on a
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
        float breath = UiStyle.Breath();
        foreach (var node in SkillMap.Nodes)
        {
            var c = At(node.Id);
            float r = Radius(node);
            var ink = Ink(node);
            bool owned = state.Owns(node.Id), open = state.CanReach(node.Id);
            bool hub = node.Kind == SkillKind.Hub;
            Color text;
            switch (look)
            {
                case SkillMapPanel.Looks.Lit when hub:
                    DrawCircle(c, r, UiStyle.SurfaceRaised, true, -1, true);
                    DrawArc(c, r - 1 * s, 0, Mathf.Tau, 48, UiStyle.Text with { A = 0.85f }, 2 * s, true);
                    text = UiStyle.Text;
                    break;
                case SkillMapPanel.Looks.Lit:
                    if (owned)
                    {
                        DrawCircle(c, r, ink, true, -1, true);
                        text = UiStyle.OnFill;
                    }
                    else if (open)
                    {
                        DrawCircle(c, r, UiStyle.SurfaceRaised.Lerp(ink, 0.14f), true, -1, true);
                        DrawArc(c, r - 1 * s, 0, Mathf.Tau, 40, ink, 2 * s, true);
                        text = ink;
                    }
                    else
                    {
                        DrawCircle(c, r, UiStyle.SurfaceSunken, true, -1, true);
                        DrawArc(c, r - 0.5f * s, 0, Mathf.Tau, 40, UiStyle.Edge, 1 * s, true);
                        text = UiStyle.TextFaint;
                    }
                    break;
                case SkillMapPanel.Looks.Vines when hub:
                {
                    // A flower: a petal toward each of the four first jobs, in its colour, round a pale heart.
                    foreach (var n in SkillMap.Neighbours(Skill.Crawlers))
                    {
                        var dir = (At(n) - c).Normalized();
                        var petal = Ink(SkillMap.Node(n));
                        DrawSetTransform(c + dir * r * 0.78f, dir.Angle(), new Vector2(1.3f, 0.7f));
                        DrawCircle(Vector2.Zero, r * 0.42f, state.Owns(n) ? petal : UiStyle.SurfaceRaised.Lerp(petal, 0.35f), true, -1, true);
                        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                    }
                    DrawCircle(c, r * 0.5f, UiStyle.SurfaceRaised, true, -1, true);
                    DrawArc(c, r * 0.5f - 0.75f * s, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.7f }, 1.5f * s, true);
                    text = UiStyle.Text;
                    break;
                }
                case SkillMapPanel.Looks.Vines:
                    if (owned)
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
                        text = UiStyle.TextFaint;
                    }
                    break;
                case SkillMapPanel.Looks.Tidy when hub:
                    r = 22 * s;
                    DrawCircle(c, r, UiStyle.SurfaceRaised, true, -1, true);
                    DrawArc(c, r - 1 * s, 0, Mathf.Tau, 48, UiStyle.Text with { A = 0.6f }, 2 * s, true);
                    text = UiStyle.Text;
                    break;
                case SkillMapPanel.Looks.Tidy:
                    if (owned)
                    {
                        DrawCircle(c, r, ink, true, -1, true);
                        text = UiStyle.OnFill;
                    }
                    else if (open)
                    {
                        DrawCircle(c, r, UiStyle.SurfaceOpaque, true, -1, true);
                        DrawArc(c, r - 1 * s, 0, Mathf.Tau, 40, ink, 2 * s, true);
                        if (!Inside(node, mode)) DrawCircle(c, 2.5f * s, ink, true, -1, true);
                        text = ink;
                    }
                    else
                    {
                        DrawCircle(c, r, UiStyle.SurfaceOpaque, true, -1, true);
                        DrawArc(c, r - 0.5f * s, 0, Mathf.Tau, 40, UiStyle.Edge, 1 * s, true);
                        text = UiStyle.TextFaint;
                    }
                    break;
                default:
                    if (owned)
                    {
                        DrawCircle(c, r + 1.5f * s, UiStyle.DiscShadow, true, -1, true);
                        DrawCircle(c, r, ink, true, -1, true);
                        text = UiStyle.OnFill;
                    }
                    else if (open)
                    {
                        DrawCircle(c, r, UiStyle.SurfaceRaised.Lerp(ink, 0.28f), true, -1, true);
                        DrawArc(c, r - 1 * s, 0, Mathf.Tau, 40, ink, 2 * s, true);
                        text = ink;
                    }
                    else
                    {
                        DrawCircle(c, r, UiStyle.SurfaceRaised, true, -1, true);
                        DrawArc(c, r - 0.5f * s, 0, Mathf.Tau, 40, UiStyle.Edge, 1 * s, true);
                        text = UiStyle.TextFaint;
                    }
                    break;
            }
            if (hub && look == SkillMapPanel.Looks.Vines) r *= 1.15f;
            if (node.Id == selected) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Accent, 1.6f * s, true);
            else if (node.Id == Hovered) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.7f }, 1.6f * s, true);

            if (hub && look == SkillMapPanel.Looks.Vines) { }
            else if (hub) Centred(font, look == SkillMapPanel.Looks.Tidy ? UiStyle.SizeLabel : UiStyle.SizeSmall, node.Name, c, text);
            else if (Inside(node, mode)) Centred(font, UiStyle.SizeLabel, node.Short, c, text);
        }

        if (look == SkillMapPanel.Looks.Tidy) Legend();
    }

    // Tidy: a key in the bottom-right corner: learned, can learn, locked.
    void Legend()
    {
        float s = UiStyle.Scale;
        var font = UiStyle.Medium;
        int size = UiStyle.SizeSmall;
        var ink = UiStyle.TextDim;
        (string Word, int Kind)[] items = [("Learned", 0), ("Can learn", 1), ("Locked", 2)];
        float x = Size.X - 4 * s, y = Size.Y - 10 * s;
        foreach (var (word, kind) in items.AsEnumerable().Reverse())
        {
            float w = font.GetStringSize(word, HorizontalAlignment.Left, -1, size).X;
            x -= w;
            DrawString(font, new Vector2(x, y + font.GetAscent(size) / 2 - 1 * s), word, HorizontalAlignment.Left, -1, size, ink);
            x -= 12 * s;
            var c = new Vector2(x, y);
            if (kind == 0) DrawCircle(c, 5 * s, UiStyle.Text, true, -1, true);
            else if (kind == 1) DrawArc(c, 4.5f * s, 0, Mathf.Tau, 24, UiStyle.Text, 1.6f * s, true);
            else DrawArc(c, 4.5f * s, 0, Mathf.Tau, 24, UiStyle.Edge, 1 * s, true);
            x -= 18 * s;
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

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

    public override void _Draw()
    {
        var state = panel.State;
        float s = UiStyle.Scale;

        // Edges: bright between owned nodes, dimmer to a buyable one, faint among the locked.
        foreach (var (a, b) in SkillMap.Edges)
        {
            bool ownA = state.Owns(a), ownB = state.Owns(b);
            var colour = ownA && ownB ? UiStyle.Text with { A = 0.55f }
                : ownA || ownB ? UiStyle.TextDim with { A = 0.45f }
                : new Color(1, 1, 1, 0.16f);
            DrawLine(At(a), At(b), colour, (ownA && ownB ? 2f : 1.5f) * s, true);
        }

        // Names, over the edges and under the nodes: on the node's side with no edge (below if it can), each on a
        // patch of the panel's colour, so a line never runs through a word.
        var mode = panel.LabelMode;
        var nameFont = UiStyle.Medium;
        int nameSize = UiStyle.SizeSmall;
        var placed = new List<Rect2>();
        foreach (var node in SkillMap.Nodes)
        {
            if (node.Kind == SkillKind.Hub || !Named(node, mode)) continue;
            var box = NameBox(node, nameFont, nameSize, placed);
            placed.Add(box);
            DrawRect(box.Grow(1 * s), UiStyle.SurfaceOpaque);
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
            Color text;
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
            if (node.Id == selected) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Accent, 1.6f * s, true);
            else if (node.Id == Hovered) DrawArc(c, r + 3.5f * s, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.7f }, 1.6f * s, true);

            if (node.Kind == SkillKind.Hub) Centred(font, UiStyle.SizeSmall, node.Name, c, text);
            else if (Inside(node, mode)) Centred(font, UiStyle.SizeLabel, node.Short, c, text);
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

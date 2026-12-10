using Godot;

namespace SpaceGarden;

// A bud of each plantable kind (DESIGN.md, Tending commands: "New sprout"), then prune; Unhook takes a part off the
// pot or trellis holding it, and Remove takes a shaping tool away. The shaping bar (build mode) places a pot, a
// trellis or a well, and Done leaves build mode. The core's menu (CoreMenu) opens the garden card (Info), build mode,
// Ambient, Minimised and the settings.
public enum Tool
{
    Stem, Generator, Lab, Grove, Home, Seedling, Hub, HubPanel, Prune, Unhook, Remove, Pot, Trellis, Well, Sway, Done,
    Info, Almanac, Research, Build, Ambient, Minimise, Settings, SkillMap,
}

// The little pill of tools that floats above a tapped part (or above a shaping tool tapped in build mode, with just
// Remove; or below the core, if its menu had no room under it). Icons are drawn, not images, so they stay crisp at any scale. It fades in and out and
// follows its part as the plant sways.
public partial class Toolbar : PanelContainer
{
    public event Action<Tool>? Used;
    public PlantNode? Target { get; private set; }
    public ShapingTool? TargetTool { get; private set; }
    // Whether a part has room to grow a bud of a kind (its links, and the garden's capacity).
    public Func<PlantNode, NodeKind, bool> CanGrow = (_, _) => true;
    // Whether the bud forming on a part could change to this kind (see Garden.CanChangeBud).
    public Func<PlantNode, NodeKind, bool> CanChange = (_, _) => false;
    readonly Dictionary<Tool, string> tips = new();

    static string Article(NodeKind kind)
    {
        var name = NodeSpecs.All[kind].Name.ToLowerInvariant();
        return ("aeiou".Contains(name[0]) ? "an " : "a ") + name;
    }
    // Whether a bud tool shows at all: the seedling's while a seedling slot is free, the Hub's while one can be planted, the Home's once unlocked.
    public Func<NodeKind, bool> Offered = _ => true;
    // Whether the Hub's panel is open (its button on the Hub's toolbar is lit then).
    public Func<bool> HubPanelOpen = () => false;
    // Whether the skill map is open (its button on a Home's toolbar is lit then).
    public Func<bool> SkillMapOpen = () => false;
    // Whether the tutorial lets the player do this now (see Garden.TutorialAllows): held-back buttons are greyed.
    public Func<TutorialAction, NodeKind?, bool> Allows = (_, _) => true;

    // The kind each bud tool grows.
    public static NodeKind? KindOf(Tool tool) => tool switch
    {
        Tool.Stem => NodeKind.Stem,
        Tool.Generator => NodeKind.Generator,
        Tool.Lab => NodeKind.Lab,
        Tool.Grove => NodeKind.Grove,
        Tool.Home => NodeKind.Home,
        Tool.Seedling => NodeKind.Seedling,
        Tool.Hub => NodeKind.Hub,
        _ => null,
    };

    readonly Dictionary<Tool, ToolButton> buttons = new();
    // In place of the bud buttons when every link of the part is taken: "Links full", before the remaining tools.
    MarginContainer full = null!;
    Tween? fade;

    public Toolbar()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        Build();
    }

    // At a new text size: built again, as it was (its buttons, what's armed).
    public void Restyle()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        buttons.Clear();
        Build();
        SetArmed(armed);
        Refresh();
        Size = Vector2.Zero;
    }

    void Build()
    {
        AddThemeStyleboxOverride("panel", UiStyle.Pill());
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);
        var buds = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        buds.AddThemeConstantOverride("separation", 0);
        buds.Alignment = BoxContainer.AlignmentMode.Center;
        row.AddChild(buds);
        full = new MarginContainer { MouseFilter = MouseFilterEnum.Stop, Visible = false };
        full.AddThemeConstantOverride("margin_left", UiStyle.Space2);
        full.AddThemeConstantOverride("margin_right", UiStyle.Space2);
        full.AddChild(new Label
        {
            Text = "Links full",
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            LabelSettings = UiStyle.FontSmall(),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        row.AddChild(full);
        foreach (var (tool, tip) in new[]
        {
            (Tool.Stem, "Grow a stem"), (Tool.Generator, "Grow a generator"), (Tool.Lab, "Grow a lab"),
            (Tool.Grove, "Grow a grove"), (Tool.Home, "Grow a Home"), (Tool.Seedling, "Grow a seedling"),
            (Tool.Hub, "Grow the Hub"),
            (Tool.HubPanel, "Hub upgrades"), (Tool.SkillMap, "Skill map"), (Tool.Unhook, "Take it off its pot or trellis"),
            (Tool.Prune, "Prune"), (Tool.Remove, "Remove"),
        })
        {
            var button = new ToolButton(tool) { TooltipText = tip };
            tips[tool] = tip;
            button.Pressed += () => Used?.Invoke(tool);
            buttons[tool] = button;
            (KindOf(tool) != null ? buds : row).AddChild(button);
        }
    }

    // The tutorial's beckon on one of its buttons (or none).
    public void SetBeckon(Tool? tool)
    {
        foreach (var (t, button) in buttons) button.Beckon = t == tool;
    }

    public void ShowFor(PlantNode node) => Show(node, null);

    public void ShowFor(ShapingTool tool) => Show(null, tool);

    void Show(PlantNode? node, ShapingTool? tool)
    {
        bool wasShowing = Target != null || TargetTool != null;
        Target = node;
        TargetTool = tool;
        Refresh();
        if (wasShowing) return;
        if (!Visible) Modulate = Colors.Transparent;
        Visible = true;
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 1);
    }

    public void Refresh()
    {
        foreach (var (tool, button) in buttons) button.Visible = (tool == Tool.Remove) == (TargetTool != null);
        // (A shaping tool's toolbar has no buds, so no note over them: it mustn't keep the last part's.)
        full.Visible = false;
        if (Target == null) return;
        buttons[Tool.Unhook].Visible = Target.TiedTo != null;
        // The Hub's own: its upgrades panel, as the core's menu has Research.
        buttons[Tool.HubPanel].Visible = Target.IsHub;
        buttons[Tool.HubPanel].Active = Target.IsHub && HubPanelOpen();
        // A Home's: the crawlers' skill map (7d).
        bool home = Target.Spec.Kind == NodeKind.Home;
        buttons[Tool.SkillMap].Visible = home;
        buttons[Tool.SkillMap].Active = home && SkillMapOpen();
        // A part with room for only its parent's link (a generator, lab or grove) can't grow anything: no buds.
        bool buds = Target.MaxLinks > 1;
        // A core of one link (the start) offers the stem's button alone, while that link is free (or its bud forms),
        // so a garden that pruned its last stem can grow one again (Jeremy, Nov 3). With more, the core's as any part.
        bool lone = Target.Parent == null && Target.MaxLinks == 1;
        if (lone) buds = Target.CanBranch || Target.FormingBud;
        foreach (var (tool, button) in buttons)
            if (KindOf(tool) is { } kind)
            {
                // Its bud is growing here now (or a wild flower standing in for it).
                button.Forming = Target.Forming is { } forming && Target.FormingBud && Garden.IsBudOf(forming, kind);
                // (A seedling's or the Hub's shows only while one could be planted, or one forms here.)
                button.Visible = buds && (Offered(kind) || button.Forming) && (!lone || kind == NodeKind.Stem);
                // (While a bud forms: its own button cancels it, another changes it, starting over.)
                button.Enabled = button.Forming || Target.FormingBud ? Allows(TutorialAction.CancelBud, kind) && (button.Forming || CanChange(Target, kind))
                    : CanGrow(Target, kind) && Allows(TutorialAction.Bud, kind);
                button.TooltipText = button.Forming ? $"Cancel the {NodeSpecs.All[Target.Forming!.Value].Name.ToLowerInvariant()} bud (its growth is lost)"
                    : Target.FormingBud ? $"Change the bud to {Article(kind)} (it starts over)"
                    : tips[tool];
            }
        buttons[Tool.Prune].Visible = Target.Parent != null; // the core can't be pruned
        buttons[Tool.Prune].Enabled = Allows(TutorialAction.Prune, null);
        // Every link taken (a bud forming holds one, but then its button shows it growing instead): the buds give way
        // to "Links full".
        full.Visible = buds && Target.Links >= Target.MaxLinks && !Target.FormingBud;
        if (full.Visible)
        {
            full.TooltipText = $"Links {UiStyle.Num(Target.Links, Target.MaxLinks)}: no room for a bud";
            foreach (var (tool, button) in buttons)
                if (KindOf(tool) != null) button.Visible = false;
        }
    }

    // The prune's question waiting for its second tap: the scissors in Danger meanwhile (or none).
    Tool? armed;

    public void SetArmed(Tool? tool)
    {
        armed = tool;
        foreach (var (t, button) in buttons) button.Armed = t == tool;
    }

    public void HideAway()
    {
        if (!Visible || (Target == null && TargetTool == null)) return;
        Target = null;
        TargetTool = null;
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 0);
        fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // Sits centred just above the part (below it if there's no room, or if asked: the core's menu is above), kept
    // inside the window.
    public void Follow(Vector2 partOnScreen, float partRadiusOnScreen, Vector2 viewport, bool below = false)
    {
        var size = GetCombinedMinimumSize();
        var above = partOnScreen - new Vector2(size.X / 2, partRadiusOnScreen + 16 + size.Y);
        if (below || above.Y < 4) above.Y = partOnScreen.Y + partRadiusOnScreen + 16;
        Position = above.Clamp(new Vector2(4, 4), viewport - size - new Vector2(4, 4));
        Size = size;
    }
}

public partial class ToolButton : Control
{
    public event Action? Pressed;
    public bool Enabled = true;
    public bool Active;
    public bool Forming; // a bud tool whose kind is growing on the part now: outlined, pulsing
    public bool Dot; // an alert: a small red dot on the disc's rim, top right (something waits behind it)
    public bool Beckon; // the tutorial's next thing to touch: a pulsing gold ring around it
    public bool Armed; // its question waits for a second tap (the prune's): the icon in Danger
    public string? Badge; // a small count in the corner (how many more of a shaping tool can be placed)
    public readonly Tool Tool;
    // Drawn on a disc of its own, in the pill's look (the core's menu, where the buttons stand apart).
    public readonly bool Disc;
    public bool Hover { get; private set; }

    // (At 100%: a button's size and its drawing take the text size, its icon drawn round its middle by UiStyle.ScaleAround.)
    public const float DiscRadius = 18; // one disc size with the evolution menu's (ui-style.md 3.5)
    public const float Size32 = 32; // the hit area (2.2); icons draw in its middle 20 × 20
    public const float HoverRadius = 15;
    public const float Stroke = 1.6f; // every icon's line (2.6)
    public static float HitSize => UiStyle.Px(Size32);
    const float FormingPulseSeconds = UiStyle.MotionBreath;

    public ToolButton(Tool tool, bool disc = false)
    {
        Tool = tool;
        Disc = disc;
        float side = disc ? UiStyle.Px(DiscRadius * 2 + 2) : HitSize;
        CustomMinimumSize = new Vector2(side, side);
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { Hover = true; QueueRedraw(); };
        MouseExited += () => { Hover = false; QueueRedraw(); };
    }

    // Its tooltip wraps (the shaping tools' are long).
    public override GodotObject _MakeCustomTooltip(string forText) => UiStyle.Tooltip(forText);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            AcceptEvent();
            if (Enabled) Pressed?.Invoke();
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) QueueRedraw(); // Enabled/Active change from outside
    }

    // The tutorial's beckon (see Widget.UpdateTutorial): a gold ring, breathing, on a soft dark edge so it shows over a
    // light window as well as a dark one.
    public static readonly Color BeckonGold = UiStyle.Accent;
    public const float BeckonSeconds = UiStyle.MotionBreath;

    public static void DrawBeckon(CanvasItem on, Vector2 c, float radius)
    {
        float beat = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / BeckonSeconds);
        float r = radius + 1 + 3 * beat;
        on.DrawArc(c, r, 0, Mathf.Tau, 40, UiStyle.BeckonShade, 4, true);
        on.DrawArc(c, r, 0, Mathf.Tau, 40, BeckonGold with { A = 0.5f + 0.5f * beat }, 2, true);
    }

    // The skill map's icon (a Home's toolbar, the Crawlers window's header): a hub ring with three nodes off it, one
    // going on to a fourth, as the map grows from its hub.
    public static void DrawSkillMap(CanvasItem on, Vector2 c, Color ink, float w)
    {
        var hub = c + new Vector2(-1.5f, 2.5f);
        Vector2 a = c + new Vector2(-6, -4.5f), b = c + new Vector2(4, -5.5f), d = c + new Vector2(6, 4), e = c + new Vector2(7, -1);
        foreach (var p in new[] { a, b, d }) on.DrawLine(hub + (p - hub).Normalized() * 3, p, ink, w, true);
        on.DrawLine(b, e, ink, w, true);
        on.DrawArc(hub, 3, 0, Mathf.Tau, 20, ink, w, true);
        foreach (var p in new[] { a, b, d, e }) on.DrawCircle(p, 1.7f, ink);
    }

    // Any part's shape, centred at c with this radius, in a colour (from its texture, so a wild flower's too).
    public static void DrawShape(CanvasItem on, Vector2 c, Shape shape, float radius, Color colour)
    {
        float d = Textures.ShapeDiameter(radius);
        on.DrawTextureRect(Textures.Shape(shape), new Rect2(c - new Vector2(d, d) / 2, new Vector2(d, d)), false, colour);
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        if (Disc)
        {
            UiStyle.DrawDisc(this, c, DiscRadius, Hover ? UiStyle.TextFaint : UiStyle.Edge);
        }
        if (Beckon) DrawBeckon(this, c, Disc ? DiscRadius + 2 : 14);
        if (Hover && Enabled) DrawCircle(c, HoverRadius, UiStyle.HoverFill);
        var ink = !Enabled ? UiStyle.TextFaint : Armed ? UiStyle.Danger : Active ? UiStyle.Accent : UiStyle.Text;
        const float w = Stroke;
        var tool = Tool;
        if (Toolbar.KindOf(tool) is { } kind)
        {
            // A bud: the kind's own shape in its own colour, greyed when there's no room for it.
            var spec = NodeSpecs.All[kind];
            var colour = GardenView.Rgb(spec.Rgb);
            // While its bud grows on the part, it keeps its colour (the part has no room for another just then) and
            // a pulsing outline in it rings it.
            if (!Enabled && !Forming) colour = UiStyle.TextFaint;
            if (Textures.InAtlas(spec.Shape))
            {
                // A seedling's sprout, drawn from its texture (its ring a circle).
                DrawShape(this, c, spec.Shape, 8, colour);
                if (Forming)
                {
                    float beat = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / FormingPulseSeconds);
                    DrawArc(c, 11 + 1.5f * beat, 0, Mathf.Tau, 32, colour with { A = 0.35f + 0.55f * beat }, 1.4f, true);
                }
                return;
            }
            var points = GardenView.UnitPolygon(spec.Shape);
            for (int i = 0; i < points.Length; i++) points[i] = c + points[i].Rotated(-Mathf.Pi / 2) * 7;
            DrawColoredPolygon(points, colour);
            if (Forming)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / FormingPulseSeconds);
                var ring = new Vector2[points.Length + 1];
                for (int i = 0; i < points.Length; i++) ring[i] = c + (points[i] - c) * (1.55f + 0.2f * pulse);
                ring[^1] = ring[0];
                DrawPolyline(ring, colour with { A = 0.35f + 0.55f * pulse }, 1.4f, true);
            }
            return;
        }
        switch (tool)
        {
            case Tool.Info: // an i in a ring
                DrawArc(c, 8, 0, Mathf.Tau, 24, ink, w, true);
                DrawCircle(c + new Vector2(0, -3.8f), 1.3f, ink);
                DrawLine(c + new Vector2(0, -0.8f), c + new Vector2(0, 4.5f), ink, w, true);
                break;
            case Tool.Almanac: // an open book
                DrawPolyline([c + new Vector2(-7, -4), c + new Vector2(0, -2.5f), c + new Vector2(7, -4), c + new Vector2(7, 5),
                    c + new Vector2(0, 6.5f), c + new Vector2(-7, 5), c + new Vector2(-7, -4)], ink, w, true);
                DrawLine(c + new Vector2(0, -2.5f), c + new Vector2(0, 6.5f), ink, w, true);
                break;
            case Tool.HubPanel: // two chevrons rising: upgrades
                DrawPolyline([c + new Vector2(-5.5f, 0), c + new Vector2(0, -5), c + new Vector2(5.5f, 0)], ink, w, true);
                DrawPolyline([c + new Vector2(-5.5f, 5.5f), c + new Vector2(0, 0.5f), c + new Vector2(5.5f, 5.5f)], ink, w, true);
                break;
            case Tool.SkillMap: // a little graph: the skill map
                DrawSkillMap(this, c, ink, w);
                break;
            case Tool.Research: // a flask, a gene bubbling in it
                DrawPolyline([c + new Vector2(-2.5f, -7), c + new Vector2(-2.5f, -2), c + new Vector2(-7, 6),
                    c + new Vector2(7, 6), c + new Vector2(2.5f, -2), c + new Vector2(2.5f, -7)], ink, w, true);
                DrawLine(c + new Vector2(-4, -7), c + new Vector2(4, -7), ink, w, true);
                DrawCircle(c + new Vector2(0, 2.5f), 1.6f, ink);
                break;
            case Tool.Build: // the pot, as on the shaping bar, in the button's ink
                ShapingLook.DrawIcon(this, Tool.Pot, c + new Vector2(0, 1), ink);
                break;
            case Tool.Ambient: // a crescent moon: the garden faded back
                DrawArc(c + new Vector2(-1, 0), 7, Mathf.Pi * 0.3f, Mathf.Pi * 1.7f, 24, ink, w, true);
                DrawArc(c + new Vector2(2.2f, -1.2f), 5.2f, Mathf.Pi * 0.55f, Mathf.Pi * 1.45f, 20, ink, w, true);
                break;
            case Tool.Minimise: // down into the taskbar
                DrawPolyline([c + new Vector2(-4.5f, -4.5f), c + new Vector2(0, 0), c + new Vector2(4.5f, -4.5f)], ink, w, true);
                DrawLine(c + new Vector2(0, -7), c + new Vector2(0, 0), ink, w, true);
                DrawLine(c + new Vector2(-6.5f, 5), c + new Vector2(6.5f, 5), ink, w, true);
                break;
            case Tool.Settings: // a cog
                DrawArc(c, 4.6f, 0, Mathf.Tau, 20, ink, w, true);
                for (int i = 0; i < 8; i++)
                {
                    var u = Vector2.FromAngle(i * Mathf.Tau / 8);
                    DrawLine(c + u * 5.4f, c + u * 8, ink, w, true);
                }
                break;
            case Tool.Unhook: // a hook, opened
                DrawArc(c + new Vector2(0, 2), 4.5f, 0, Mathf.Pi * 1.25f, 16, ink, w, true);
                DrawLine(c + new Vector2(4.5f, 2), c + new Vector2(4.5f, -7), ink, w, true);
                DrawLine(c + new Vector2(-6.5f, -4), c + new Vector2(-2.5f, -8), ink, w, true);
                break;
            case Tool.Remove: // a cross
                DrawLine(c + new Vector2(-5, -5), c + new Vector2(5, 5), ink, w, true);
                DrawLine(c + new Vector2(5, -5), c + new Vector2(-5, 5), ink, w, true);
                break;
            case Tool.Done: // a tick
                DrawPolyline([c + new Vector2(-6, 0), c + new Vector2(-2, 4.5f), c + new Vector2(6, -5)], ink, w, true);
                break;
            case Tool.Pot or Tool.Trellis or Tool.Well or Tool.Sway:
                ShapingLook.DrawIcon(this, tool, c, Enabled ? ShapingLook.Tint : UiStyle.TextFaint);
                // How many more can be placed: on a small sunken disc at the button's bottom-right corner.
                if (Badge != null)
                {
                    UiStyle.ResetScale(this); // (the count is sized already)
                    UiStyle.DrawCount(this, Size - new Vector2(UiStyle.CountDisc, UiStyle.CountDisc), UiStyle.CountDisc, Badge,
                        Enabled ? UiStyle.Text : UiStyle.TextFaint);
                    UiStyle.ScaleAround(this, c);
                }
                break;
            case Tool.Prune: // scissors
                DrawArc(c + new Vector2(-3.5f, 4.5f), 2.6f, 0, Mathf.Tau, 16, ink, w, true);
                DrawArc(c + new Vector2(3.5f, 4.5f), 2.6f, 0, Mathf.Tau, 16, ink, w, true);
                DrawLine(c + new Vector2(-2, 2.5f), c + new Vector2(4, -7), ink, w, true);
                DrawLine(c + new Vector2(2, 2.5f), c + new Vector2(-4, -7), ink, w, true);
                break;
        }
        if (Dot)
        {
            var dot = c + Vector2.FromAngle(-Mathf.Pi / 4) * (Disc ? DiscRadius - 2 : 11);
            DrawCircle(dot, 4.5f, UiStyle.Surface);
            DrawCircle(dot, 3.5f, UiStyle.Danger);
        }
    }
}

// Build mode's bar (DESIGN.md, Shaping the garden; its look: ui-style.md 3.13): one row of the Move garden handle, a
// pot, a trellis and a well to place, each with how many more the caps allow (greyed, with the garden size that brings
// it, until then), and Done. Pressing a tool starts carrying a new one off the bar: it follows the pointer until let
// go. (The two views' switches moved to the Garden card on Dec 3: ViewSwitches.)
public partial class ShapingBar : PanelContainer
{
    public event Action<ShapingKind>? Started;
    public event Action? Done;
    // Move garden (Jeremy, Nov 3): a handle; dragging it moves the whole garden, tools and all.
    public event Action? MoveStarted;

    readonly Dictionary<ShapingKind, ToolButton> buttons = new();
    MoveHandle handle = null!;
    Control handleDivider = null!;
    ToolButton done = null!;
    Tween? fade;
    bool showing;

    public ShapingBar()
    {
        MouseFilter = MouseFilterEnum.Stop;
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
        buttons.Clear();
        Build();
        Size = Vector2.Zero;
    }

    void Build()
    {
        AddThemeStyleboxOverride("panel", UiStyle.BuildBar());
        // One row (ui-style.md 3.13): the Move garden handle, the tools, Done; a divider between each group.
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);
        handle = new MoveHandle { TooltipText = "Drag to move the garden" };
        handle.Grabbed += () => MoveStarted?.Invoke();
        row.AddChild(handle);
        row.AddChild(handleDivider = UiStyle.PillDivider());

        foreach (var (kind, tool) in new[] { (ShapingKind.Pot, Tool.Pot), (ShapingKind.Trellis, Tool.Trellis), (ShapingKind.Well, Tool.Well),
            (ShapingKind.Sway, Tool.Sway) })
        {
            var button = new ToolButton(tool);
            button.Pressed += () => Started?.Invoke(kind);
            buttons[kind] = button;
            row.AddChild(button);
        }
        row.AddChild(UiStyle.PillDivider());

        done = new ToolButton(Tool.Done) { TooltipText = "Done tending" };
        done.Pressed += () => Done?.Invoke();
        row.AddChild(done);
    }

    // The tutorial's beckon on a tool's button (or none).
    public void SetBeckon(ShapingKind? kind, bool done = false)
    {
        foreach (var (k, button) in buttons) button.Beckon = k == kind;
        this.done.Beckon = done;
    }

    // What each tool's button says: how many more can be placed, or the garden size that brings it.
    public void Refresh(Garden garden)
    {
        // (The tutorial's Tending Mode holds back every tool but the pot, and moving the garden.)
        handle.Visible = handleDivider.Visible = garden.TutorialAllows(TutorialAction.MoveGarden);
        foreach (var (kind, button) in buttons)
        {
            int cap = garden.Capacity.Of(kind), left = cap - garden.Shaping.Count(t => t.Kind == kind);
            button.Enabled = left > 0 && garden.TutorialAllows(TutorialAction.Shaping, shaping: kind);
            button.Badge = cap > 0 ? $"{left}" : null;
            string name = ShapingLook.Name(kind);
            int size = garden.Tracking.MostMainNodes;
            string more = Tuning.NextToolSize(kind, size) is { } at ? $" Another at garden size {at}." : "";
            button.TooltipText = cap == 0 ? $"{name}: comes at garden size {Tuning.NextToolSize(kind, size)} (now {size}: "
                    + $"the most stems and flowers it has had, the core too). {ShapingLook.Does(kind)}"
                : left > 0 ? $"{name}: drag one into the garden.{more} {ShapingLook.Does(kind)}"
                : $"{name}: all placed.{more} {ShapingLook.Does(kind)}";
        }
    }

    public void Appear(bool show)
    {
        if (show == showing) return;
        showing = show;
        fade?.Kill();
        if (show)
        {
            if (!Visible) Modulate = Colors.Transparent;
            Visible = true;
        }
        fade = UiStyle.Fade(this, this, show ? 1 : 0, UiStyle.MotionBase);
        if (!show) fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // Centred just above this point (the top of build mode's backdrop), kept inside the window.
    public void Follow(Vector2 above, Vector2 viewport)
    {
        var size = GetCombinedMinimumSize();
        Position = (above - new Vector2(size.X / 2, size.Y + 6)).Clamp(new Vector2(4, 4), viewport - size - new Vector2(4, 4));
        Size = size;
    }
}

// Build mode's Move garden handle (Jeremy, Nov 3): four arrows from a centre, first on the shaping bar; a press
// on it starts moving the whole garden (the widget follows the pointer while it's held).
public partial class MoveHandle : Control
{
    public event Action? Grabbed;

    public MoveHandle()
    {
        CustomMinimumSize = new Vector2(ToolButton.HitSize, ToolButton.HitSize);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Move;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
            AcceptEvent();
            Grabbed?.Invoke();
        };
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        bool hovered = GetGlobalRect().HasPoint(GetGlobalMousePosition());
        var ink = hovered ? UiStyle.Text : UiStyle.TextDim;
        if (hovered) DrawCircle(c, ToolButton.HoverRadius, UiStyle.HoverFill);
        const float arm = 8.5f, head = 3; // (in the icons' 20 px area)
        foreach (var dir in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
        {
            var tip = c + dir * arm;
            DrawLine(c, tip, ink, ToolButton.Stroke, true);
            var side = new Vector2(-dir.Y, dir.X);
            DrawLine(tip, tip - dir * head + side * head, ink, ToolButton.Stroke, true);
            DrawLine(tip, tip - dir * head - side * head, ink, ToolButton.Stroke, true);
        }
    }
}

// The tutorial's beckon around a line or a button (a card's Forming line, Research's Buy): a gold frame breathing just
// outside its parent, drawn over it. Laid on a control that isn't a container, so it sits where it's anchored.
public partial class BeckonFrame : Control
{
    public BeckonFrame()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetLeft = OffsetTop = -UiStyle.Px(4);
        OffsetRight = OffsetBottom = UiStyle.Px(4);
    }

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        float beat = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / ToolButton.BeckonSeconds);
        var rect = new Rect2(Vector2.Zero, Size).Grow(beat * 2);
        DrawRect(rect, UiStyle.BeckonShade, false, 4);
        DrawRect(rect, ToolButton.BeckonGold with { A = 0.5f + 0.5f * beat }, false, 2);
    }
}

// The special views' switches (Jeremy, Nov 3; DESIGN.md, Shaping the garden), "Power", "Mote paths" and, once a crawler
// lives, "Crawlers" (step 7c): one at a time, or none. On the Garden card since Dec 3 (Jeremy, from the beta; until then on Build mode's bar), so they're
// found with the garden's other numbers. Quiet buttons, Toggle-on while their view shows (ui-style.md 3.2).
public partial class ViewSwitches : HBoxContainer
{
    public event Action<HeatView>? Picked;
    readonly Dictionary<HeatView, Button> buttons = new();

    // The view switched on now.
    public HeatView View { get; private set; }

    public ViewSwitches(HeatView view = HeatView.None)
    {
        MouseFilter = MouseFilterEnum.Pass;
        AddThemeConstantOverride("separation", UiStyle.Space1);
        foreach (var (kind, text, tip) in new[]
        {
            (HeatView.Power, "Power", "Show each part's power on a heat map"),
            (HeatView.Blobs, "Mote paths", "Show where gene, growth and buff motes have been going"),
            (HeatView.Crawlers, "Crawlers", "Ring each crawler and list them all"),
        })
        {
            var toggle = new Button
            {
                Text = text, TooltipText = tip, ToggleMode = true,
                FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            toggle.Toggled += on =>
            {
                Set(on ? kind : HeatView.None);
                Picked?.Invoke(View);
            };
            buttons[kind] = toggle;
            toggle.Visible = kind != HeatView.Crawlers; // (offered once a crawler lives: see Offer)
            AddChild(toggle);
        }
        Set(view);
    }

    // Switched to this view (or none), without telling anyone.
    public void Set(HeatView view)
    {
        View = view;
        foreach (var (kind, button) in buttons)
        {
            button.SetPressedNoSignal(kind == view);
            UiStyle.Style(button, kind == view ? UiStyle.ButtonKind.ToggleOn : UiStyle.ButtonKind.Quiet);
        }
    }

    // Shows or hides one view's switch (the Crawlers view's only once a crawler lives, step 7c).
    public void Offer(HeatView view, bool shown)
    {
        if (buttons.TryGetValue(view, out var button)) button.Visible = shown;
    }
}

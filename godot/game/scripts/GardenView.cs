using Godot;
using Num = System.Numerics;

namespace SpaceGarden;

// The special views (see GardenView.Heat), switched on the Garden card: Crawlers (step 7c) only rings the crawlers.
public enum HeatView { None, Power, Blobs, Crawlers }

// Draws the garden each frame, back to front: stems, the motes travelling along them, soft halos (and the glow where
// a mote is absorbed), the parts, then the core's marks and the ring on the part under the pointer. The parts of a
// branch just pruned drift off loose, fading out. Nothing here changes the garden.
//
// Each layer is a child canvas item drawn in as few draw calls as possible, however big the plant: the stems, the
// halos, the motes and each kind of shape are one instanced batch apiece (a textured quad per part, or per stem,
// stretched along it). Drawing every part separately cost about four draw calls a part (884 a frame at 220 parts),
// which was most of the widget's CPU time.
public partial class GardenView : Node2D
{
    // A part's outline and fill brightness, from empty (Dim) to full (Dim + Lit): the outline bright, the fill dark.
    const float OutlineDim = 0.55f, OutlineLit = 0.6f, FillDim = 0.12f, FillLit = 0.3f;

    // The outline's width in garden units: a little wider on big parts (about 3.4 on the core, 1.4 on a fruit).
    static float OutlineWidth(float radius) => 1 + 0.08f * radius;

    // The dark edge round each part and under each stem (in garden units, added to the radius or width).
    const float EdgeWidth = 1.4f;
    static readonly Color Edge = new(0, 0, 0, 0.55f);

    public PlantNode? Highlight;
    // The tutorial's next part to touch (see Widget.UpdateTutorial): a gold ring breathing around it.
    public PlantNode? Beckon;
    // Where a part.s beckon ring is now (in the view.s own units): its centre and radius, for the tutorial.s arrow.
    public (Vector2 At, float Radius) RingOf(PlantNode node) => (At(node), node.Spec.Radius * GrowIn(node) + 6);

    // Dev aid (--labels): each wild flower's name beside it, for a sheet of their looks.
    public bool Labels;

    // CoreHover: the pointer is on the core in Ambient mode, where a tap wakes the garden, and the core brightens a
    // little.
    public bool CoreHover;
    float coreHover;

    // While the garden can't be seen nothing is redrawn (Godot then renders nothing at all).
    public bool Frozen;

    // The shaping tools (DESIGN.md, Shaping the garden) under the plant: as clear as ToolsWanted (the widget sets it
    // by display mode: faint while tending, full in build mode, hidden in Ambient), the HotTool (under the pointer, or
    // where a dragged part would drop) brighter, or only its HotHandle if that's what the pointer is on. In build mode
    // (Building) a dark backdrop fades in round the plant and its tools, and the tools' handles show.
    public float ToolsWanted;
    public bool Building;
    // Build mode's special views (Jeremy, Nov 3), drawn over the plant: each part's power as heat, or where blobs have
    // been going lately (Garden.Traffic) as heat along the links.
    public HeatView Heat;
    readonly Node2D heatLayer = new();
    public ShapingTool? HotTool;
    public ShapingHandle HotHandle;
    float toolsAlpha, backdropAlpha, backdropRadius;
    Vector2 backdropCentre;
    static readonly Color Backdrop = Color.FromHtml("171a1f"); // a dark grey, barely cool

    readonly Garden garden;
    readonly Node2D backdropLayer = new(), shapingLayer = new(), linkLayer = new(), haloLayer = new(), shapeLayer = new(),
        formingLayer = new(), potLayer = new(), markLayer = new(), moteLayer = new(), wildLayer = new(), wildFormingLayer = new();
    // Stems are tapered (links, linkEdges); fruit stalks are straight.
    readonly Batch links = new(), linkEdges = new(), straight = new(), halos = new(), moteDots = new();
    const float MoteRadius = 2; // a blob's dot, in garden units (the original's)
    readonly Dictionary<Shape, Batch> shapes = new(), forming = new();
    // The wild flowers' shapes, from one atlas (see Textures.Atlas): one batch for the parts, one for their buds.
    readonly Batch wildShapes = new(cells: true), wildForming = new(cells: true);
    float highlightRing;
    float blend = 1;

    // A bud of a new part starts this far towards grey and this dark (a share of its hue's brightness), and brightens
    // into its full hue as it grows (see DrawForming). Placeholders.
    const float BudStartGrey = 0.6f, BudStartShade = 0.4f;
    // And has a thin, almost white rim this wide (garden units, as OutlineWidth), to stand out inside its parent.
    const float BudRimWidth = 1f;
    static readonly Color BudRim = new(0.92f, 0.95f, 0.92f, 0.85f);

    // Small moments (marks): a ring widening off a part as it pops out, a glint on a fruit as it appears, and a
    // ripple out from the core as an upgrade is bought (seconds since each began).
    const float PopSeconds = 0.8f, RippleSeconds = 2.4f, RippleGap = 0.4f;
    static readonly Color RippleTint = UiStyle.Gene; // the genes' purple
    readonly List<float> ripples = new();
    int boughtSeen;
    // A Bloomling's bloom (step 5c): a burst off the wild flower it became, seconds since it began.
    const float BloomSeconds = 2.4f;
    readonly List<(PlantNode Flower, float Age)> blooms = new();
    // Alerts (DESIGN.md, Information display; --alerts=off turns them off): while something waits on the player, a ring
    // in its hue closes in on the part it waits at, faint and close, over and over with a short pause between (AlertGapSeconds):
    // an upgrade affordable in Research (the genes' purple, on the core), Hub points to spend (the Hub's green, on the
    // Hub), a Bloomling's choice (its own hue), wisdom for a skill-map node (the Home's ink, on the oldest Home). It's
    // constant while something waits, so it plays at the idle frame rate.
    public bool Alerts = true;
    public float AlertGapSeconds = 1.2f;
    const float InwardSeconds = 2.4f;
    readonly Dictionary<PlantNode, float> nextAlert = new(); // seconds till each waiting part's next ring
    readonly List<(PlantNode At, Color Tint, float Age)> inward = new();
    // Whether a bloom's burst is showing (the widget runs at full frame rate meanwhile).
    public bool Moving => blooms.Count > 0;
    readonly HashSet<PlantNode> restored = new(); // put back by an undo: they grow in again, with no moment

    public void Restored(IEnumerable<PlantNode> nodes) => restored.UnionWith(nodes);

    public GardenView(Garden garden)
    {
        this.garden = garden;
        boughtSeen = garden.Bought;
        foreach (var shape in Enum.GetValues<Shape>())
        {
            shapes[shape] = new Batch();
            forming[shape] = new Batch();
        }
        shapeLayer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        formingLayer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        linkLayer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        moteLayer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        linkLayer.Draw += DrawLinks;
        haloLayer.Draw += DrawHalos;
        shapeLayer.Draw += DrawShapes;
        wildLayer.Draw += DrawWild;
        wildFormingLayer.Draw += DrawWildForming;
        formingLayer.Draw += DrawForming;
        markLayer.Draw += DrawMarks;
        moteLayer.Draw += DrawMotes;
        backdropLayer.Draw += DrawBackdrop;
        shapingLayer.Draw += DrawShaping;
        potLayer.Draw += DrawPots;
        heatLayer.Draw += DrawHeat;
        foreach (var layer in new[] { wildLayer, wildFormingLayer })
        {
            layer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            layer.Material = Textures.AtlasMaterial;
        }
        SetUpCrawlers(); // (their layer over the parts, under the marks: see GardenView.Crawlers.cs)
        foreach (var layer in new[] { backdropLayer, shapingLayer, linkLayer, moteLayer, haloLayer, shapeLayer, wildLayer, formingLayer, wildFormingLayer, potLayer, crawlerLayer, markLayer, heatLayer })
            AddChild(layer);
    }

    // Whether a point (in garden units) is on build mode's backdrop, which catches every click on it.
    public bool OnBackdrop(Num.Vector2 point) =>
        backdropAlpha > 0.5f && V(point).DistanceTo(backdropCentre) < backdropRadius;

    // Whether the backdrop has been laid out round the plant (from its first frame in build mode).
    public bool BackdropShown => backdropAlpha > 0 && backdropRadius > 0;

    // The top of the backdrop, in garden units (the shaping bar sits there).
    public Num.Vector2 BackdropTop => new(backdropCentre.X, backdropCentre.Y - backdropRadius * 0.92f);

    public override void _Process(double delta)
    {
        if (Frozen) return;
        float dt = (float)delta;
        highlightRing = Mathf.MoveToward(highlightRing, Highlight == null ? 0 : 1, dt * 6);
        coreHover = Mathf.MoveToward(coreHover, CoreHover ? 1 : 0, dt * 5);
        // An upgrade bought ripples the genes' purple out from the core.
        if (garden.Bought > boughtSeen) ripples.Add(0);
        boughtSeen = garden.Bought;
        for (int i = ripples.Count - 1; i >= 0; i--)
            if ((ripples[i] += dt) >= RippleSeconds + RippleGap) ripples.RemoveAt(i);
        foreach (var flower in garden.JustBloomed) blooms.Add((flower, 0));
        garden.JustBloomed.Clear();
        for (int i = blooms.Count - 1; i >= 0; i--)
        {
            blooms[i] = (blooms[i].Flower, blooms[i].Age + dt);
            if (blooms[i].Age >= BloomSeconds || !garden.Nodes.Contains(blooms[i].Flower)) blooms.RemoveAt(i);
        }
        if (Alerts) FollowAlerts(dt);
        blend = (float)Engine.GetPhysicsInterpolationFraction();
        toolsAlpha = Mathf.MoveToward(toolsAlpha, ToolsWanted, dt * 3);
        backdropAlpha = Mathf.MoveToward(backdropAlpha, Building ? 1 : 0, dt * 3);
        if (backdropAlpha > 0) FollowBackdrop(dt);
        backdropLayer.QueueRedraw();
        shapingLayer.QueueRedraw();
        potLayer.QueueRedraw();
        linkLayer.QueueRedraw();
        haloLayer.QueueRedraw();
        shapeLayer.QueueRedraw();
        formingLayer.QueueRedraw();
        wildLayer.QueueRedraw();
        wildFormingLayer.QueueRedraw();
        markLayer.QueueRedraw();
        moteLayer.QueueRedraw();
        heatLayer.QueueRedraw();
        FollowCrawlers(dt);
        crawlerLayer.QueueRedraw();
    }

    // The power view's fixed scale (Jeremy, Nov 3), to tune by hand: each stop is a fill (1 = full) and its colour,
    // in order; a fill between two stops blends their colours, below the first or past the last takes its colour.
    // Empty red, yellow at 75%, full green, teal from 125% past full.
    static readonly (float Fill, Color Colour)[] PowerStops =
    [
        (0f, new Color(0.95f, 0.2f, 0.15f)),   // red
        (0.75f, new Color(1f, 0.85f, 0.15f)),  // yellow
        (1f, new Color(0.25f, 0.9f, 0.3f)),    // green
        (1.25f, new Color(0.1f, 0.85f, 0.85f)), // teal
    ];

    static Color FillColour(float fill)
    {
        if (fill <= PowerStops[0].Fill) return PowerStops[0].Colour;
        for (int i = 1; i < PowerStops.Length; i++)
        {
            var (to, colour) = PowerStops[i];
            if (fill <= to)
            {
                var (from, before) = PowerStops[i - 1];
                return before.Lerp(colour, (fill - from) / (to - from));
            }
        }
        return PowerStops[^1].Colour;
    }

    // Power: a disc on each part in its fill's colour (the fixed scale above).
    // Blob paths: each link gets a line per blob kind (genes, growth, buffs) side by side, each in its kind's colour,
    // strong where that kind's traffic is heaviest and fading to faint where it's light (each kind against its own
    // busiest link); a line with none of that kind lately isn't drawn.
    void DrawHeat()
    {
        if (Heat is HeatView.None or HeatView.Crawlers) return;
        if (Heat == HeatView.Power)
        {
            foreach (var node in garden.Nodes)
            {
                if (node.Spec.IsFruit || node.Store <= 0) continue;
                float fill = node.Power / Garden.PowerCap(node);
                heatLayer.DrawCircle(At(node), Mathf.Max(node.Spec.Radius * 0.9f, 6), FillColour(fill) with { A = 0.8f });
            }
            return;
        }
        foreach (var (kind, hue, offset) in TrafficLines)
        {
            float busiest = Mathf.Max(1, garden.BusiestTraffic(kind));
            foreach (var link in garden.Links)
            {
                if (link.Target.Spec.IsFruit) continue;
                // (Eased, quadratic: the busiest links stand out, light traffic fades away. Jeremy, Nov 3.)
                float share = garden.TrafficOf(link.Target, kind) / busiest;
                if (share <= 0) continue;
                float t = share * share;
                var (a, b) = (At(link.Origin), At(link.Target));
                var side = (b - a).Orthogonal().Normalized() * offset;
                // Dark and solid at the busiest, light and faint at a fifth (the strength by concentration).
                var colour = hue.Lightened(0.6f * (1 - t)) with { A = 0.25f + 0.75f * t };
                // (A thin dark edge under it, so it reads over anything.)
                heatLayer.DrawLine(a + side, b + side, new Color(0, 0, 0, 0.6f * colour.A), 6, true);
                heatLayer.DrawLine(a + side, b + side, colour, 4, true);
            }
        }
    }

    // The blob paths view's three lines: genes (the labs' purple), growth (the groves' orange) and buffs (the glow's
    // white), side by side across each link.
    static readonly (BlobKind Kind, Color Hue, float Offset)[] TrafficLines =
    [
        (BlobKind.Genes, new Color(0.45f, 0.25f, 0.85f), -4.5f),
        (BlobKind.Growth, new Color(0.9f, 0.45f, 0.05f), 0),
        (BlobKind.Buff, new Color(0.85f, 0.85f, 0.8f), 4.5f),
    ];

    // Where to draw a part this frame: blended between its last two physics ticks by how far the frame is into the
    // next, so motion is smooth at any frame rate (30 when idle, the monitor's rate when active) and not stepped
    // to the 60 Hz tick.
    // A fruit growing in starts on its part's edge (where its bud formed: see FruitSet) and moves out to where it
    // hangs on its stalk as it grows.
    Vector2 At(PlantNode node)
    {
        var p = V(Num.Vector2.Lerp(node.PreviousPosition, node.Position, blend));
        if (!node.Spec.IsFruit || node.Age >= GrowInSeconds || node.Parent is not { } parent) return p;
        var centre = At(parent);
        var hang = p - centre;
        float length = hang.Length();
        if (length < 0.01f) return p;
        var onEdge = centre + hang / length * FruitSet(Size(parent), Size(node));
        return onEdge.Lerp(p, Mathf.Clamp(node.Age / GrowInSeconds, 0, 1));
    }

    // How far from its part's centre a fruit bud forms: overlapping the part's edge a little, even off a pentagon's
    // flat side, but mostly outside it, so it buds out of the part.
    static float FruitSet(float partSize, float fruitSize) => partSize * 0.85f + fruitSize * 0.75f;

    // A part's brightness and size are its power level (DESIGN.md, Visual language; PlantNode.Level), as the
    // original's intensityInterpolation but steeper near full. Its size is its radius times its level, as the
    // original's sprite scale: an empty part shrinks to a fifth, an overfull one swells past full.
    static float Level(PlantNode node) => node.Level;

    float Size(PlantNode node) => node.Spec.Radius * GrowIn(node) * Level(node);

    // ==== LAYERS ==== \\

    // Build mode's backdrop: a dark disc round the plant and its tools, soft at the rim, gliding after them as they
    // move and grow (it sets down at once when it first appears).
    void FollowBackdrop(float dt)
    {
        var (min, max) = garden.Bounds();
        var (lo, hi) = (V(min), V(max));
        foreach (var tool in garden.Shaping)
        {
            var reach = new Vector2(1, 1) * (tool.Kind == ShapingKind.Trellis ? 12 : garden.PotRadius(tool) + ShapingTool.PotKnob + 8);
            var (a, b) = tool.Kind == ShapingKind.Trellis ? tool.Ends : (tool.Position, tool.Position);
            lo = lo.Min(V(a) - reach).Min(V(b) - reach);
            hi = hi.Max(V(a) + reach).Max(V(b) + reach);
        }
        var centre = (lo + hi) / 2;
        float radius = (hi - lo).Length() / 2 + 60;
        if (backdropRadius <= 0 || backdropAlpha < 0.05f)
        {
            backdropCentre = centre;
            backdropRadius = radius;
            return;
        }
        float k = 1 - Mathf.Exp(-3 * dt);
        backdropCentre = backdropCentre.Lerp(centre, k);
        backdropRadius = Mathf.Lerp(backdropRadius, radius, k);
    }

    // The garden moved as a whole (the move handle): the backdrop moves the same, at once.
    public void ShiftBackdrop(Num.Vector2 by) => backdropCentre += V(by);

    void DrawBackdrop()
    {
        if (backdropAlpha <= 0) return;
        float a = backdropAlpha * backdropAlpha * (3 - 2 * backdropAlpha); // eased
        var size = new Vector2(backdropRadius, backdropRadius) * 2;
        backdropLayer.DrawTextureRect(Textures.Disc, new Rect2(backdropCentre - size / 2, size), false, Backdrop with { A = Backdrop.A * a });
        backdropLayer.DrawArc(backdropCentre, backdropRadius * 0.9f, 0, Mathf.Tau, 96, ShapingLook.Tint with { A = 0.08f * a }, 1, true);
    }

    // A tool's tint as shown: as clear as the display mode allows, brighter under the pointer (or as a drop target).
    Color TintOf(ShapingTool tool)
    {
        bool hot = tool == HotTool && HotHandle == ShapingHandle.Body;
        var tint = ShapingLook.Tint with { A = toolsAlpha * (hot ? 1 : 0.75f) };
        return hot ? tint.Lightened(0.25f) : tint;
    }

    // The size a pot is drawn round: its part as drawn now (a drained part is smaller), or an empty pot's.
    float PotRadius(ShapingTool pot) => garden.Potted(pot) is { } part ? Size(part) : ShapingTool.EmptyPot;

    // Where a pot is drawn: round its part as drawn now (which glides after a moved pot), or where it is, empty. Its
    // knob is drawn from here too, so it stays with the pot.
    Vector2 PotAt(ShapingTool pot) => garden.Potted(pot) is { } part ? At(part) : V(pot.Position);

    // Pots, over the parts: each a flower pot its part sits in up to its middle, chevrons rising past the part the
    // way it faces.
    void DrawPots()
    {
        if (toolsAlpha <= 0.01f || garden.Shaping.Count == 0) return;
        float time = (float)garden.Time;
        foreach (var pot in garden.Shaping)
        {
            if (pot.Kind != ShapingKind.Pot) continue;
            var part = garden.Potted(pot);
            var at = PotAt(pot);
            var u = V(pot.Facing);
            float r = PotRadius(pot);
            ShapingLook.Pot(potLayer, at, u, r, TintOf(pot));
            // The push shown only in build mode (fading with the backdrop): tending, the pot is quiet.
            if (part != null && backdropAlpha > 0)
                ShapingLook.Rising(potLayer, at, u, r, TintOf(pot) with { A = TintOf(pot).A * backdropAlpha }, time);
        }
    }

    // Trellises and wells, under the plant, so parts on a trellis lie along it.
    void DrawShaping()
    {
        if (toolsAlpha <= 0.01f || garden.Shaping.Count == 0) return;
        float time = (float)garden.Time;
        foreach (var tool in garden.Shaping)
        {
            var tint = TintOf(tool);
            var at = V(tool.Position);
            switch (tool.Kind)
            {
                case ShapingKind.Trellis:
                    var (a, b) = tool.Ends;
                    ShapingLook.Trellis(shapingLayer, V(a), V(b), tint);
                    break;
                case ShapingKind.Well:
                    // Only in build mode (fading with the backdrop): tending, a well isn't seen at all.
                    if (backdropAlpha > 0) ShapingLook.Well(shapingLayer, at, tint with { A = tint.A * backdropAlpha }, time);
                    break;
                case ShapingKind.Sway:
                    // Only in build mode too, with its setting under it ("×1.5").
                    if (backdropAlpha <= 0) break;
                    var faded = tint with { A = tint.A * backdropAlpha };
                    ShapingLook.Sway(shapingLayer, at, tool.Dial, tool.Sway, faded, time);
                    string label = $"×{tool.Sway:0.#}";
                    var font = ThemeDB.FallbackFont;
                    float width = font.GetStringSize(label, HorizontalAlignment.Left, -1, 10).X;
                    shapingLayer.DrawString(font, at + new Vector2(-width / 2, ShapingTool.DialRadius + 13), label,
                        HorizontalAlignment.Left, -1, 10, faded);
                    break;
            }
        }
    }

    // In build mode, each tool's handles: a pot's turning knob on a faint stalk, a trellis's ends.
    void DrawHandles()
    {
        if (!Building || toolsAlpha <= 0.01f) return;
        foreach (var tool in garden.Shaping)
        {
            // A handle lights when it's the one under the pointer (or held); the rest of its tool stays as it is.
            Color KnobTint(ShapingHandle handle) => tool == HotTool && HotHandle == handle
                ? ShapingLook.Tint.Lightened(0.35f) with { A = toolsAlpha }
                : ShapingLook.Tint with { A = toolsAlpha * 0.6f };
            if (tool.Kind == ShapingKind.Pot)
            {
                var tint = KnobTint(ShapingHandle.Turn);
                var u = V(tool.Facing);
                var knob = PotAt(tool) + u * (garden.PotRadius(tool) + ShapingTool.PotKnob);
                markLayer.DrawDashedLine(PotAt(tool) + u * (PotRadius(tool) + 3), knob - u * 4, tint with { A = tint.A * 0.4f }, 1, 3, true, true);
                ShapingLook.Knob(markLayer, knob, 3.5f, tint);
            }
            else if (tool.Kind == ShapingKind.Sway)
            {
                // Its knob, just outside the dial on its arc.
                var u = V(tool.Facing);
                ShapingLook.Knob(markLayer, V(tool.Position) + u * (ShapingTool.DialRadius + ShapingTool.DialKnob), 3.5f,
                    KnobTint(ShapingHandle.Turn));
            }
            else if (tool.Kind == ShapingKind.Trellis)
            {
                var (a, b) = tool.Ends;
                ShapingLook.Knob(markLayer, V(a), 4, KnobTint(ShapingHandle.EndA));
                ShapingLook.Knob(markLayer, V(b), 4, KnobTint(ShapingHandle.EndB));
            }
        }
    }

    // Each stem is a soft-edged quad stretched from end to end, tapering from its parent's end to its own (the taper
    // is in the texture: see Textures.Taper), over a wider dark one so it shows over a light window. The stems thin
    // with depth too.
    void DrawLinks()
    {
        links.Begin();
        linkEdges.Begin();
        straight.Begin();
        foreach (var link in garden.Links)
            if (!Ghosted || !link.Target.Spec.IsFruit) AddLink(link);
        linkEdges.Draw(linkLayer, Textures.Taper);
        links.Draw(linkLayer, Textures.Taper);
        straight.Draw(linkLayer, Textures.Line);
    }

    void AddLink(Link link)
    {
        // As the original's link (FDGLink.getColor): its target's colour, dim at rest, the whole stem lit by a power
        // flash and fading (Link.Flash: Tuning.FlashPeak, fading at LinkFlashFadePerSecond). (The original rested at
        // 30%; 45% keeps the stems readable over a dark desktop.) Back to the original's flash and fade from a wipe
        // along the stem, whose motion distracted (Jeremy, Nov 3).
        var colour = Shade(Hue(link.Target.Spec), 0.45f + 0.55f * (Ghosted ? 0 : link.Flash));
        colour.A = Mathf.Min(1, GrowIn(link.Target) * 1.5f) * (Ghosted ? GhostAlpha : 1);
        float width = LinkWidth(link.Target);
        if (Span(link) is not var (from, to)) return;
        var along = to - from; // the texture's parent end is at the origin
        float length = along.Length();
        var normal = new Vector2(-along.Y, along.X) / length / Textures.LineCore;
        var edge = Edge;
        edge.A *= colour.A;
        if (link.Target.Spec.IsFruit)
        {
            // A fruit's stalk is short and thin already: straight, so it stays visible.
            straight.AddAxes(from + along / 2, along, normal * (width + EdgeWidth), edge);
            straight.AddAxes(from + along / 2, along, normal * width, colour);
            return;
        }
        links.AddAxes(from + along / 2, along, normal * width, colour);
        linkEdges.AddAxes(from + along / 2, along, normal * (width + EdgeWidth), edge);
    }

    // Where a stem shows: from its parent's rim to its own (the parts hide the rest), so its whole taper is seen.
    // Null while the two overlap.
    (Vector2 From, Vector2 To)? Span(Link link)
    {
        var a = At(link.Origin);
        var along = At(link.Target) - a;
        float length = along.Length();
        float rimA = Size(link.Origin) * 0.85f, rimB = Size(link.Target) * 0.85f; // as drawn: a drained part is smaller
        if (length - rimA - rimB < 0.5f) return null;
        var dir = along / length;
        return (a + dir * rimA, a + along - dir * rimB);
    }

    // A stem's width at its parent's end: every stem alike, tapering to StemEndWidth at its own (Textures.TaperEnd).
    // A fruit's stalk is thinner, and even.
    public const float StemWidth = 2, StemEndWidth = 1; // the original's stems were an even 2
    static float LinkWidth(PlantNode target) => target.Spec.IsFruit ? 1.2f : StemWidth;

    // Under each part, a soft halo of its power; and where a mote was just absorbed, a glow of the mote's colour that
    // widens a little as it fades, so it's seen that something happened.
    void DrawHalos()
    {
        halos.Begin();
        foreach (var node in Ghosted ? [] : garden.Nodes)
        {
            var colour = ColourOf(node.Spec);
            float halo = Mathf.Min(1, Level(node));
            colour.A = 0.15f * halo * halo; // faint, and only on full parts
            // A Comet Bloom is bright while active: a wider, stronger halo.
            bool bright = Garden.IsActive(node);
            if (bright) colour.A *= 3;
            halos.AddRound(At(node), Size(node) * (bright ? 5.5f : 3.6f), colour);
            if (node.Glow <= 0) continue;
            // Tight round the part and strong: the halo twice over.
            var glow = Rgb(node.GlowRgb).Lightened(0.2f);
            glow.A = node.Glow;
            float radius = Mathf.Max(node.Spec.Radius * GrowIn(node), Size(node));
            float diameter = radius * (3.4f + 0.6f * (1 - node.Glow));
            halos.AddRound(At(node), diameter, glow);
            halos.AddRound(At(node), diameter, glow);
        }
        halos.Draw(haloLayer, Textures.Halo);
    }

    // Each part is its shape three times: a thin dark edge, so it stands out over a light window too; then, as in the
    // original, a crisp outline in its hue and a dark fill tinted with it a little smaller on top. Power brightens
    // both; even a drained part keeps an outline that reads. A pruned branch drifting off fades out as it goes.
    void DrawShapes() => DrawParts(atlas: false);

    // The wild flowers, from the atlas, in a layer of their own over the rest (its material moves each quad onto its
    // cell).
    void DrawWild() => DrawParts(atlas: true);

    void DrawParts(bool atlas)
    {
        if (atlas) wildShapes.Begin();
        else foreach (var batch in shapes.Values) batch.Begin();
        foreach (var node in garden.Nodes)
        {
            if (Textures.InAtlas(node.Spec.Shape) != atlas || (Ghosted && node.Spec.IsFruit)) continue;
            AddPart(node, Ghosted ? GhostAlpha : 1);
        }
        foreach (var cut in garden.Cut)
            foreach (var node in cut.Nodes)
                if (Textures.InAtlas(node.Spec.Shape) == atlas) AddPart(node, cut.FadeOf(node));
        if (atlas)
        {
            if (wildShapes.Count > 0) wildShapes.Draw(wildLayer, Textures.Atlas);
        }
        else foreach (var (shape, batch) in shapes) batch.Draw(shapeLayer, Textures.Shape(shape));
    }

    void AddPart(PlantNode node, float alpha)
    {
        float size = Size(node);
        if (size < 0.2f) return;
        float level = Level(node);
        var colour = Hue(node.Spec);
        var outline = Shade(colour, OutlineDim + OutlineLit * level);
        var fill = Shade(colour, FillDim + FillLit * level);
        var edge = Edge;
        outline.A = fill.A = alpha;
        edge.A *= alpha;
        var (batch, cell) = BatchFor(node.Spec.Shape, shapes, wildShapes);
        var at = At(node);
        var (sin, cos) = MathF.SinCos(node.Rotation);
        batch.AddTurned(at, Textures.ShapeDiameter(size + EdgeWidth), cos, sin, edge, cell);
        batch.AddTurned(at, Textures.ShapeDiameter(size), cos, sin, outline, cell);
        batch.AddTurned(at, Textures.ShapeDiameter(Mathf.Max(0.1f, size - OutlineWidth(node.Spec.Radius))), cos, sin, fill, cell);
    }

    // The batch a shape is drawn in (a wild flower's: the atlas's), and its cell there.
    static (Batch, Vector2) BatchFor(Shape shape, Dictionary<Shape, Batch> basic, Batch atlas) =>
        Textures.InAtlas(shape) ? (atlas, Textures.CellOf(shape)) : (basic[shape], default);

    // What growth blobs are forming (DESIGN.md, Economy, Blobs), over the parts. A fruit bud swells from a speck to
    // its full size just off its part's rim, where it'll hang. A bud of a new part is a full-sized silhouette inside its
    // parent from the moment it starts, dark and grey, brightening into its final hue as it grows, until it pops out
    // (see Garden.AddNear).
    void DrawForming() => DrawBuds(atlas: false);

    // A wild flower's bud, from the atlas (see DrawWild).
    void DrawWildForming() => DrawBuds(atlas: true);

    readonly Dictionary<PlantNode, NodeKind> waitingBuds = new();

    void DrawBuds(bool atlas)
    {
        if (atlas) wildForming.Begin();
        else foreach (var batch in forming.Values) batch.Begin();
        // A bud the last growth blob completed is a part already (the rules count a blob as it leaves), hidden until that
        // blob arrives (its Age below zero): its silhouette stays in its parent, whole, until then, rather than
        // vanishing for the blob's trip (Jeremy, playtest 2: a gap between a grown bud and its part).
        waitingBuds.Clear();
        foreach (var node in garden.Nodes)
            if (node.Age < 0 && !node.Spec.IsFruit && node.Parent is { } parent) waitingBuds[parent] = node.Spec.Kind;
        foreach (var node in garden.Nodes)
        {
            NodeKind kind;
            float look;
            if (node.Forming is { } formingKind && (node.FormingLook > 0 || node.FormingBud)) (kind, look) = (formingKind, node.FormingLook);
            else if (waitingBuds.TryGetValue(node, out var waiting)) (kind, look) = (waiting, Tuning.BudGrowth);
            else continue;
            var spec = NodeSpecs.All[kind];
            if (Textures.InAtlas(spec.Shape) != atlas || (Ghosted && spec.IsFruit)) continue; // (no fruit under the paths)
            var (batch, cell) = BatchFor(spec.Shape, forming, wildForming);
            float grown = look / (spec.IsFruit ? Tuning.FruitGrowth : Tuning.BudGrowth);
            float level = Level(node) * GrowIn(node);
            var at = At(node);
            var (sin, cos) = MathF.SinCos(node.Rotation);
            var colour = ColourOf(spec);
            float size;
            if (spec.IsFruit)
            {
                size = Mathf.Lerp(0.8f, spec.Radius, grown) * level;
                // Turning with its part, at a slot of its own, on its part's edge (see FruitSet), so it buds out of
                // it rather than floating beside it.
                var dir = new Vector2(cos, sin).Rotated(node.Fruits.Count * 2.1f);
                at += dir * FruitSet(Size(node), size);
                colour.A = 0.9f;
            }
            else
            {
                // Full size at once, so a new bud is plain to see; dark and grey at first, its hue coming in as it
                // grows, bright at the end to show inside its parent's dark fill.
                size = Mathf.Min(spec.Radius, node.Spec.Radius * 0.7f) * level;
                float l = colour.Luminance;
                var dark = Shade(colour.Lerp(new Color(l, l, l), BudStartGrey), BudStartShade);
                colour = dark.Lerp(colour, Mathf.Clamp(grown, 0, 1));
                // A thin, almost white rim round it, so it reads against the parent's fill however dark it starts
                // (opaque on top, so the rim doesn't show through).
                var rim = BudRim with { A = BudRim.A * level };
                if (Ghosted)
                {
                    // (Under the blob paths: a grey ghost like the rest, no rim.)
                    float grey = colour.R * 0.3f + colour.G * 0.59f + colour.B * 0.11f;
                    colour = new Color(grey, grey, grey, GhostAlpha);
                    batch.AddTurned(at, Textures.ShapeDiameter(size), cos, sin, colour, cell);
                    continue;
                }
                batch.AddTurned(at, Textures.ShapeDiameter(size + BudRimWidth), cos, sin, rim, cell);
                colour.A = 1;
            }
            batch.AddTurned(at, Textures.ShapeDiameter(size), cos, sin, colour, cell);
        }
        if (atlas)
        {
            if (wildForming.Count > 0) wildForming.Draw(wildFormingLayer, Textures.Atlas);
        }
        else foreach (var (shape, batch) in forming) batch.Draw(formingLayer, Textures.Shape(shape));
    }

    // The core's light while the pointer is on it in Ambient mode, build mode's link counts, and the hover ring.
    void DrawMarks()
    {
        DrawHandles();
        var core = garden.Core;
        if (coreHover > 0)
            markLayer.DrawCircle(At(core), Size(core) * 1.02f, ColourOf(core.Spec).Lightened(0.6f) with { A = 0.22f * coreHover });

        if (backdropAlpha > 0 && !Ghosted) DrawLinkCounts();
        if (Labels) DrawLabels();

        if (Highlight != null && highlightRing > 0)
        {
            float r = Highlight.Spec.Radius * GrowIn(Highlight) + 4 + 2 * (1 - highlightRing);
            // The text's own white on a soft dark edge, so it shows over a light window as well as a dark one.
            markLayer.DrawArc(At(Highlight), r, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.35f * highlightRing), 3.5f, true);
            markLayer.DrawArc(At(Highlight), r, 0, Mathf.Tau, 40, UiStyle.Text with { A = highlightRing }, 1.5f, true);
        }

        if (Beckon != null && garden.Nodes.Contains(Beckon))
            ToolButton.DrawBeckon(markLayer, At(Beckon), Beckon.Spec.Radius * GrowIn(Beckon) + 6);

        DrawMoments();
        if (garden.CatchingUp) DrawCatchingUp();
    }

    // A catch-up under way (Main.StartCatchUp): a ring round the core filling clockwise from the top with the time
    // grown, on a faint track on a soft dark edge as the hover ring, and a panel in the middle of the plant saying so.
    StyleBoxFlat? catchUpPanel;

    void DrawCatchingUp()
    {
        var core = At(garden.Core);
        float r = garden.Core.Spec.Radius + 9;
        float done = (float)garden.CatchUpProgress;
        markLayer.DrawArc(core, r, 0, Mathf.Tau, 64, new Color(0, 0, 0, 0.35f), 5, true);
        markLayer.DrawArc(core, r, 0, Mathf.Tau, 64, UiStyle.Text with { A = 0.18f }, 3, true);
        if (done > 0.005f)
            markLayer.DrawArc(core, r, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * done, Math.Max(3, (int)(64 * done)),
                UiStyle.Text, 3, true);

        // A big panel over the plant, at screen size (Jeremy, playtest 3, Dec 13: "big popup with text 'catching up'"):
        // "Catching up" in large type, and how far through it is.
        float k = GetViewport().GetCanvasTransform().X.Length(); // screen pixels per garden unit
        var titleFont = UiStyle.SemiBold;
        int titleSize = UiStyle.Px(28), noteSize = UiStyle.SizeBody;
        const string title = "Catching up";
        string note = $"{Mathf.FloorToInt(done * 100)}%";
        var titleExtent = titleFont.GetStringSize(title, HorizontalAlignment.Left, -1, titleSize);
        var noteExtent = UiStyle.Medium.GetStringSize(note, HorizontalAlignment.Left, -1, noteSize);
        float padX = UiStyle.Px(24), padY = UiStyle.Px(16), gap = UiStyle.Px(4);
        var box = new Vector2(Mathf.Max(titleExtent.X, noteExtent.X) + 2 * padX, titleExtent.Y + gap + noteExtent.Y + 2 * padY);
        // Centred on the middle of the plant (Jeremy, Dec 14: "in the middle of the plant, not under the core").
        var (min, max) = garden.Bounds();
        markLayer.DrawSetTransform((V(min) + V(max)) / 2, 0, new Vector2(1 / k, 1 / k));
        float top = -box.Y / 2;
        markLayer.DrawStyleBox(catchUpPanel ??= UiStyle.Panel(), new Rect2(-box.X / 2, top, box.X, box.Y));
        markLayer.DrawString(titleFont, new Vector2(-titleExtent.X / 2, top + padY + titleFont.GetAscent(titleSize)), title,
            HorizontalAlignment.Left, -1, titleSize, UiStyle.Text);
        markLayer.DrawString(UiStyle.Medium, new Vector2(-noteExtent.X / 2, top + padY + titleExtent.Y + gap + UiStyle.Medium.GetAscent(noteSize)),
            note, HorizontalAlignment.Left, -1, noteSize, UiStyle.TextDim);
        markLayer.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // In build mode, on each part that can have 2 or more links: its links used against the most it can have (a
    // forming bud's counts, as it holds one) on a soft dark patch (ui-style.md 3.13), white with only its parent's
    // (1/N), faint when full (N/N: finished, not wrong), the accent between. Drawn at screen size, so the count stays
    // crisp at any plant scale.
    static readonly Color LinksFew = UiStyle.Text, LinksSome = UiStyle.Accent, LinksFull = UiStyle.TextFaint;

    void DrawLinkCounts()
    {
        float k = GetViewport().GetCanvasTransform().X.Length(); // screen pixels per garden unit
        float alpha = backdropAlpha;
        foreach (var node in garden.Nodes)
        {
            if (node.Spec.IsFruit || node.MaxLinks < 2) continue;
            int used = node.Links + (node.FormingBud ? 1 : 0);
            var colour = used >= node.MaxLinks ? LinksFull : used <= 1 ? LinksFew : LinksSome;
            markLayer.DrawSetTransform(At(node), 0, new Vector2(1 / k, 1 / k));
            UiStyle.DrawLinksBadge(markLayer, Vector2.Zero, $"{used}/{node.MaxLinks}", colour, used >= node.MaxLinks, alpha);
        }
        markLayer.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // Each wild flower's name just outside it, away from the core, at screen size (--labels).
    void DrawLabels()
    {
        var font = ThemeDB.FallbackFont;
        float k = GetViewport().GetCanvasTransform().X.Length();
        const int size = 13;
        var core = At(garden.Core);
        foreach (var node in garden.Nodes)
        {
            if (!node.Spec.IsWild) continue;
            var at = At(node);
            var away = (at - core).Normalized();
            var extent = font.GetStringSize(node.Spec.Name, HorizontalAlignment.Left, -1, size);
            // Its middle far enough out that the text clears the part, whichever way it lies.
            var centre = at + away * (Size(node) + (Mathf.Abs(away.X) * extent.X / 2 + Mathf.Abs(away.Y) * extent.Y / 2 + 4) / k);
            markLayer.DrawSetTransform(centre, 0, new Vector2(1 / k, 1 / k));
            var origin = new Vector2(-extent.X / 2, font.GetAscent(size) - extent.Y / 2);
            markLayer.DrawStringOutline(font, origin, node.Spec.Name, HorizontalAlignment.Left, -1, size, 4, new Color(0, 0, 0, 0.8f));
            markLayer.DrawString(font, origin, node.Spec.Name, HorizontalAlignment.Left, -1, size, ColourOf(node.Spec).Lightened(0.3f));
        }
        markLayer.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // The small moments:a handful at a time, and brief. Each on a soft dark edge, like the parts.
    void DrawMoments()
    {
        if (restored.Count > 0) restored.RemoveWhere(n => n.Age >= PopSeconds || !garden.Nodes.Contains(n));
        foreach (var node in garden.Nodes)
        {
            if (node.Age < 0 || node.Age >= PopSeconds || restored.Contains(node)) continue;
            float t = node.Age / PopSeconds;
            var colour = ColourOf(node.Spec).Lightened(0.35f);
            var at = At(node);
            if (node.Spec.IsFruit)
            {
                // A glint: a slim four-pointed sparkle that flares and goes, turning a little.
                float flare = Mathf.Sin(Mathf.Pi * t);
                float reach = node.Spec.Radius * 1.8f * flare;
                if (reach < 0.5f) continue; // too small to see, and a polygon that small can't be drawn
                colour = colour.Lightened(0.5f);
                colour.A = flare;
                float turn = -Mathf.Pi / 2 + t * 0.5f;
                if (!float.IsFinite(at.X) || !float.IsFinite(at.Y)) continue;
                DrawFan(at, Sparkle(at, reach + 1, turn), new Color(0, 0, 0, 0.3f * flare));
                DrawFan(at, Sparkle(at, reach, turn), colour);
            }
            else
            {
                // Quiet: passive growth pops parts out often.
                float r = node.Spec.Radius * (1.1f + 0.8f * EaseOut(t));
                Ring(at, r, 0.5f + 1.5f * (1 - t), colour, 0.6f * (1 - t) * (1 - t));
            }
        }

        // The upgrade ripple: two rings, one after the other, widening slowly from the core.
        var core = garden.Core;
        foreach (var age in ripples)
            for (int i = 0; i < 2; i++)
            {
                float t = (age - i * RippleGap) / RippleSeconds;
                if (t <= 0 || t >= 1) continue;
                float r = core.Spec.Radius * (1.05f + 0.45f * EaseOut(t)); // out to half again the core's size
                Ring(At(core), r, 0.5f + 2f * (1 - t), RippleTint, 0.75f * (1 - t));
            }

        foreach (var (flower, age) in blooms) DrawBloom(flower, age / BloomSeconds);

        // An alert: a thin ring closing in from just outside the part to its edge, fading in, then out as it touches.
        foreach (var (node, tint, age) in inward)
        {
            float t = age / InwardSeconds;
            float edge = node.Spec.Radius * 1.05f;
            float r = edge + (node.Spec.Radius * 0.6f + 6) * (1 - EaseOut(t));
            float alpha = 0.4f * Mathf.SmoothStep(0, 0.3f, t) * (1 - Mathf.SmoothStep(0.6f, 1, t));
            Ring(At(node), r, 0.5f + 1f * t, tint, alpha);
        }
    }

    // What waits on the player, each at its part and in its hue (see Alerts).
    IEnumerable<(PlantNode At, Color Tint)> Waiting()
    {
        if (garden.UpgradeAffordable) yield return (garden.Core, RippleTint);
        if (garden.HubLevelAffordable && garden.Nodes.FirstOrDefault(n => n.IsHub) is { } hub)
            yield return (hub, UiStyle.KindInk(NodeKind.Hub));
        // Wisdom that covers a skill-map node (7d): on the oldest Home (the map opens from a Home's toolbar), in its ink.
        if (garden.Colony.SkillAffordable && garden.Nodes.FirstOrDefault(n => n.Spec.IsHome) is { } home)
            yield return (home, UiStyle.KindInk(NodeKind.Home));
        foreach (var node in garden.Nodes)
            if (node.Choosing) yield return (node, UiStyle.KindInk(NodeKind.Bloomling));
    }

    void FollowAlerts(float dt)
    {
        var now = Waiting().ToList();
        foreach (var gone in nextAlert.Keys.Where(n => !now.Any(w => w.At == n)).ToList()) nextAlert.Remove(gone);
        foreach (var (node, tint) in now)
        {
            float left = nextAlert.GetValueOrDefault(node, 0) - dt; // a part just starting to wait rings at once
            if (left <= 0)
            {
                inward.Add((node, tint, 0));
                left = InwardSeconds + AlertGapSeconds;
            }
            nextAlert[node] = left;
        }
        for (int i = inward.Count - 1; i >= 0; i--)
        {
            inward[i] = (inward[i].At, inward[i].Tint, inward[i].Age + dt);
            if (inward[i].Age >= InwardSeconds ||!garden.Nodes.Contains(inward[i].At)) inward.RemoveAt(i);
        }
    }

    // A Bloomling blooming into its wild flower, the garden's biggest moment: a bright flash that swells and fades, twelve
    // long rays turning out from it, and three rings in the flower's hue, one after another, widening to six times its
    // size.
    void DrawBloom(PlantNode flower, float t)
    {
        var at = At(flower);
        float r = flower.Spec.Radius;
        var hue = ColourOf(flower.Spec).Lightened(0.35f);
        float fade = 1 - t;

        float flash = Mathf.Clamp(1 - t * 3, 0, 1); // the first third
        if (flash > 0)
        {
            markLayer.DrawCircle(at, r * (1.2f + 1.8f * EaseOut(t * 3)), hue.Lightened(0.6f) with { A = 0.55f * flash * flash });
            markLayer.DrawCircle(at, r * (0.9f + 0.6f * EaseOut(t * 3)), new Color(1, 1, 1, 0.8f * flash));
        }

        float reach = r * (1.5f + 3.5f * EaseOut(t));
        float turn = t * 0.8f;
        for (int i = 0; i < 12; i++)
        {
            var dir = Vector2.FromAngle(turn + i * Mathf.Tau / 12);
            float length = reach * (i % 2 == 0 ? 1 : 0.6f);
            var from = at + dir * r * (0.8f + t);
            var to = at + dir * length;
            markLayer.DrawLine(from, to, new Color(0, 0, 0, 0.3f * fade), 3.5f, true);
            markLayer.DrawLine(from, to, hue.Lightened(0.4f) with { A = fade * fade }, 1.6f, true);
        }

        for (int i = 0; i < 3; i++)
        {
            float u = (t - i * 0.12f) / 0.76f;
            if (u <= 0 || u >= 1) continue;
            Ring(at, r * (1.2f + 4.8f * EaseOut(u)), 0.5f + 2.5f * (1 - u), hue, 0.85f * (1 - u));
        }
    }

    void Ring(Vector2 at, float radius, float width, Color colour, float alpha)
    {
        colour.A = alpha;
        markLayer.DrawArc(at, radius, 0, Mathf.Tau, 48, new Color(0, 0, 0, 0.35f * alpha), width + 2, true);
        markLayer.DrawArc(at, radius, 0, Mathf.Tau, 48, colour, width, true);
    }

    // Four long thin points about a centre.
    // A star shape drawn as triangles from its centre, so Godot needn't triangulate it (DrawColoredPolygon's
    // triangulation failed now and then on a glint: "Invalid polygon data").
    void DrawFan(Vector2 centre, Vector2[] rim, Color colour)
    {
        var colours = new[] { colour, colour, colour };
        for (int i = 0; i < rim.Length; i++)
            markLayer.DrawPrimitive([centre, rim[i], rim[(i + 1) % rim.Length]], colours, []);
    }

    static Vector2[] Sparkle(Vector2 at, float reach, float turn)
    {
        var points = new Vector2[8];
        for (int i = 0; i < 8; i++)
            points[i] = at + Vector2.FromAngle(turn + i * Mathf.Pi / 4) * (i % 2 == 0 ? reach : reach * 0.2f);
        return points;
    }

    static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

    void DrawMotes()
    {
        moteDots.Begin();
        if (Ghosted)
        {
            moteDots.Draw(moteLayer, Textures.Shape(Shape.Circle)); // (none while a special view is on)
            return;
        }
        // A blob is a small dot of its colour (a gene blob purple, a growth blob orange), as in the original a fixed
        // size, under the parts, so it slips along the stems and in and out of them. The part a growth blob completes
        // stays hidden until it arrives (see GrowIn).
        foreach (var mote in garden.Motes)
        {
            if (mote.Delay > 0) continue; // an Amplifier's second blob, waiting for the first to reach it
            var p = At(mote.From).Lerp(At(mote.To), mote.T);
            moteDots.AddRound(p, Textures.ShapeDiameter(MoteRadius), Rgb(mote.Rgb).Lightened(0.4f));
        }
        moteDots.Draw(moteLayer, Textures.Shape(Shape.Circle));
    }

    // ==== HELPERS ==== \\

    // Parts swell in over their first second and a half, overshooting a little like a bud opening. A part whose
    // completing blob is still on its way has an Age below zero, and isn't drawn (nor its stalk) until then.
    const float GrowInSeconds = 1.5f;

    static float GrowIn(PlantNode node)
    {
        if (node.Age >= GrowInSeconds) return 1; // grown: almost every part, almost always
        float t = Mathf.Clamp(node.Age / GrowInSeconds, 0, 1);
        const float c1 = 1.70158f, c3 = c1 + 1;
        return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
    }

    public static Vector2[] UnitPolygon(Shape shape)
    {
        int sides = shape switch
        {
            Shape.Triangle => 3,
            Shape.Square => 4,
            Shape.Pentagon => 5,
            Shape.Hexagon => 6,
            _ => 24,
        };
        var points = new Vector2[sides];
        for (int i = 0; i < sides; i++) points[i] = Vector2.FromAngle(Mathf.Tau * i / sides);
        return points;
    }

    // The TS game's colorLuminance: scale the colour's channels, keep its alpha.
    static Color Shade(Color c, float lum) => new(Mathf.Min(1, c.R * lum), Mathf.Min(1, c.G * lum), Mathf.Min(1, c.B * lum), c.A);

    public static Color Rgb(uint rgb) => new((rgb << 8) | 0xFF);

    // A part as the garden draws it at full power, for a picture of it outside the garden (the tutorial's core): its
    // faint halo, then its dark edge, outline and fill.
    public static void DrawPicture(CanvasItem on, Vector2 c, NodeSpec spec, float radius)
    {
        var colour = ColourOf(spec);
        float halo = radius * 3.6f;
        on.DrawTextureRect(Textures.Halo, new Rect2(c - new Vector2(halo, halo) / 2, new Vector2(halo, halo)), false,
            colour with { A = 0.15f });
        var texture = Textures.Shape(spec.Shape);
        void Disc(float r, Color tint)
        {
            float d = Textures.ShapeDiameter(r);
            on.DrawTextureRect(texture, new Rect2(c - new Vector2(d, d) / 2, new Vector2(d, d)), false, tint);
        }
        Disc(radius + EdgeWidth, Edge);
        Disc(radius, Shade(colour, OutlineDim + OutlineLit));
        Disc(Mathf.Max(0.1f, radius - OutlineWidth(radius)), Shade(colour, FillDim + FillLit));
    }

    // Each kind of part's colour, worked out once.
    static readonly Color[] kindColours = Enum.GetValues<NodeKind>().Select(k => Rgb(NodeSpecs.All[k].Rgb)).ToArray();

    static Color ColourOf(NodeSpec spec) => kindColours[(int)spec.Kind];

    // While the blob paths view is on (Jeremy, Nov 3) the plant is a faded grey ghost under it: its parts and stems grey
    // at GhostAlpha, no halos, fruit, link counts, motes or flashes, so only the paths' colours stand out. (The power
    // view keeps the plant as it is: its discs read against the parts.)
    bool Ghosted => Heat == HeatView.Blobs;
    const float GhostAlpha = 0.25f;

    // A kind's colour as drawn now: its own, or its grey (by its brightness) under a special view.
    Color Hue(NodeSpec spec)
    {
        var colour = ColourOf(spec);
        if (!Ghosted) return colour;
        float grey = colour.R * 0.3f + colour.G * 0.59f + colour.B * 0.11f;
        return new Color(grey, grey, grey, colour.A);
    }

    public static Vector2 V(Num.Vector2 v) => new(v.X, v.Y);
}

// One instanced draw call: a textured unit quad per instance, each with its own centre, size, turn and colour (and,
// for an atlas, which of its cells: see Textures.Atlas). Filled each frame with Begin/Add, then sent to the GPU in one
// go with Draw.
public sealed class Batch
{
    readonly int floats; // per instance: a 2D transform (8) and a colour (4), and with cells a custom vec4 (4)

    static readonly ArrayMesh Quad = MakeQuad();

    readonly MultiMesh multiMesh;
    float[] buffer;
    float[] sent = [];
    int count;

    public Batch(bool cells = false)
    {
        floats = cells ? 16 : 12;
        multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
            UseColors = true,
            UseCustomData = cells,
            Mesh = Quad,
        };
        buffer = new float[floats * 64];
    }

    public int Count => count;

    public void Begin() => count = 0;

    // A quad centred here, its unit square mapped onto the two axes (the quad's width along x, height along y); in an
    // atlas batch, showing this cell.
    public void AddAxes(Vector2 centre, Vector2 x, Vector2 y, Color colour, Vector2 cell = default)
    {
        if ((count + 1) * floats > buffer.Length) Array.Resize(ref buffer, buffer.Length * 2);
        int i = count++ * floats;
        buffer[i] = x.X; buffer[i + 1] = y.X; buffer[i + 2] = 0; buffer[i + 3] = centre.X;
        buffer[i + 4] = x.Y; buffer[i + 5] = y.Y; buffer[i + 6] = 0; buffer[i + 7] = centre.Y;
        buffer[i + 8] = colour.R; buffer[i + 9] = colour.G; buffer[i + 10] = colour.B; buffer[i + 11] = colour.A;
        if (floats < 16) return;
        buffer[i + 12] = cell.X; buffer[i + 13] = cell.Y; buffer[i + 14] = 0; buffer[i + 15] = 0;
    }

    // A square this wide, turned by the angle whose cosine and sine these are.
    public void AddTurned(Vector2 centre, float diameter, float cos, float sin, Color colour, Vector2 cell = default) =>
        AddAxes(centre, new Vector2(cos, sin) * diameter, new Vector2(-sin, cos) * diameter, colour, cell);

    // A square this wide, unturned (for round things).
    public void AddRound(Vector2 centre, float diameter, Color colour) =>
        AddAxes(centre, new Vector2(diameter, 0), new Vector2(0, diameter), colour);

    public void Draw(CanvasItem onto, Texture2D texture)
    {
        if (count == 0) return;
        if (sent.Length != count * floats)
        {
            sent = new float[count * floats];
            multiMesh.InstanceCount = count;
        }
        Array.Copy(buffer, sent, sent.Length);
        multiMesh.Buffer = sent;
        onto.DrawMultimesh(multiMesh, texture);
    }

    static ArrayMesh MakeQuad()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };
        arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}

// The textures the batches draw: a soft halo, and each part shape as smooth white coverage (supersampled, with
// mipmaps so small parts stay smooth too), tinted per part by the instance colour.
public static class Textures
{
    const int ShapeSize = 128;
    const int Supersample = 4;
    const float ShapeFill = 0.94f; // the shape's radius in the texture, leaving room for its soft edge

    public static readonly Texture2D Halo = MakeHalo();

    // Build mode's backdrop: solid most of the way out, then fading softly to nothing at the rim.
    public static readonly Texture2D Disc = MakeDisc();

    static Texture2D MakeDisc()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(1, 1, 1, 1));
        gradient.SetColor(1, new Color(1, 1, 1, 0));
        gradient.AddPoint(0.8f, new Color(1, 1, 1, 1));
        return new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
            Width = 256,
            Height = 256,
        };
    }
    static readonly Dictionary<Shape, Texture2D> shapes = new();

    // A stem: solid across the middle LineCore of its height, fading out to the edges for a soft, antialiased look.
    // Stretched along the stem; the quad is drawn the stem's width / LineCore tall so the solid part is the width.
    public const float LineCore = 0.7f;
    public static readonly Texture2D Line = MakeLine(1);

    // The same, narrowing along its length (x) from its full width at the start to TaperEnd of it at the end.
    public const float TaperEnd = GardenView.StemEndWidth / GardenView.StemWidth;
    public static readonly Texture2D Taper = MakeLine(TaperEnd);

    static Texture2D MakeLine(float end)
    {
        const int height = 32;
        int width = end < 1 ? 64 : 4;
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (int x = 0; x < width; x++)
        {
            float scale = Mathf.Lerp(1, end, (x + 0.5f) / width);
            for (int y = 0; y < height; y++)
            {
                float fromMiddle = Mathf.Abs((y + 0.5f) / height - 0.5f) * 2 / scale; // 0 in the middle, 1 at the edges
                float alpha = Mathf.Clamp((1 - fromMiddle) / (1 - LineCore), 0, 1);
                image.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public static Texture2D Shape(Shape shape)
    {
        if (!shapes.TryGetValue(shape, out var texture)) shapes[shape] = texture = MakeShape(shape);
        return texture;
    }

    // ==== PREPARING THE SHAPES ==== \\
    // Working out a shape's coverage is slow (every wild flower shape together took about half a second, on the
    // frame the first Bloomling or wild flower showed: Jeremy's "hiccup when you place a seedling"). So every shape's
    // coverage is worked out once, off the main thread, as the game starts (Prepare), as plain bytes; the textures are
    // made from those bytes when first wanted (fast), and the atlas and its material as soon as they're ready (Warm,
    // each frame until done), before any part needs them.
    static Task<Dictionary<Shape, byte[]>>? coverage;

    public static void Prepare() => coverage ??= Task.Run(() =>
    {
        var all = Enum.GetValues<Shape>();
        var done = new byte[all.Length][];
        Parallel.For(0, all.Length, i => done[i] = Coverage(all[i]));
        return all.Select((shape, i) => (shape, done[i])).ToDictionary(p => p.shape, p => p.Item2);
    });

    // Each frame until done: once the coverage is in, makes the atlas and its material, so the first wild flower,
    // Bloomling or Hub costs nothing extra.
    public static void Warm()
    {
        if (atlas != null || coverage is not { IsCompleted: true }) return;
        _ = Atlas;
        _ = AtlasMaterial;
    }

    // A shape's coverage: one alpha byte per pixel, ShapeSize square (waits for Prepare, or works it out here if it
    // wasn't called).
    static byte[] CoverageOf(Shape shape)
    {
        Prepare();
        return coverage!.Result[shape];
    }

    // Supersampled: how much of each pixel is inside the shape. Plain math, safe off the main thread.
    static byte[] Coverage(Shape shape)
    {
        var corners = GardenView.UnitPolygon(shape);
        Func<Vector2, bool> inside = InAtlas(shape) ? WildShape(shape) : p => Inside(shape, corners, p);
        var alpha = new byte[ShapeSize * ShapeSize];
        for (int y = 0; y < ShapeSize; y++)
            for (int x = 0; x < ShapeSize; x++)
            {
                int count = 0;
                for (int sy = 0; sy < Supersample; sy++)
                    for (int sx = 0; sx < Supersample; sx++)
                    {
                        var p = new Vector2(x + (sx + 0.5f) / Supersample, y + (sy + 0.5f) / Supersample) / ShapeSize * 2 - Vector2.One;
                        if (inside(p / ShapeFill)) count++;
                    }
                alpha[y * ShapeSize + x] = (byte)Math.Round(255f * count / (Supersample * Supersample));
            }
        return alpha;
    }

    // White pixels with these alphas, as a texture with mipmaps.
    static Texture2D WhiteTexture(int width, int height, byte[] rgba)
    {
        var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // The quad size that draws a shape at this radius.
    public static float ShapeDiameter(float radius) => radius * 2 / ShapeFill;

    // ==== THE WILD FLOWERS' ATLAS ==== \\
    // The wild flowers' shapes (Shape.Plus on) share one texture, a grid of cells, so all of them draw in one
    // batch per layer (a draw call each for the parts and the buds, however many kinds are out) instead of one per
    // shape: each instance names its cell (the MultiMesh's custom data), and AtlasMaterial's shader moves the quad's
    // UVs onto it. Each shape fills the middle of its cell as a lone shape fills its texture (so ShapeDiameter holds),
    // with a clear gutter round it, so the smaller mipmaps don't bleed one cell into the next. Made the first time a
    // wild flower shows.
    const int AtlasColumns = 4, AtlasGutter = 16;
    const int AtlasCell = ShapeSize + 2 * AtlasGutter;
    static readonly int AtlasRows = (AtlasShapes + AtlasColumns - 1) / AtlasColumns;
    static int AtlasShapes => Enum.GetValues<Shape>().Length - (int)SpaceGarden.Core.Shape.Plus;

    public static bool InAtlas(Shape shape) => shape >= SpaceGarden.Core.Shape.Plus;

    // A shape's cell, as the shader takes it (column, row).
    public static Vector2 CellOf(Shape shape)
    {
        int i = shape - SpaceGarden.Core.Shape.Plus;
        return new Vector2(i % AtlasColumns, i / AtlasColumns);
    }

    static Texture2D? atlas;
    public static Texture2D Atlas => atlas ??= MakeAtlas();

    static ShaderMaterial? atlasMaterial;
    public static ShaderMaterial AtlasMaterial => atlasMaterial ??= MakeAtlasMaterial();

    static ShaderMaterial MakeAtlasMaterial()
    {
        var shader = new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec2 cells;   // columns, rows
                uniform float inset;  // the gutter, as a share of a cell
                void vertex() {
                    UV = (INSTANCE_CUSTOM.xy + vec2(inset) + UV * (1.0 - 2.0 * inset)) / cells;
                }
                """,
        };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("cells", new Vector2(AtlasColumns, AtlasRows));
        material.SetShaderParameter("inset", AtlasGutter / (float)AtlasCell);
        return material;
    }

    static Texture2D MakeAtlas()
    {
        int width = AtlasColumns * AtlasCell, height = AtlasRows * AtlasCell;
        var rgba = new byte[width * height * 4];
        for (int i = 0; i < rgba.Length; i += 4) rgba[i] = rgba[i + 1] = rgba[i + 2] = 255; // white, clear
        for (var shape = SpaceGarden.Core.Shape.Plus; (int)shape < Enum.GetValues<Shape>().Length; shape++)
        {
            var cell = CellOf(shape);
            int left = (int)cell.X * AtlasCell + AtlasGutter, top = (int)cell.Y * AtlasCell + AtlasGutter;
            var alpha = CoverageOf(shape);
            for (int y = 0; y < ShapeSize; y++)
                for (int x = 0; x < ShapeSize; x++)
                    rgba[((top + y) * width + left + x) * 4 + 3] = alpha[y * ShapeSize + x];
        }
        return WhiteTexture(width, height, rgba);
    }

    // The wild flowers' shapes, each radially symmetric within the unit circle, as a test of whether a point is inside.
    // Each echoes its base where it can (DESIGN.md, Wild flowers): the stem's circle, the generator's pentagon, the
    // grove's square, the lab's hexagon. First passes, for Jeremy to review.
    static Func<Vector2, bool> WildShape(Shape shape)
    {
        // Polar helpers: the radius, the angle, and a lobe profile running 0-1 with n lobes round the circle.
        static float R(Vector2 p) => p.Length();
        static float A(Vector2 p) => Mathf.Atan2(p.Y, p.X);
        static float Lobes(float angle, int n) => 0.5f + 0.5f * Mathf.Cos(n * angle);
        // (Polygons worked out once, not per sample.)
        var star5 = Star(5, 1, 0.45f);
        var (pentA, pentB, heart) = (Star(5, 1, 1, 0), Star(5, 1, 1, Mathf.Pi / 5), Star(5, 0.55f, 0.55f, Mathf.Pi / 5));
        var (squareA, squareB) = (Star(4, 1, 1, 0), Star(4, 1, 1, Mathf.Pi / 4));
        var (triangleA, triangleB) = (Star(3, 1, 1, 0), Star(3, 1, 1, Mathf.Pi / 3));
        var burst = Star(8, 1, 0.7f);
        var sparkle = Star(4, 1, 0.3f, -Mathf.Pi / 2);
        var cluster = Star(5, 0.66f, 0.66f, -Mathf.Pi / 2);
        // The Hub's scallops: a circle through two neighbouring corners whose rim dips to scallopDepth mid-edge.
        const float scallopDepth = 0.9f; // (Jeremy, Nov 3: shallower, was 0.8)
        float halfEdge = Mathf.Pi / 12;
        float scallopCentre = (1 - scallopDepth * scallopDepth) / (2 * (Mathf.Cos(halfEdge) - scallopDepth));
        float scallopRadius = scallopCentre - scallopDepth;
        return shape switch
        {
            // Amplifier: a white plus (Jeremy, Oct 30).
            SpaceGarden.Core.Shape.Plus => p => (Mathf.Abs(p.X) <= 0.32f && Mathf.Abs(p.Y) <= 0.95f) || (Mathf.Abs(p.Y) <= 0.32f && Mathf.Abs(p.X) <= 0.95f),
            // Resistor: a white minus.
            SpaceGarden.Core.Shape.Minus => p => Mathf.Abs(p.Y) <= 0.34f && Mathf.Abs(p.X) <= 0.95f,
            // Tendril: a Big Stem's lobed disc with three bumps.
            SpaceGarden.Core.Shape.Trefoil => p => R(p) <= 0.6f + 0.4f * Mathf.Abs(Mathf.Cos(1.5f * A(p))),
            // Big Stem: a stem's disc with four round lobes, for its four links.
            SpaceGarden.Core.Shape.Quatrefoil => p => R(p) <= 0.62f + 0.38f * Mathf.Abs(Mathf.Cos(2 * A(p))),
            // Pulsar: a five-pointed star (the generator's pentagon, sharpened).
            SpaceGarden.Core.Shape.Star5 => p => InPolygon(star5, p),
            // Twin Star: two pentagons, one turned on the other.
            SpaceGarden.Core.Shape.Star10 => p => InPolygon(pentA, p) || InPolygon(pentB, p),
            // Ember: five flame-tipped petals round a pentagon's heart.
            SpaceGarden.Core.Shape.Flame => p => R(p) <= 0.42f + 0.58f * Mathf.Pow(Lobes(A(p), 5), 3) || InPolygon(heart, p),
            // Orchard: two squares, one turned on the other, a sawn eight-pointed star.
            SpaceGarden.Core.Shape.Star8 => p => InPolygon(squareA, p) || InPolygon(squareB, p),
            // Seed Pod: a plain oval pod.
            SpaceGarden.Core.Shape.Oval => p => p.X * p.X + p.Y * p.Y / (0.62f * 0.62f) <= 1,
            // Wild Lab: a six-pointed star (the lab's hexagon, two triangles).
            SpaceGarden.Core.Shape.Star6 => p => InPolygon(triangleA, p) || InPolygon(triangleB, p),
            // Lichen: a hexagon gone soft, six round scallops.
            SpaceGarden.Core.Shape.Lobes6 => p => R(p) <= 0.78f + 0.22f * Mathf.Abs(Mathf.Cos(3 * A(p))),
            // Buffer (and its glow fruit): a solid eight-pointed burst.
            SpaceGarden.Core.Shape.Burst8 => p => InPolygon(burst, p),
            // Comet Bloom: a disc with six square teeth (once the Resistor's; Jeremy liked it).
            SpaceGarden.Core.Shape.Gear => p => R(p) <= 0.72f || (R(p) <= 1 && Mathf.Cos(6 * A(p)) > -0.1f),
            // Moonflower: six petals, open round a small heart.
            SpaceGarden.Core.Shape.Rose => p => R(p) <= Mathf.Abs(Mathf.Cos(3 * A(p))) || R(p) <= 0.3f,
            // Nebula Bloom: three arms curling round a heart (once the Tendril's).
            SpaceGarden.Core.Shape.Swirl => p => R(p) <= 0.3f + 0.7f * Mathf.Pow(Lobes(A(p) + 2.4f * R(p), 3), 2),
            // Bloomling (5c, first pass): a round seed with two pointed leaves opening from it.
            SpaceGarden.Core.Shape.Sprout => p => R(p) <= 0.5f || R(p) <= 0.35f + 0.65f * Mathf.Pow(Lobes(A(p), 2), 6),
            // Hub (Jeremy, Nov 3): an inward-scalloped dodecagon, twelve points joined by arcs curving in (each the rim
            // of a circle outside the edge, through its two corners, dipping to scallopDepth of the radius mid-edge).
            SpaceGarden.Core.Shape.Wheel => p =>
            {
                if (R(p) > 1) return false;
                const float edge = Mathf.Tau / 12;
                float mid = (Mathf.Floor(A(p) / edge) + 0.5f) * edge; // the middle of the edge this point faces
                return p.DistanceTo(Vector2.FromAngle(mid) * scallopCentre) >= scallopRadius;
            },
            // Shrine (7g, Jeremy, Dec 10): a four-pointed sparkle.
            SpaceGarden.Core.Shape.Sparkle => p => InPolygon(sparkle, p),
            // Wild Home (7g): the Home's circle ringed by five round lobes, a berry cluster.
            SpaceGarden.Core.Shape.Cluster => p => R(p) <= 0.62f || cluster.Any(c => p.DistanceTo(c) <= 0.32f),
            // The Shaman's body: a teardrop, its point up (y down): a disc and the cone from the tip that touches it
            // (Jeremy, playtest 3, Dec 15: the bishop's mitre and knob didn't read at a crawler's size).
            SpaceGarden.Core.Shape.Bishop => p =>
            {
                const float cy = 0.3f, r = 0.68f, tip = -0.98f;
                if (p.DistanceTo(new Vector2(0, cy)) <= r) return true;
                float d = cy - tip, sin = r / d, cos = Mathf.Sqrt(1 - sin * sin);
                float touch = tip + d * cos * cos; // where the cone meets the disc
                return p.Y >= tip && p.Y <= touch && Mathf.Abs(p.X) <= (p.Y - tip) * sin / cos;
            },
            // The Elite's body: a plain rounded square (Jeremy, playtest 3, Dec 15: "more
            // simple, just a rounded rect"; first a rook with merlons).
            SpaceGarden.Core.Shape.Rook => p =>
            {
                const float halfW = 0.85f, halfH = 0.85f, corner = 0.5f; // (Dec 15: square, "slightly larger"; "more rounded", was 0.32; first 0.72 × 0.9)
                var q = new Vector2(Mathf.Max(Mathf.Abs(p.X) - (halfW - corner), 0), Mathf.Max(Mathf.Abs(p.Y) - (halfH - corner), 0));
                return Mathf.Abs(p.X) <= halfW && Mathf.Abs(p.Y) <= halfH && q.Length() <= corner;
            },
            _ => p => R(p) <= 1,
        };
    }

    // The corners of a star with n points (outer radius) and n dents (inner radius) between them, turned by turn; with
    // inner as outer it's a regular n-gon. Starting from the x axis, as UnitPolygon does.
    static Vector2[] Star(int n, float outer, float inner, float turn = 0)
    {
        if (Mathf.IsEqualApprox(outer, inner))
            return Enumerable.Range(0, n).Select(i => Vector2.FromAngle(turn + Mathf.Tau * i / n) * outer).ToArray();
        return Enumerable.Range(0, 2 * n).Select(i => Vector2.FromAngle(turn + Mathf.Pi * i / n) * (i % 2 == 0 ? outer : inner)).ToArray();
    }

    // Whether a point is inside a polygon, convex or not (counting crossings).
    static bool InPolygon(Vector2[] corners, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
        {
            var (a, b) = (corners[i], corners[j]);
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    // (A wild flower's shape too, on its own: the toolbar's and the evolution menu's icons draw them.)
    static Texture2D MakeShape(Shape shape)
    {
        var alpha = CoverageOf(shape);
        var rgba = new byte[alpha.Length * 4];
        for (int i = 0; i < alpha.Length; i++)
        {
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 255;
            rgba[i * 4 + 3] = alpha[i];
        }
        return WhiteTexture(ShapeSize, ShapeSize, rgba);
    }

    static bool Inside(Shape shape, Vector2[] corners, Vector2 p)
    {
        if (shape == SpaceGarden.Core.Shape.Circle) return p.LengthSquared() <= 1;
        for (int i = 0; i < corners.Length; i++)
        {
            var a = corners[i];
            var b = corners[(i + 1) % corners.Length];
            if ((b - a).Cross(p - a) < 0) return false;
        }
        return true;
    }

    static Texture2D MakeHalo()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(1, 1, 1, 1));
        gradient.SetColor(1, new Color(1, 1, 1, 0));
        gradient.AddPoint(0.35f, new Color(1, 1, 1, 0.35f));
        return new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
            Width = 64,
            Height = 64,
        };
    }
}

using Godot;

namespace SpaceGarden;

// The crawlers on screen (step 7c; DESIGN.md, Crawlers > Display), after the old game's CrawlerView: a small round
// body, tinted over 500 ms to the colour of what it's doing (CommandLook), walking the stems and looping about the
// parts, a grabbed fruit pulled along behind it (the old fruitSpeed, 0.95 a tick; Research and Power, 7d, carry theirs
// across the plant) and shrinking as it's eaten or delivered. A dying
// crawler darkens and fades over a second. While the Crawlers view is on each has the old soft yellow halo; the one
// hovered in the list or under the pointer, and the selected one, are ringed.
//
// The rules run in the economy's steps (0.375 s), so the bodies are drawn a step behind: the colony tells the view
// each time a pose changes within a step (Colony.Moved, with its exact time), and the view eases between those
// keyframes, along a link as it walks, out and back on an idle loop, still while it stands. Positions come from the
// parts' own (blended) positions each frame, so the crawlers ride the plant as it sways and grows.
//
// It's one layer of instanced batches like the rest (see Batch): halos, bodies and carried fruit, a draw call each.
public partial class GardenView
{
    // The old sprite: a circle of radius 4 (5 for the Elite); the halo a circle of radius 10, 25% yellow. At a small
    // Size a body never shrinks under MinBodyPixels of radius on the screen, so it still reads at widget size.
    const float BodyRadius = 4, HaloRadius = 10, MinBodyPixels = 3.5f;
    float bodyRadius = BodyRadius; // this frame's (garden units)
    const float BlessPulsesPerSecond = 0.9f;
    static readonly Color HaloTint = new(1, 1, 0, 0.25f); // (half as strong: Jeremy, playtest 3, Dec 13, "more subtle"; was 0.5)
    const float TintSeconds = 0.5f, DieSeconds = 1, DropSeconds = 1;
    // The old fruitSpeed: each tick (1/60 s) a carried fruit keeps this share of its distance from the crawler.
    const float FruitSpeed = 0.95f;
    // A newborn starts orange, as the old sprite did, and tints to its first command.
    public static readonly Color BornTint = Rgb(0xE07000); // (also the Codex's crawler cards)

    // Crawlers: the view switched on (halos). Hovered and Selected: ringed.
    public bool CrawlerHalos => Heat == HeatView.Crawlers;
    public Crawler? HoveredCrawler, SelectedCrawler;

    readonly Node2D crawlerLayer = new();
    readonly Batch crawlerHalos = new(), crawlerBodies = new();
    // The Shaman's bishop and the Elite's rook (Jeremy, playtest 3, Dec 13), each with its glints after it; drawn after
    // the round bodies, the Shamans last, so a Shaman performing Execute stays over its victim.
    readonly Batch rookBodies = new(), rookGlints = new(), bishopBodies = new(), bishopGlints = new();
    readonly Dictionary<Shape, Batch> carried = new();
    readonly Dictionary<Crawler, Body> bodies = new();
    readonly List<Body> dying = new();
    System.Numerics.Vector2 movedSeen; // garden.Moved as last followed
    readonly List<Loose> loose = new(); // fruit let go: dropped (fading) or eaten (gone already)
    double crawlerNow; // the colony time drawn now (a step behind its clock)
    float ringAlpha;
    // A crawler tapped in the Crawlers list: rings go out from it for PulseSeconds (Jeremy, playtest 3, Dec 13).
    Crawler? pulsed;
    double pulseStart;
    const float PulseSeconds = 1.2f;

    public void PulseCrawler(Crawler crawler)
    {
        pulsed = crawler;
        pulseStart = Time.GetTicksMsec() / 1000.0;
    }

    // A pose as the rules left it at a moment: where it stood (or how far along which link), the phase it was in and
    // how far through, what it was doing and carrying.
    struct Key
    {
        public double T;
        public PlantNode At;
        public PlantNode? Next;
        public float Progress;
        public PhaseKind? Kind;
        public double Elapsed, Seconds;
        public float Reach, Angle;
        public bool Spiral;
        public CommandKind Command;
        public PlantNode? Carrying;
        public bool UsesUp;
    }

    sealed class Body
    {
        public required Crawler Crawler;
        public readonly List<Key> Keys = new();
        public Vector2 At;
        public bool Placed;
        public Color Tint = BornTint, From = BornTint, To = BornTint;
        public float TintAge = TintSeconds;
        public CommandKind Command;
        public PlantNode? Fruit;
        public Vector2 FruitAt;
        public float FruitScale = 1;
        public float Dead; // seconds since it died
    }

    struct Loose
    {
        public PlantNode Fruit;
        public Vector2 At;
        public float Scale, Age;
    }

    void SetUpCrawlers()
    {
        crawlerLayer.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        crawlerLayer.Draw += DrawCrawlers;
        garden.Colony.Moved = OnCrawlerMoved;
    }

    // The colony's keyframe: kept until the drawing has passed it. A catch-up (coarse steps) keeps none: its walks jump
    // whole, and nothing is drawn meanwhile.
    void OnCrawlerMoved(Crawler c, double time)
    {
        if (!bodies.TryGetValue(c, out var body)) bodies[c] = body = new Body { Crawler = c, Command = c.Command };
        if (garden.Colony.Coarse)
        {
            body.Keys.Clear();
            return;
        }
        var phase = c.Phase;
        body.Keys.Add(new Key
        {
            T = time, At = c.At, Next = phase?.Kind == PhaseKind.Walk ? c.Next : null, Progress = c.Progress,
            Kind = phase?.Kind, Elapsed = phase == null ? 0 : phase.Seconds - phase.Left, Seconds = phase?.Seconds ?? 0,
            Reach = phase?.Reach ?? 0, Angle = phase?.Angle ?? 0, Spiral = phase?.Spiral ?? false, Command = c.Command, Carrying = c.Carrying,
            UsesUp = phase?.UsesUp ?? false,
        });
        // (Never more than a few steps' worth: the drawing trims them as it passes, but nothing is drawn while hidden.)
        if (body.Keys.Count > 4 && body.Keys[1].T < time - 4 * Tuning.EconomyStepSeconds) body.Keys.RemoveRange(0, body.Keys.Count - 4);
    }

    // Each frame: every body's pose at the drawn time, its tint, its fruit; the dead fading.
    void FollowCrawlers(float dt)
    {
        var colony = garden.Colony;
        crawlerNow = colony.Time + garden.EconomyClock - Tuning.EconomyStepSeconds;
        ringAlpha = Mathf.MoveToward(ringAlpha, HoveredCrawler != null || SelectedCrawler != null ? 1 : 0, dt * 6);
        // The whole garden moved (going Ambient, a size change, brought back on screen): the fruit crawlers drag and the
        // dropped ones move with it, not left behind where the garden was (Jeremy, playtest 3, Dec 12).
        var shift = V(garden.Moved - movedSeen);
        movedSeen = garden.Moved;
        if (shift != Vector2.Zero)
        {
            foreach (var b in bodies.Values) b.FruitAt += shift;
            for (int i = 0; i < loose.Count; i++) { var l = loose[i]; l.At += shift; loose[i] = l; }
        }
        // The dead leave the colony: they fade where they were last drawn.
        foreach (var (crawler, body) in bodies)
            if (crawler.Dead || !colony.Crawlers.Contains(crawler)) dying.Add(body);
        foreach (var body in dying)
        {
            if (!bodies.Remove(body.Crawler)) continue;
            if (!body.Placed) continue;
            if (body.Fruit != null) Let(body, dropped: true);
            body.Dead = 0;
            body.From = body.Tint;
            body.Keys.Clear();
            dyingNow.Add(body);
        }
        dying.Clear();
        foreach (var crawler in colony.Crawlers)
        {
            if (!bodies.TryGetValue(crawler, out var body))
                bodies[crawler] = body = new Body { Crawler = crawler, Command = crawler.Command };
            Follow(body, dt);
        }
        for (int i = dyingNow.Count - 1; i >= 0; i--)
            if ((dyingNow[i].Dead += dt) >= DieSeconds) dyingNow.RemoveAt(i);
        for (int i = loose.Count - 1; i >= 0; i--)
        {
            var l = loose[i];
            l.Age += dt;
            if (l.Age >= DropSeconds || l.Scale <= 0.01f) loose.RemoveAt(i);
            else loose[i] = l;
        }
    }

    readonly List<Body> dyingNow = new();

    void Follow(Body body, float dt)
    {
        var keys = body.Keys;
        var c = body.Crawler;
        Vector2 at;
        CommandKind command;
        PlantNode? carrying;
        float eaten = 0; // how far through eating the fruit it carries (0: not eating)
        if (keys.Count == 0)
        {
            at = At(c.At); // (newborn, or just loaded or caught up: where it stands)
            command = c.Command;
            carrying = c.Carrying;
        }
        else
        {
            // The last keyframe at or before the drawn time (the first, if the drawing hasn't reached it).
            int i = keys.Count - 1;
            while (i > 0 && keys[i].T > crawlerNow) i--;
            if (i > 0) keys.RemoveRange(0, i);
            var k = keys[0];
            double since = Math.Max(0, crawlerNow - k.T);
            command = k.Command;
            carrying = k.Carrying;
            if (k.Kind == PhaseKind.Loop) at = LoopAt(k, Math.Min(k.Seconds, k.Elapsed + since));
            else if (k.Kind == PhaseKind.Walk && k.Next != null && keys.Count > 1)
            {
                var n = keys[1];
                float f = n.T > k.T ? (float)Math.Clamp(since / (n.T - k.T), 0, 1) : 1;
                at = KeyAt(k).Lerp(KeyAt(n), f);
            }
            else at = KeyAt(k);
            // A meal or a delivery (the old deliverFruit: the fruit shrinks to nothing over 500 ms, Back.In).
            if (k.Kind == PhaseKind.Stand && k.UsesUp && k.Carrying != null && k.Seconds > 0)
                eaten = (float)Math.Clamp((k.Elapsed + since) / k.Seconds, 0, 1);
            // Execute (7e): the Shaman hops on its victim as it performs it (the old hop: up and down, twice).
            if (k.Command == CommandKind.Execute && k.Kind == PhaseKind.Stand && k.Seconds > 0)
            {
                float f = (float)Math.Clamp((k.Elapsed + since) / k.Seconds, 0, 1);
                at += new Vector2(0, -6 * Mathf.Abs(Mathf.Sin(f * Mathf.Pi * 2)));
            }
            // Dance: a hop a second on the core for as long as it dances (DESIGN.md, Built in 7d: "hops on it 7 times,
            // a second each"; it had no animation, Jeremy, playtest 3, Dec 14), each to a random spot on the core
            // (Jeremy, Dec 14: "hop to a random location on the core though each time").
            if (k.Command == CommandKind.Dance && k.Kind == PhaseKind.Stand && k.Seconds > 0)
            {
                double t = Math.Clamp(k.Elapsed + since, 0, k.Seconds);
                int last = Math.Max(0, (int)Math.Ceiling(k.Seconds) - 1);
                int hop = Math.Min((int)t, last);
                float f = (float)Math.Clamp(t - hop, 0, 1);
                var from = DanceSpot(c, k.T - k.Elapsed, hop - 1);
                var to = hop == last ? Vector2.Zero : DanceSpot(c, k.T - k.Elapsed, hop); // (the last lands back in the centre, where it walks off from)
                at += from.Lerp(to, f) * k.At.Spec.Radius + new Vector2(0, -6 * Mathf.Sin(f * Mathf.Pi));
            }
        }
        // Frustrated: a small tremble on top of its quick loops (the old jitter), so it reads as upset, not busy.
        // A victim trembles where it waits, and a Shaman casting Bless shakes a little (7e; the old vibrate).
        // (A victim only once its Shaman is within ExecuteTrembleLinks: Jeremy, playtest 3, Dec 14.)
        if (command is CommandKind.Frustrated or CommandKind.Bless
            || command == CommandKind.GetExecuted && garden.Colony.ExecutionerNear(c))
            at += new Vector2((float)GD.RandRange(-0.8, 0.8), (float)GD.RandRange(-0.8, 0.8));
        body.At = at;
        body.Placed = true;

        // The tint follows the command over 500 ms (the old colorTo).
        var target = Rgb(CommandLook.Rgb(command));
        if (target != body.To)
        {
            body.From = body.Tint;
            body.To = target;
            body.TintAge = 0;
        }
        body.TintAge = Mathf.Min(TintSeconds, body.TintAge + dt);
        body.Tint = body.From.Lerp(body.To, body.TintAge / TintSeconds);
        body.Command = command;

        // A fruit grabbed: it's pulled along from where it hung; let go: eaten, or dropped (frustrated) and fading.
        if (carrying != body.Fruit)
        {
            if (body.Fruit != null) Let(body, dropped: command == CommandKind.Frustrated);
            body.Fruit = carrying;
            if (carrying != null)
            {
                body.FruitAt = V(carrying.Position);
                body.FruitScale = 1;
            }
        }
        if (body.Fruit != null)
        {
            body.FruitAt = at + (body.FruitAt - at) * Mathf.Pow(FruitSpeed, dt * Tuning.TicksPerSecond);
            body.FruitScale = eaten > 0 ? 1 - BackIn(eaten) : 1;
        }
    }

    // A fruit let go: dropped, it fades where it is (the old destroyFruit); eaten, it's already gone.
    void Let(Body body, bool dropped)
    {
        if (dropped && body.Fruit != null) loose.Add(new Loose { Fruit = body.Fruit, At = body.FruitAt, Scale = body.FruitScale });
        body.Fruit = null;
    }

    static float BackIn(float t)
    {
        const float s = 1.70158f;
        return t * t * ((s + 1) * t - s);
    }

    // Where a dancer's nth hop lands, as a share of the core's radius: a random spot within DanceSpread of its centre,
    // the same every frame for that crawler, dance (by its start time) and hop. Before the first hop, the centre.
    const float DanceSpread = 0.6f;

    static Vector2 DanceSpot(Crawler c, double start, int hop)
    {
        if (hop < 0) return Vector2.Zero;
        var rng = new Random(HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(c), start, hop));
        return Vector2.FromAngle((float)(rng.NextDouble() * Math.Tau)) * DanceSpread * Mathf.Sqrt((float)rng.NextDouble());
    }

    // Where a keyframe's pose is now (the parts have moved since): on its part, part way along its link, or out on a loop.
    Vector2 KeyAt(in Key k)
    {
        if (k.Kind == PhaseKind.Walk && k.Next != null) return At(k.At).Lerp(At(k.Next), k.Progress);
        if (k.Kind == PhaseKind.Loop) return LoopAt(k, k.Elapsed);
        return At(k.At);
    }

    // An idle loop (the old updateIdle): straight out from the part's centre to Reach of its radius, at its heading, and
    // back, at an even pace.
    Vector2 LoopAt(in Key k, double elapsed)
    {
        float u = k.Seconds > 0 ? (float)(elapsed / k.Seconds) : 1;
        float out_ = k.Reach * (1 - Mathf.Abs(2 * u - 1));
        // A spiral (Tend's): the same out and back, turning once round the part at an even rate as it goes.
        float angle = k.Spiral ? k.Angle + Mathf.Tau * u : k.Angle;
        return At(k.At) + Vector2.FromAngle(angle) * out_ * k.At.Spec.Radius;
    }

    void DrawCrawlers()
    {
        bodyRadius = Mathf.Max(BodyRadius, MinBodyPixels / Mathf.Max(0.01f, GetViewport().GetCanvasTransform().X.Length()));
        crawlerHalos.Begin();
        crawlerBodies.Begin();
        rookBodies.Begin();
        rookGlints.Begin();
        bishopBodies.Begin();
        bishopGlints.Begin();
        foreach (var batch in carried.Values) batch.Begin();
        float alpha = Ghosted ? GhostAlpha : 1;
        foreach (var l in loose)
            AddCarried(l.Fruit, l.At, l.Scale, alpha * (1 - BackIn(Mathf.Clamp(l.Age / DropSeconds, 0, 1))));
        // A Shaman performing Execute is drawn last, over its victim (alive or dying) and everyone else (Jeremy,
        // playtest 3, Dec 14: "the shaman should always be on a higher z-layer than the target").
        foreach (var body in bodies.Values)
            if (body.Command != CommandKind.Execute) AddLiving(body, alpha);
        foreach (var body in dyingNow)
        {
            // (The old animateDie: to black, and out, over a second.)
            float t = Mathf.Clamp(body.Dead / DieSeconds, 0, 1);
            AddBody(body.At, body.From.Lerp(Colors.Black, t), alpha * (1 - t), body.Crawler.Type.Kind);
        }
        foreach (var body in bodies.Values)
            if (body.Command == CommandKind.Execute) AddLiving(body, alpha);
        crawlerHalos.Draw(crawlerLayer, Textures.Disc);
        foreach (var (shape, batch) in carried) batch.Draw(crawlerLayer, Textures.Shape(shape));
        crawlerBodies.Draw(crawlerLayer, Textures.Shape(Shape.Circle));
        rookBodies.Draw(crawlerLayer, Textures.Shape(Shape.Rook));
        rookGlints.Draw(crawlerLayer, Textures.Shape(Shape.Circle));
        bishopBodies.Draw(crawlerLayer, Textures.Shape(Shape.Bishop));
        bishopGlints.Draw(crawlerLayer, Textures.Shape(Shape.Circle));
        DrawCrawlerRing(HoveredCrawler);
        if (SelectedCrawler != HoveredCrawler) DrawCrawlerRing(SelectedCrawler);
        DrawPulse();
    }

    // Two rings, half a pulse apart, growing from the tapped crawler and fading.
    void DrawPulse()
    {
        if (pulsed == null) return;
        float age = (float)(Time.GetTicksMsec() / 1000.0 - pulseStart);
        if (age > PulseSeconds || !bodies.TryGetValue(pulsed, out var body) || !body.Placed)
        {
            if (age > PulseSeconds) pulsed = null;
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            float t = (age - i * PulseSeconds * 0.3f) / (PulseSeconds * 0.7f);
            if (t < 0 || t > 1) continue;
            float r = bodyRadius + 3 + 26 * t;
            float a = (1 - t) * (1 - t);
            crawlerLayer.DrawArc(body.At, r, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.3f * a), 3.5f, true);
            crawlerLayer.DrawArc(body.At, r, 0, Mathf.Tau, 40, UiStyle.Text with { A = 0.9f * a }, 1.5f, true);
        }
    }

    // A living crawler's halo, blessing pulse, carried fruit and body.
    void AddLiving(Body body, float alpha)
    {
        if (!body.Placed) return;
        if (CrawlerHalos) crawlerHalos.AddRound(body.At, HaloRadius * 2 / 0.9f, HaloTint);
        // Blessed (a Shaman's Bless): a subtle white pulse round it, about once a second, while it lasts
        // (Jeremy, playtest 3, Dec 13).
        if (body.Crawler.Blessed > 0)
        {
            float beat = 0.5f + 0.5f * Mathf.Sin((float)(Time.GetTicksMsec() / 1000.0) * Mathf.Tau * BlessPulsesPerSecond);
            crawlerHalos.AddRound(body.At, bodyRadius * (3f + 1.2f * beat), new Color(1, 1, 1, 0.22f * beat * alpha));
        }
        if (body.Fruit != null) AddCarried(body.Fruit, body.FruitAt, body.FruitScale, alpha);
        AddBody(body.At, body.Tint, alpha, body.Crawler.Type.Kind);
    }

    // A body: its dark edge (so it reads over a light window too), the tinted body, and a small glint, up and to the
    // left, so it reads as a creature rather than another dot of a mote.
    void AddBody(Vector2 at, Color tint, float alpha, CrawlerKind kind)
    {
        // (A Shaman and an Elite a little larger, so their shapes read: Jeremy, playtest 3, Dec 13.)
        float r = kind == CrawlerKind.Crawler ? bodyRadius : bodyRadius + 1.5f;
        var (body, glints) = kind switch
        {
            CrawlerKind.Shaman => (bishopBodies, bishopGlints),
            CrawlerKind.Elite => (rookBodies, rookGlints),
            _ => (crawlerBodies, crawlerBodies),
        };
        body.AddRound(at, Textures.ShapeDiameter(r + EdgeWidth), Edge with { A = Edge.A * alpha });
        body.AddRound(at, Textures.ShapeDiameter(r), tint.Lightened(0.15f) with { A = alpha });
        glints.AddRound(at + new Vector2(-0.35f, kind == CrawlerKind.Crawler ? -0.35f : 0.1f) * r, Textures.ShapeDiameter(r * 0.35f),
            new Color(1, 1, 1, 0.55f * alpha));
    }

    // A carried fruit, drawn as a full one hangs on the plant (its edge, outline and fill), at this share of its size.
    void AddCarried(PlantNode fruit, Vector2 at, float scale, float alpha)
    {
        float size = fruit.Spec.Radius * scale;
        if (size < 0.2f || alpha <= 0) return;
        if (!carried.TryGetValue(fruit.Spec.Shape, out var batch)) carried[fruit.Spec.Shape] = batch = new Batch();
        var colour = ColourOf(fruit.Spec);
        batch.AddRound(at, Textures.ShapeDiameter(size + EdgeWidth), Edge with { A = Edge.A * alpha });
        batch.AddRound(at, Textures.ShapeDiameter(size), Shade(colour, OutlineDim + OutlineLit) with { A = alpha });
        batch.AddRound(at, Textures.ShapeDiameter(Mathf.Max(0.1f, size - OutlineWidth(fruit.Spec.Radius))),
            Shade(colour, FillDim + FillLit) with { A = alpha });
    }

    // The hover and selection ring, as a part's (the text's white on a soft dark edge).
    void DrawCrawlerRing(Crawler? crawler)
    {
        if (crawler == null || ringAlpha <= 0 || !bodies.TryGetValue(crawler, out var body) || !body.Placed) return;
        float r = bodyRadius + 4 + 2 * (1 - ringAlpha);
        crawlerLayer.DrawArc(body.At, r, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.35f * ringAlpha), 3.5f, true);
        crawlerLayer.DrawArc(body.At, r, 0, Mathf.Tau, 32, UiStyle.Text with { A = ringAlpha }, 1.5f, true);
    }

    // The crawler drawn nearest this point (garden units), within its body and this much more, or null.
    public Crawler? CrawlerAt(System.Numerics.Vector2 point, float slop)
    {
        var p = V(point);
        Crawler? best = null;
        float bestDistance = bodyRadius + slop;
        foreach (var body in bodies.Values)
        {
            if (!body.Placed || body.Crawler.Dead) continue;
            float d = body.At.DistanceTo(p);
            if (d > bestDistance) continue;
            bestDistance = d;
            best = body.Crawler;
        }
        return best;
    }

    // Where a crawler is drawn now (garden units), if it is.
    public Vector2? CrawlerPosition(Crawler crawler) =>
        bodies.TryGetValue(crawler, out var body) && body.Placed ? body.At : null;
}

using Godot;

namespace SpaceGarden;

// The one card (DESIGN.md, Information display), after the original game's: a heading in the hue of what it's about,
// then rows of two columns, a dim label on the left and its value on the right (ui-style.md 3.2), an aside to a value
// on a small line of its own under it. It's about the selected part (tapping a part selects it) or the
// whole garden (Info, in the core's menu). The widget sets it down in a spot of its own as it opens and leaves it
// there, so the layout never jumps; its top corner stays put as its lines change. The numbers come from the rules
// (NodeStats, GardenStats), worked out again twice a second; growthSpeed turns the garden's rates into real ones.
public partial class Card : PanelContainer
{
    const double RefreshSeconds = 0.5;

    static readonly Color Ink = UiStyle.Text;
    static readonly Color HighInk = UiStyle.Accent, LowInk = UiStyle.Danger, GeneInk = UiStyle.Gene;
    static readonly Color RoomGreen = UiStyle.Room;
    static readonly Color QuirkInk = UiStyle.TextDim;
    static readonly Color HubInk = UiStyle.KindInk(NodeKind.Hub);

    // The label column, and a note across the card (a quirk, an aside); shared by its rows, as their colour never
    // changes (made again at a new text size).
    LabelSettings LabelLook = null!, NoteLook = null!;
    static float MinWidth => UiStyle.Px(184); // the card's least width (3.2)
    static int ColumnGap => UiStyle.Space4; // the least room between a label and its value
    static int GroupGap => UiStyle.Space2; // between groups of rows

    Label heading = null!;
    VBoxContainer column = null!, body = null!;
    // Each row: [0] the label (or a note across the card), [1] the gap, [2..] the value's pieces.
    readonly List<HBoxContainer> rows = new();
    double refreshTimer;
    Tween? fade;

    // The two special views' switches, under the Garden card's rows (Jeremy, Dec 3: moved from Build mode's bar), and
    // their row; Picked passes on a switch's view (or none).
    ViewSwitches? views;
    Control viewsRow = null!;
    // The crawler card's Execute button (7e), and the garden it flags in (the last one shown).
    Control flagRow = null!;
    Garden? flagGarden;
    public event Action<HeatView>? ViewPicked;

    // The view switched on now; and switched without telling anyone (the widget ends it as the card closes).
    public HeatView View => views?.View ?? HeatView.None;
    public void SetView(HeatView view) => views?.Set(view);

    // The waits counted down live under a minute (Countdown): the next upgrade's, and the Hub's next point's.
    readonly Countdown nextCountdown = new(), hubCountdown = new();

    // What it shows: a part, a crawler (step 7c), or the garden (null) while ShowsGarden, or the motes' paths while
    // ShowsMotes.
    public PlantNode? Part { get; private set; }
    public Crawler? Crawler { get; private set; }
    public bool ShowsGarden { get; private set; }
    public bool ShowsMotes { get; private set; }
    public bool IsOpen => Part != null || Crawler != null || ShowsGarden || ShowsMotes;

    // Headless: no heading (inside a window that has its title: the Mote paths window).
    readonly bool headless;

    public Card(bool headless = false)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        this.headless = headless;
        Visible = false;
        Build();
    }

    bool inline;

    // At a new text size: built again, its lines shown again at once.
    public void Restyle()
    {
        formingFrame.GetParent()?.RemoveChild(formingFrame); // (it lives on a row's label)
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        rows.Clear();
        Build();
        if (inline) Inline();
        Size = Vector2.Zero; // (shrinks to fit)
        refreshTimer = 0;
    }

    void Build()
    {
        LabelLook = UiStyle.FontBody(UiStyle.TextDim);
        NoteLook = UiStyle.FontSmall(UiStyle.TextDim);
        CustomMinimumSize = new Vector2(MinWidth, 0);
        AddThemeStyleboxOverride("panel", UiStyle.Panel());
        column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);
        heading = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            LabelSettings = UiStyle.FontTitle(),
        };
        // The heading, with the buff mark after it while the part is buffed, and the buff's time left beside it.
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", UiStyle.Px(6));
        bool wasBuffed = buffed?.Visible ?? false, wasMoonlit = moonlit?.Visible ?? false, wasCharged = charged?.Visible ?? false;
        buffed = new BuffMark { Visible = wasBuffed };
        moonlit = new BuffMark(NodeKind.Moonflower) { Visible = wasMoonlit, TooltipText = "Moonlit: a Moonflower nearby" };
        top.AddChild(heading);
        top.AddChild(buffed);
        buffTime = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore, Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            LabelSettings = UiStyle.FontSmall(QuirkInk),
        };
        top.AddChild(buffTime);
        // A Wattkeeper's charge (Jeremy, playtest 3: "like the buffer flower"): a Watts and its time left.
        charged = new BuffMark(NodeKind.Watts) { Visible = wasCharged };
        top.AddChild(charged);
        chargeTime = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore, Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            LabelSettings = UiStyle.FontSmall(QuirkInk),
        };
        top.AddChild(chargeTime);
        top.AddChild(moonlit);
        top.Visible = !headless;
        column.AddChild(top);
        column.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, UiStyle.Space1), Visible = !headless });
        body = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("separation", 0);
        column.AddChild(body);
        // The views' switches, a group gap under the rows (as they were, the view switched on).
        views = new ViewSwitches(views?.View ?? HeatView.None);
        views.Picked += view => ViewPicked?.Invoke(view);
        viewsRow = UiStyle.Padded(views, 0, GroupGap, 0, 0);
        viewsRow.Visible = ShowsGarden;
        column.AddChild(viewsRow);
        // A crawler's Execute button (step 7e; called Flag until Jeremy, playtest 3, Dec 14), a group gap under its rows: it asks before it flags, as the flag is
        // final.
        var flag = new ConfirmButton("Execute", "Execute?", "Mark this crawler for the Shaman to execute. It can't be undone.")
        {
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin, // (left-aligned, as the view switches: ui-style.md 3.2)
        };
        flag.Confirmed += () =>
        {
            if (Crawler is { } c && flagGarden?.FlagCrawler(c) == true) refreshTimer = 0;
        };
        flagRow = UiStyle.Padded(flag, 0, GroupGap, 0, 0);
        flagRow.Visible = false;
        column.AddChild(flagRow);
    }

    Label buffTime = null!, chargeTime = null!;
    // A Watts beside the heading while a Wattkeeper's charge runs on the part.
    BuffMark charged = null!;

    // A small glow fruit beside the heading while a buff blob's boost is running on the part (a Buffer's or a glow's).
    BuffMark buffed = null!;
    // And the Moonflower's rose while one nearby boosts this wild flower (Jeremy, Nov 3).
    BuffMark moonlit = null!;

    // Inside the shared info panel (Jeremy, Nov 3: the part's and the garden's cards in one panel): no frame of its
    // own, the panel's is round both.
    public void Inline()
    {
        inline = true;
        int x = UiStyle.Px(12), y = UiStyle.Px(10);
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty
        {
            ContentMarginLeft = x, ContentMarginRight = x, ContentMarginTop = y, ContentMarginBottom = y,
        });
    }

    public void ShowPart(PlantNode node) => Open(node, false);

    public void ShowGarden() => Open(null, true);

    // The Mote paths card (Jeremy, Dec 4): the rows of the Mote paths window (MotePathsWindow) while that view is on.
    public void ShowMotes() => Open(null, false, motes: true);

    // A crawler's card (step 7c: the old tooltip).
    public void ShowCrawler(Crawler crawler) => Open(null, false, crawler: crawler);

    void Open(PlantNode? part, bool garden, bool motes = false, Crawler? crawler = null)
    {
        bool wasOpen = IsOpen;
        Part = part;
        Crawler = crawler;
        ShowsGarden = garden;
        ShowsMotes = motes;
        viewsRow.Visible = garden;
        flagRow.Visible = false;
        refreshTimer = 0;
        if (wasOpen) return;
        Appear(true);
    }

    public void Close()
    {
        if (!IsOpen) return;
        Part = null;
        Crawler = null;
        ShowsGarden = false;
        ShowsMotes = false;
        Appear(false);
    }

    void Appear(bool show)
    {
        fade?.Kill();
        if (show)
        {
            if (!Visible) Modulate = Colors.Transparent;
            Visible = true;
        }
        fade = UiStyle.Fade(this, this, show ? 1 : 0);
        if (!show) fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // A gold frame on the Forming line while it shows: the tutorial's beckon (Wait for the Grove, Wait for the Stem),
    // and while a bud button asks "Tap again to cancel" or "to switch types" (its growth would be lost).
    public bool BeckonForming;
    readonly BeckonFrame formingFrame = new();
    bool formingShown;

    // The frame lives on whichever label shows the Forming line; one never laid on any (the garden's card) is the
    // card's to free, or it leaks at exit.
    public override void _Notification(int what)
    {
        if (what == NotificationPredelete && IsInstanceValid(formingFrame) && formingFrame.GetParent() == null)
            formingFrame.Free();
    }

    public void Update(Garden garden, double growthSpeed, double delta)
    {
        formingFrame.Visible = BeckonForming && formingShown;
        if (!IsOpen || (refreshTimer -= delta) > 0) return;
        refreshTimer = RefreshSeconds;
        int used = 0;
        if (Part is { } node) ShowNode(node, garden, growthSpeed, ref used);
        else if (Crawler is { } crawler) ShowCrawlerLines(crawler, garden, ref used);
        else if (ShowsMotes) ShowMoteLines(MotePaths.Of(garden), growthSpeed, ref used);
        else ShowGardenLines(GardenStats.Of(garden), garden, growthSpeed, ref used);
        for (int i = used; i < rows.Count; i++) rows[i].Visible = false;
    }

    void ShowNode(PlantNode node, Garden garden, double speed, ref int used)
    {
        var spec = node.Spec;
        var stats = NodeStats.Of(node);
        heading.Text = spec.Name;
        buffed.Visible = buffTime.Visible = node.Buff > 0;
        moonlit.Visible = node.Moonlit;
        if (node.Buff > 0) buffTime.Text = $"{UiStyle.Num(Math.Ceiling(node.Buff / speed))}s";
        charged.Visible = chargeTime.Visible = node.Charge > 0;
        if (node.Charge > 0) chargeTime.Text = Eta(node.Charge / speed); // (4 minutes: "4m", then seconds under one)
        heading.LabelSettings.FontColor = UiStyle.KindInk(GardenView.Rgb(spec.Rgb));
        // A wildflower's quirk, under its name: what it trades for its effect.
        if (spec.Wild is { } wild) Note(ref used, wild.Quirk);
        // A seedling's, the same way: how it blooms (Jeremy, Dec 1).
        else if (node.IsSeedling) Note(ref used, "Fill your seedling to max power\nto activate its evolution.");
        Row(ref used, "Power", (Whole(stats.Power), PowerInk(stats.Power, stats.Store)), ($" / {Whole(stats.Store)}", Ink));
        // How fast it can send power on, joined to its Power gen or Drain on one row, the second rate in brackets
        // (ui-style.md 3.2: "Drain (sends) | 1.5/s (36/s)"): on every power maker, and on every part that can have 2
        // or more links (one that passes power along a branch). A Pulsar sends in bursts: the share of its power, when
        // full, on a small line of its own.
        bool sends = spec.BurstShare == 0 && (spec.PowerPerSecond > 0 || stats.Makes > 0 || stats.MaxLinks >= 2);
        string? burst = spec.BurstShare > 0 ? $"sends {spec.BurstShare:0%} of its max power at {spec.BurstFill:0%}" : null;
        bool makes = spec.PowerPerSecond > 0 || stats.Makes > 0; // by kind (or a Lichen making power), so rows stay put
        string? rate = makes ? "Power gen" : spec.PowerPerSecond < 0 ? "Drain" : null;
        double rateValue = makes ? stats.Makes * speed : stats.Upkeep * speed;
        if (rate != null && sends)
            Row(ref used, $"{(makes ? "Gen" : "Drain")} (sends)", $"{PerSecond(rateValue)} ({PerSecond(stats.Sends * speed)})");
        else if (rate != null) Row(ref used, rate, PerSecond(rateValue));
        else if (sends) Row(ref used, "Sends", PerSecond(stats.Sends * speed));
        if (burst != null) Note(ref used, burst);
        if (spec.Sends == BlobKind.Growth) Row(ref used, "Growth", $"{UiStyle.Rate(stats.GrowthBlobsPerHour / 60 * speed)}/min");
        if (spec.Sends == BlobKind.Genes)
        {
            Row(ref used, "Genes", $"{UiStyle.Rate(stats.GenesPerHour / 60 * speed)}/min");
            // How many of its gene motes find the core (and a Hub), from where it stands (Jeremy, Nov 9: the legibility
            // audit's biggest placement lever, made visible). Its odds, as the garden's gene rate counts them.
            var (core, hub) = GardenStats.GeneReaches(garden, node);
            // (Estimates carry a tilde: ui-style.md 2.8.)
            // Coloured as the Mote paths card's share (Jeremy, Dec 4): red at none, orange at 30%, white at 100%.
            // Hidden while it reads 0%, as the Hub's row is (Jeremy, playtest 3).
            if (core >= 0.005) Row(ref used, "Reaching the core", ($"~{core:0%}", ShareInk(core)));
            if (hub >= 0.005) Row(ref used, "Reaching the Hub", $"~{hub:0%}");
        }
        // Links whenever the part can have two or more, whatever it has now: the same rule as Build mode's badges.
        if (stats.MaxLinks >= 2)
            Row(ref used, "Links", (UiStyle.Num(stats.Links), RoomInk(stats.Links, stats.MaxLinks)), (Of(stats.MaxLinks), Ink));
        // A seedling's evolution, once chosen (its Power row is its progress: its store is the evolution's target).
        if (stats.Evolution is { } evolution)
            Row(ref used, "Evolution", (evolution.Name, UiStyle.KindInk(GardenView.Rgb(evolution.Spec.Rgb))));
        // A wildflower that ends itself: how long it has left (an Ember burns out, a Comet Bloom withers).
        // (A Comet Bloom says how long it stays active first.)
        if (Garden.IsActive(node))
        {
            Row(ref used, "Active for", Eta((Garden.ActiveOf(node) - node.Life) / speed));
            Note(ref used, "motes worth double");
        }
        if (spec.LifeSeconds > 0)
            Row(ref used, spec.Kind == NodeKind.Ember ? "Burns out in" : "Withers in",
                Eta(Math.Max(0, Garden.LifeOf(node) - node.Life) / speed));
        // The Hub: its points to spend and the genes its next point still needs (its toolbar's upgrades button opens
        // its panel, which shows the pool; Jeremy, Nov 7: no Pool row here, the card is busy).
        if (node.IsHub)
        {
            Row(ref used, "Hub points", (UiStyle.Num(garden.HubPoints), HubInk));
            Row(ref used, "Next point", $"{UiStyle.Num(Math.Ceiling(garden.NextPointCost - garden.HubPool))} genes");
            // (" (in 25m)" from the Hub's panel, as an aside without its brackets.)
            string when = HubPanel.NextPointIn(garden, speed, hubCountdown).Trim().TrimStart('(').TrimEnd(')');
            if (when != "") Note(ref used, when);
        }
        // On the core: an evolution whose seedling was pruned before it bloomed, which the next one planted takes up.
        if (node == garden.Core && garden.Waiting.FirstOrDefault() is { } waiting)
            Row(ref used, "Next seedling", waiting.Name);
        // (A Home's "Crawlers here" and "Berries (ripe)" rows, from 7c, are gone: Jeremy, playtest 3.)
        if (stats.Forming is { } kind)
        {
            var forming = NodeSpecs.All[kind];
            Row(ref used, "Forming", $"{forming.Name}{(forming.IsFruit ? "" : " bud")} {stats.FormingProgress * 100:0}%");
            // (The frame goes on the value: a frame needs a parent that isn't a container.)
            var label = rows[used - 1].GetChild<Label>(2);
            if (formingFrame.GetParent() != label)
            {
                formingFrame.GetParent()?.RemoveChild(formingFrame);
                label.AddChild(formingFrame);
            }
            formingFrame.Visible = BeckonForming;
            formingShown = true;
        }
        else formingFrame.Visible = formingShown = false;
    }

    void ShowGardenLines(GardenStats stats, Garden garden, double speed, ref int used)
    {
        heading.Text = "Garden";
        buffed.Visible = buffTime.Visible = moonlit.Visible = charged.Visible = chargeTime.Visible = false;
        heading.LabelSettings.FontColor = UiStyle.Accent;
        Row(ref used, "Power", (Whole(stats.PowerHeld), PowerInk(stats.PowerHeld, stats.PowerStore)),
            ($" / {Whole(stats.PowerStore)}", Ink));
        // While seedlings grow: their power against their stores, summed (Jeremy, Oct 31).
        if (stats.Seedlings > 0) Row(ref used, "Seedling", UiStyle.Num(stats.SeedlingPower, stats.SeedlingStore));
        // Now (they follow the fills). Power gen's colour weighs what the garden makes against what it costs.
        // One row, the two rates weighed against each other joined by a colon (ui-style.md 3.2: brackets mark an
        // aside, as on the parts' "sends" rows): the state colour on the power gen alone.
        Row(ref used, "Gen : drain", (PerSecond(stats.Production * speed), GenInk(stats.Production, stats.Upkeep)),
            ($" : {PerSecond(stats.Upkeep * speed)}", Ink));
        // The balance, its rate in brackets as in Expansions (Jeremy, Dec 4): "Genes | 1,840 (+0.9/s)", the genes
        // reaching the core a real second (GardenStats.GenesPerHour). Before any lab, the balance alone.
        var genes = (UiStyle.Num(Math.Floor(stats.GeneBalance)), GeneInk);
        if (stats.Labs > 0) Row(ref used, "Genes", genes, ($" (+{PerSecond(stats.GenesPerHour / 3600 * speed)})", Ink));
        else Row(ref used, "Genes", genes);
        // The cheapest next upgrade, its cost in purple (the whole value green once the balance covers it), and when
        // the balance will (or that it does: waiting in Expansions).
        if (stats.Cheapest is { } next)
        {
            bool affordable = stats.GeneBalance >= next.Cost;
            Row(ref used, "Next", ($"{next.Name}, ", affordable ? RoomGreen : Ink),
                (UiStyle.Num(next.Cost), affordable ? RoomGreen : GeneInk));
            double? wait = nextCountdown.Track(stats.SecondsToNext / speed, Clock);
            string? when = wait is { } eta ? eta <= 0 ? "in Expansions" : $"ETA {Eta(eta)}"
                : stats.Labs == 0 ? "grow a lab" : null;
            if (when != null) Note(ref used, when);
        }
        else Row(ref used, "Next", "every upgrade bought");
        Gap(ref used); // before the caps
        var caps = stats.Capacity;
        Row(ref used, "Stems", (UiStyle.Num(stats.Stems), RoomInk(stats.Stems, caps.Stems)), (Of(caps.Stems), Ink));
        Row(ref used, "Generators", (UiStyle.Num(stats.Generators), RoomInk(stats.Generators, caps.Generators)),
            (Of(caps.Generators), Ink));
        Row(ref used, "Core links", (UiStyle.Num(stats.CoreLinksUsed), RoomInk(stats.CoreLinksUsed, caps.CoreLinks)),
            (Of(caps.CoreLinks), Ink));
        // The wildflower limit, once there is one (step 5d).
        if (caps.WildFlowers > 0)
            Row(ref used, "Wildflowers", (UiStyle.Num(stats.WildFlowers), RoomInk(stats.WildFlowers, caps.WildFlowers)),
                (Of(caps.WildFlowers), Ink));
        Row(ref used, "Groves, labs", $"{UiStyle.Num(stats.Groves)}, {UiStyle.Num(stats.Labs)}");
        // The crawlers alive (step 7c), once there are any or a Home stands.
        int crawlers = garden.Colony.Crawlers.Count;
        if (crawlers > 0 || garden.Nodes.Any(n => n.Spec.IsHome)) Row(ref used, "Crawlers", UiStyle.Num(crawlers));
        // The Crawlers view's switch shows once a crawler lives (and while it's on, to switch it off).
        views?.Offer(HeatView.Crawlers, crawlers > 0 || View == HeatView.Crawlers);
    }

    // A crawler's card (step 7c; DESIGN.md, Crawlers: the old tooltip): its name in its preference's colour, its health
    // as a percentage in the health gradient, its Move (speed × 1000, the old units), its action in its command's
    // colour ("Frustrated by X" with a cause), and "Loves to X" in the preference's colour.
    void ShowCrawlerLines(Crawler crawler, Garden garden, ref int used)
    {
        heading.Text = CrawlerName(crawler.Type.Kind);
        heading.LabelSettings.FontColor = CommandInk(crawler.Preference);
        flagGarden = garden;
        flagRow.Visible = !crawler.Dead && garden.Colony.CanFlag(crawler);
        buffed.Visible = buffTime.Visible = moonlit.Visible = charged.Visible = chargeTime.Visible = false;
        if (crawler.Dead)
        {
            Note(ref used, crawler.Cause switch
            {
                DeathCause.Pruned => "Died with the part it stood on",
                DeathCause.Executed => "Executed by the Shaman",
                _ => "Died",
            });
            return;
        }
        Row(ref used, "Health", (HealthText(crawler.Health), HealthInk(crawler.Health)));
        Row(ref used, "Move", UiStyle.Num(crawler.Move));
        Row(ref used, "Action", (CommandLook.Action(crawler), CommandInk(crawler.Command)));
        Row(ref used, "Loves to", (CommandLook.Name(crawler.Preference), CommandInk(crawler.Preference)));
        // A Shaman's blessing while it lasts (7e), and the flag (in Danger: it will die).
        if (crawler.Blessed > 0)
            Row(ref used, "Blessed", ($"+{crawler.BlessBonus:0%} speed, {UiStyle.Num(Math.Ceiling(crawler.Blessed))}s", CommandInk(CommandKind.Bless)));
        // In a Shrine's reach (7g): all its wisdom, the bonus more.
        if (garden.Colony.InShrineReach(crawler))
            Row(ref used, "Shrine in range", ($"+{garden.ShrineBonus:0%} wisdom", UiStyle.KindInk(NodeKind.Shrine)));
        if (crawler.Flagged) Row(ref used, "Execute", ("marked", UiStyle.Danger)); // (was "Flagged for Execute": Jeremy, playtest 3, Dec 14, just "execute")
    }

    public static string CrawlerName(CrawlerKind kind) => kind.ToString();

    // A command's colour as text (ui-style.md 2.3: the UI uses a hue's ink, never the raw hue).
    public static Color CommandInk(CommandKind kind) => UiStyle.KindInk(GardenView.Rgb(CommandLook.Rgb(kind)));

    // Health as the old tooltip showed it: a whole percentage, rounded down.
    public static string HealthText(double health) => $"{Math.Floor(Math.Max(0, health) * 100):0}%";

    // The old health gradient, red at empty to white at full (here the UI's Danger to Text).
    public static Color HealthInk(double health) => UiStyle.Danger.Lerp(Ink, (float)Math.Clamp(health, 0, 1));

    // The Mote paths card (Jeremy, Dec 4, from the beta: what the garden makes against what gets where it's used): a
    // group a kind of mote, genes, growth and buffs, each shown once the garden sends it. Made a minute; used (an
    // estimate, its tilde); the share used on a row of its own, unlabelled, red at none, orange at 30%, white at
    // 100%; and what an Amplifier adds on top, as a rate, while one adds any (never for buffs: an Amplifier sends
    // them further instead). Genes in their purple, as everywhere.
    void ShowMoteLines(MotePaths motes, double speed, ref int used)
    {
        heading.Text = "Mote paths";
        buffed.Visible = buffTime.Visible = moonlit.Visible = charged.Visible = chargeTime.Visible = false;
        heading.LabelSettings.FontColor = UiStyle.Accent;
        bool any = false;
        Group(ref used, "Genes", motes.Genes, GeneInk);
        Group(ref used, "Growth", motes.Growth, Ink);
        Group(ref used, "Buffs", motes.Buffs, Ink);
        if (!any) Note(ref used, "No flowers send motes yet.");

        void Group(ref int used, string name, MoteFlow flow, Color ink)
        {
            if (flow.Made <= 0) return;
            if (any) Gap(ref used);
            any = true;
            Row(ref used, name, (PerMinute(flow.Made, speed), ink));
            Row(ref used, "Used", $"~{PerMinute(flow.Used, speed)}");
            double share = flow.Share ?? 0;
            Row(ref used, "", ($"~{Math.Round(share * 100)}%", ShareInk(share)));
            if (flow.Amplified * speed / 60 >= 0.05) Row(ref used, "Amplified", $"+{PerMinute(flow.Amplified, speed)}");
        }
    }

    // The share used: red at none, to orange at 30%, to white at 100% (Jeremy, Dec 4).
    static Color ShareInk(double share) => share < 0.3
        ? UiStyle.Danger.Lerp(UiStyle.Warn, (float)(share / 0.3))
        : UiStyle.Warn.Lerp(Ink, (float)Math.Clamp((share - 0.3) / 0.7, 0, 1));

    // A whole number as the card has always rounded it (to nearest), then formatted (thousands separators).
    static string Whole(double value) => UiStyle.Num(Math.Round(value));

    static string PerSecond(double rate) => $"{UiStyle.Rate(rate)}/s";

    // A rate per growth hour, as a real one a minute.
    static string PerMinute(double perHour, double speed) => $"{UiStyle.Rate(perHour / 60 * speed)}/min";

    // The real clock, in seconds, for the countdowns.
    public static double Clock => Time.GetTicksMsec() / 1000.0;

    void Row(ref int used, string label, string value) => Row(ref used, label, (value, Ink));

    // A row: the label on the left, the value on the right in pieces of their own colours (only the value takes a
    // state colour).
    void Row(ref int used, string label, params (string Text, Color Colour)[] value)
    {
        var row = Next(ref used, value.Length);
        var left = row.GetChild<Label>(0);
        left.Text = label;
        left.LabelSettings = LabelLook;
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.GetChild<Control>(1).Visible = true;
        for (int i = 0; i < value.Length; i++)
        {
            var piece = row.GetChild<Label>(2 + i);
            piece.Visible = true;
            piece.Text = value[i].Text;
            piece.LabelSettings.FontColor = value[i].Colour;
        }
    }

    // A small dim line across the card: a quirk under the heading, or an aside under the row before it.
    void Note(ref int used, string text)
    {
        var row = Next(ref used, 0);
        var left = row.GetChild<Label>(0);
        left.Text = text;
        left.LabelSettings = NoteLook;
        row.GetChild<Control>(1).Visible = false;
    }

    // The gap between two groups of rows.
    void Gap(ref int used)
    {
        var row = Next(ref used, 0);
        row.GetChild<Label>(0).Visible = false;
        row.GetChild<Control>(1).Visible = false;
        row.CustomMinimumSize = new Vector2(0, GroupGap);
    }

    // The next row, made if there isn't one yet, with room for this many value pieces (the rest hidden).
    HBoxContainer Next(ref int used, int pieces)
    {
        if (used == rows.Count)
        {
            var made = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            made.AddThemeConstantOverride("separation", 0);
            made.AddChild(new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = LabelLook });
            made.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(ColumnGap, 0) });
            body.AddChild(made);
            rows.Add(made);
        }
        var row = rows[used++];
        row.Visible = true;
        row.CustomMinimumSize = Vector2.Zero;
        row.GetChild<Label>(0).Visible = true;
        while (row.GetChildCount() < 2 + pieces)
            row.AddChild(new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontBody() });
        for (int i = 2; i < row.GetChildCount(); i++) row.GetChild<Label>(i).Visible = false;
        return row;
    }

    // Shows at once: a new part, the garden, a prune.
    public void RefreshNow() => refreshTimer = 0;

    static string Of(int cap) => cap == int.MaxValue ? "" : $" / {UiStyle.Num(cap)}";

    // The values' colours (Jeremy, Oct 29). Power: white when full, fading to yellow above it (all yellow at 125%) and
    // to red below it (all red at UiStyle.LowFraction, 50%, and under). Back to the Oct 29 fades (Jeremy, Dec 1; from
    // Nov 13 it was a step: red under 25%, yellow over full).
    static Color PowerInk(float held, float store) => Level(store > 0 ? held / store : 1, UiStyle.LowFraction);

    // What the garden makes at full against what it costs at full: yellow as it makes more (all yellow at 125%), red
    // as it makes less (all red at 80%: an overload matters sooner than an emptying store).
    static Color GenInk(float made, float cost) => Level(cost > 0 ? made / cost : 2, 0.8f);

    static Color Level(float ratio, float allLow)
    {
        if (ratio >= 1) return Ink.Lerp(HighInk, Math.Clamp((ratio - 1) / 0.25f, 0, 1));
        return Ink.Lerp(LowInk, Math.Clamp((1 - ratio) / (1 - allLow), 0, 1));
    }

    // Room under a cap: green while any is left, however much, white at the cap. A step, not a ramp.
    static Color RoomInk(int used, int cap) => cap == int.MaxValue || cap <= 0 || used >= cap ? Ink : RoomGreen;

    // A short time to wait, in real seconds: "45s", "25m", "4h 47m", "2d 3h". Under a minute in whole seconds, rounded
    // up, so a countdown (Countdown) ticks once a second and reads "1s" last (Dec 3; it read "under 1m").
    public static string Eta(double seconds)
    {
        if (seconds < Countdown.Range) return $"{Math.Max(1, Math.Ceiling(seconds)):0}s";
        double minutes = Math.Round(seconds / 60);
        if (minutes < 60) return $"{minutes:0}m";
        double hours = Math.Floor(minutes / 60);
        if (hours < 24) return $"{hours:0}h {minutes % 60:0}m";
        return $"{Math.Floor(hours / 24):0}d {hours % 24:0}h";
    }
}

// The buff mark on a part's card: a glow fruit's shape and colour, small, centred on the heading's line.
public partial class BuffMark : Control
{
    readonly NodeKind kind;

    // (A glow by default; the Moonflower's rose for the moonlit mark.)
    public BuffMark(NodeKind kind = NodeKind.Glow)
    {
        this.kind = kind;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(UiStyle.Px(14), UiStyle.Px(14));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        var spec = NodeSpecs.All[kind];
        ToolButton.DrawShape(this, Size / 2, spec.Shape, 6 * UiStyle.Scale, GardenView.Rgb(spec.Rgb));
    }
}

// While the last prune can be undone, a pill under the plant counting down; a click puts the branch back.
public partial class UndoPill : PanelContainer
{
    public event Action? Pressed;

    readonly Label text;
    double refreshTimer;

    public UndoPill()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        text = new Label { MouseFilter = MouseFilterEnum.Ignore };
        Restyle();
        AddChild(text);
        TooltipText = "Put the last pruned branch back (Ctrl+Z)";
        MouseEntered += () => Modulate = UiStyle.HoverModulate;
        MouseExited += () => Modulate = Colors.White;
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
            AcceptEvent();
            Pressed?.Invoke();
        };
    }

    // Whether the pointer is on it (in its layer's units).
    public bool Catches(Vector2 point) => Visible && GetGlobalRect().Grow(UiStyle.Px(4)).HasPoint(point);

    public void Update(Garden garden, double delta)
    {
        if ((refreshTimer -= delta) > 0) return;
        refreshTimer = 0.25;
        Visible = Tuning.UndoPruneOn && garden.CanUndoPrune;
        if (Visible) text.Text = $"Undo prune  {UiStyle.Num(Math.Ceiling(garden.UndoSecondsLeft))}s";
    }

    public void RefreshNow() => refreshTimer = 0;

    // A chip (ui-style.md 3.4), in Text; again at a new text size.
    public void Restyle()
    {
        AddThemeStyleboxOverride("panel", UiStyle.Chip());
        text.LabelSettings = UiStyle.FontSmallStrong(UiStyle.Text);
        Size = Vector2.Zero;
    }
}

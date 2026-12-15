using Godot;

namespace SpaceGarden;

// Builds the overlay: loads the garden (catching up the time since it was last seen), draws it over the desktop,
// and saves it every minute and on quit. The plant is never rescaled automatically; only the Size setting in the
// menu changes it.
//
// Dev options (after "--"): --grow=N growth speed (default 1, the real pace), --upright for the shelved
// planted layout (every garden, saved ones too, is otherwise radial), --fresh to ignore the save, --seed=N, --away=HOURS to pretend that long
// has passed since the last save, --backdrop=RRGGBB to draw a colour behind the plant, --profile=NAME to use
// user://NAME.json instead of the real save, --fpslog to print the frame rate, --parts=N to grow a new garden to N
// parts at once (for stress tests; past the usual limit and caps too), --drain to start with every part but the core
// empty (to watch power flow back), --genes=N to bring the gene balance up to N genes (as if they had reached the
// core), --build to open in build mode, --shaping to place one of each shaping tool (or --shaping=N at physics
// tick N, with --screenshot), --pausetest=AT,FOR to act as if hidden for FOR seconds
// from AT seconds after start (to test the pause), --traytest=SECONDS to go to the tray and back every SECONDS
// (Widget.TrayTest), --awaynote[=HOURS] to catch up that long (8 h) at once and show its
// note, --export=PATH (debug builds) to write the tracking as CSV and quit (see ExportTracking), --evolve=NAME[,NAME]
// to choose and bloom evolutions at once, --bloomling to plant a Bloomling at once, --seedfill=N to set its power
// (planting one if needed; full at 200 brings its choice, with --tap=bloomling to show it), --choose=N to take its
// Nth offer, --bloom to fill a chosen one so it blooms (its burst showing), --hub to plant the Hub at once, --home to buy the Home Node and grow a Home with its Berries at once, --crawlers=N for N crawlers at once (Homes grown for them: see SpawnCrawlers), --shaman, --elite and --flag (step 7e: see SpawnSpecial),
// --jobs=JOB[,JOB] (or --jobs=all) to teach the crawlers those jobs at once (see TeachJobs),
// --hubpoints=N to give it N points to spend, --hubbuy=KIND[,KIND] to buy levels with them, --alerts=off to turn
// off the alerts (see GardenView.Alerts; --alertgap=SECONDS of pause between a waiting part's rings, 1.2 by default), plus Screenshot's
// options and the widget's (--inspect[=core|garden|home|crawler], --coremenu[=SLOT], --almanac, --research, --hubpanel, --newgarden, --ambient, --corehover: see
// Widget.DevFlags), and --textsize=PERCENT (100, 115 or 130) for the Text size setting, over the saved one.
// --screenshot runs never touch the real save.
//
// While nobody can see the garden (screen locked, display off, a full-screen app on its monitor: see Visibility) it
// stops and hides: no drawing, no physics, and the widget wakes only a few times a second. Growth isn't lost: on coming back,
// the time it was hidden is caught up like time away, and the plant settles before it's shown. So is a sleep: a
// computer suspended with the garden showing stops everything without a word, so a jump in the clock between two
// visibility checks is time away too (Jeremy, playtest 2: a night asleep was lost).
public partial class Main : Node2D
{
    const double SaveEverySeconds = 60;
    const double VisibilityCheckSeconds = 0.5;
    const double SleptAfterSeconds = 60; // a gap this long between visibility checks was a sleep

    public Garden Garden = null!;
    public double GrowthSpeed = 1;
    public GardenView View = null!;

    // Why the garden can't be seen just now, or null while it can.
    public string? HiddenReason { get; private set; }
    double hiddenSinceUnix, visibilityTimer, lastCheckUnix;
    (double At, double For)? pauseTest;

    readonly Dictionary<string, string> args = new();
    Widget widget = null!;
    public Widget Widget => widget; // (the dev screenshots' resize)
    double saveTimer = SaveEverySeconds;
    int journalShown; // how much of the journal the notes have looked through, for shaping tools gained
    Layout layout = Layout.Radial;
    int? seed;

    public override void _Ready()
    {
        Textures.Prepare(); // the parts' shapes, worked out off the main thread (see Textures.Prepare)
        foreach (var a in DevArgs.All)
        {
            var parts = a.TrimStart('-').Split('=', 2);
            args[parts[0]] = parts.Length > 1 ? parts[1] : "";
        }
        if (args.TryGetValue("grow", out var g)) GrowthSpeed = double.Parse(g);
        if (args.ContainsKey("upright")) layout = Layout.Upright;
        if (args.TryGetValue("seed", out var s)) seed = int.Parse(s);
        if (args.TryGetValue("pausetest", out var pt))
        {
            var at = pt.Split(',');
            pauseTest = (double.Parse(at[0]), double.Parse(at[1]));
        }
        if (args.TryGetValue("profile", out var profile)) SaveFile.Path = $"user://{profile}.json";
        else if (args.ContainsKey("screenshot")) SaveFile.Path = null;

        if (args.TryGetValue("backdrop", out var hex))
        {
            var back = new CanvasLayer { Layer = -1 };
            var colour = new ColorRect { Color = Color.FromHtml(hex) };
            colour.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            back.AddChild(colour);
            AddChild(back);
        }

        var save = args.ContainsKey("fresh") ? null : SaveFile.Load();
        AwayNote? awayNote = null;
        if (save != null)
        {
            Garden = Garden.FromSave(save.Garden with { Layout = layout }, seed);
            journalShown = Garden.Tracking.Journal.Count;
            double away = Time.GetUnixTimeFromSystem() - save.LastSeenUnix;
            if (args.TryGetValue("away", out var hours)) away = double.Parse(hours) * 3600;
            Garden.Tracking.Event("Opened", $"After {Tracking.AgeText(away)} closed");
            // Over frames with its ring, unless a dev aid is about to change the garden (or capture it) at once.
            if (args.Keys.All(ThrottledArgs.Contains)) StartCatchUp(away * GrowthSpeed, 0);
            else awayNote = CatchUp(away * GrowthSpeed);
        }
        else Garden = Garden.New(layout, seed);

        // The text size first, so the widget's surfaces are built at it.
        float textScale = args.TryGetValue("textsize", out var ts) ? float.Parse(ts, System.Globalization.CultureInfo.InvariantCulture) / 100
            : save?.TextScale ?? 1;
        UiStyle.SetScale(textScale);
        widget = new Widget(this) { Name = "Widget" };
        AddChild(widget);
        widget.CoverScreen(args.TryGetValue("scale", out var sc) ? float.Parse(sc) : save?.PlantScale ?? 0.75f);
        if (save != null && Widget.IdleRates.Contains(save.IdleFps)) widget.IdleFps = save.IdleFps;
        if (save != null) widget.SetAmbient(save.AmbientOpacity, save.AmbientScale, save.AmbientIdleFps);
        if (save == null)
        {
            PlantAtHome();
            // (--notutorial: none, for screenshots; --tutorial=STEP: start at that step, such as Core or Grove)
            if (!args.ContainsKey("notutorial"))
                Garden.StartTutorial(args.TryGetValue("tutorial", out var at) && Enum.TryParse<TutorialStep>(at, true, out var step)
                    ? step : TutorialStep.Welcome);
        }
        else widget.KeepOnScreen();
        // Dev aid: a new garden with its first grove and lab already planted (nothing grows passively without a grove).
        if (save == null && args.ContainsKey("grove"))
        {
            var stem = Garden.Nodes[1];
            Garden.GrowBranch(stem, NodeKind.Grove);
            if (Garden.GrowBranch(stem, NodeKind.Stem) is { } second) Garden.GrowBranch(second, NodeKind.Lab);
        }
        if (args.TryGetValue("parts", out var p))
        {
            int parts = int.Parse(p);
            Tuning.MaxNodes = Math.Max(Tuning.MaxNodes, parts);
            Garden.Capacity = Capacity.Unlimited;
            while (Garden.Nodes.Count < parts && Garden.Sprout() != null)
                for (int i = 0; i < 3; i++) Garden.Step();
            for (int i = 0; i < 1800; i++) Garden.Step(); // half a minute's settling
            foreach (var node in Garden.Nodes) node.Age = 10;
        }
        if (args.ContainsKey("drain"))
        {
            foreach (var node in Garden.Nodes)
                if (node.Parent != null) node.Power = 0;
            Garden.SettleLooks();
        }
        if (args.TryGetValue("genes", out var genes))
        {
            // (Counted as reaching the core, then set exactly: a dev aid may hold more than the cap.)
            double want = double.Parse(genes);
            Garden.Deliver(Math.Max(0, want - Garden.GeneBalance));
            Garden.GeneBalance = Math.Max(Garden.GeneBalance, want);
        }
        if (args.TryGetValue("wildlimit", out var limit))
            Garden.Capacity = Garden.Capacity with { WildFlowers = Math.Max(0, int.Parse(limit)) };
        // Dev aid: the Evolution kinds unlocked, as their evolutions would (5c), all three or those named.
        if (args.TryGetValue("unlockwild", out var unlock))
            foreach (var spec in NodeSpecs.Wild.Where(s => s.Wild!.Unlock == WildUnlock.Evolution))
                if (unlock == "" || unlock.Split(',').Any(k => k.Equals(spec.Kind.ToString(), StringComparison.OrdinalIgnoreCase)))
                    Garden.UnlockWild(spec.Kind);
        if (args.TryGetValue("wild", out var wild)) GrowWild(wild);
        // Dev aids (step 5c): evolutions chosen and bloomed at once (by name, "SecondPath" or "second-path"), a Bloomling
        // planted (the rest of the garden full and settled round it), its power (full at 200, it offers its
        // evolutions), its choice, and its bloom (full of its target), whose burst then shows.
        if (args.TryGetValue("evolve", out var evolve))
            foreach (var name in evolve.Split(','))
                if (Evolutions.Parse(name) is { } kind) Garden.EvolveNow(kind);
                else GD.PrintErr($"--evolve: no evolution called {name}");
        if (args.ContainsKey("bloomling") || (args.ContainsKey("seedfill") && !Garden.Nodes.Any(n => n.IsBloomling)))
            Garden.PlantBloomling();
        // Dev aids (the Hub): one planted at once (bought if it wasn't), its points to spend, and levels bought with
        // them by kind (--hubbuy=Lab,Lab,Stem: one level each time a kind is named).
        if (args.ContainsKey("hub")) Garden.PlantHub();
        if (args.ContainsKey("home")) Garden.PlantHome(); // (step 7a: the Home Node bought, a Home and its Berries grown)
        if (args.TryGetValue("crawlers", out var crawlers) && crawlers.Split(',') is [var many, .. var rest])
            SpawnCrawlers(int.Parse(many), rest.Length > 0 ? double.Parse(rest[0], System.Globalization.CultureInfo.InvariantCulture) : null);
        if (args.TryGetValue("jobs", out var jobs)) TeachJobs(jobs);
        // Dev aids (step 7e): a Shaman (its node, Buff and Execute granted) or a Elite born at once, at the first Home
        // (else the core); --flag flags the first base crawler for Execute (Execute granted).
        if (args.ContainsKey("shaman")) SpawnSpecial(CrawlerTypes.Shaman, Skill.Shaman, Skill.Buff, Skill.Execute);
        if (args.ContainsKey("elite")) SpawnSpecial(CrawlerTypes.Elite, Skill.Elite);
        if (args.ContainsKey("flag"))
        {
            Garden.Colony.Grant(Skill.Execute);
            if (Garden.Colony.Crawlers.FirstOrDefault(c => c.Type.Kind == CrawlerKind.Crawler) is { } victim) Garden.FlagCrawler(victim);
            else GD.PrintErr("--flag: no base crawler to flag");
        }
        if (args.TryGetValue("hubpoints", out var hubPoints)) Garden.HubPoints = int.Parse(hubPoints);
        if (args.TryGetValue("hubbuy", out var hubBuy))
            foreach (var name in hubBuy.Split(','))
                if (!Enum.TryParse<NodeKind>(name, true, out var kind) || !Garden.BuyHubLevel(kind))
                    GD.PrintErr($"--hubbuy: can't buy a level of {name}");
        if (args.ContainsKey("evolve") || args.ContainsKey("bloomling") || args.ContainsKey("seedfill") || args.ContainsKey("hub") || args.ContainsKey("home")
            || args.ContainsKey("crawlers") || args.ContainsKey("shaman") || args.ContainsKey("elite"))
        {
            foreach (var node in Garden.Nodes)
                if (!node.IsBloomling) node.Power = node.Store;
            Garden.SettleLooks();
            for (int i = 0; i < 600; i++) Garden.Step(); // ten seconds' settling
            foreach (var node in Garden.Nodes) node.Age = Math.Max(node.Age, 10);
        }
        if (args.TryGetValue("seedfill", out var fill))
            foreach (var bloomling in Garden.Nodes.Where(n => n.IsBloomling).ToList())
                Garden.FillBloomling(bloomling, float.Parse(fill));
        // --choose=N: each Bloomling waiting for its choice takes its Nth offer (from 0).
        if (args.TryGetValue("choose", out var choose))
            foreach (var bloomling in Garden.Nodes.Where(n => n.Choosing).ToList())
                if (int.TryParse(choose == "" ? "0" : choose, out int i) && i < bloomling.Offers!.Count)
                    Garden.Choose(bloomling, bloomling.Offers[i]);
        if (args.ContainsKey("bloom"))
            foreach (var bloomling in Garden.Nodes.Where(n => n.IsBloomling && n.Evolution != null).ToList())
                Garden.FillBloomling(bloomling, bloomling.Store);
        if (args.ContainsKey("seedfill") || args.ContainsKey("bloom")) Garden.SettleLooks();
        if (args.TryGetValue("shaping", out var shaping) && shaping == "") PlaceShaping(); // else Screenshot does
        if (args.ContainsKey("build")) widget.SetBuilding(true);
        // Dev aid: time away now (HOURS, 8 by default), on whatever garden was loaded or planted, to see its note.
        if (args.TryGetValue("awaynote", out var awayFor))
        {
            double seconds = (awayFor == "" ? 8 : double.Parse(awayFor)) * 3600;
            if (Garden.CatchingUp) StartCatchUp(seconds, 0);
            else awayNote = CatchUp(seconds) ?? awayNote;
        }

        ShowGarden();
        // (--view=crawlers alone opens Info too: the Crawlers view and its window, step 7c.)
        if (args.ContainsKey("info") || args.ContainsKey("view")) widget.DevShowInfo(args.GetValueOrDefault("view")); // (once the view is made)
        if (awayNote != null) ShowAwayNote(awayNote);
        ShowToolsGained();

        if (args.TryGetValue("export", out var export) && OS.IsDebugBuild())
        {
            ExportTracking(export == "" ? null : export);
            if (!args.ContainsKey("screenshot")) GetTree().Quit();
        }
        Screenshot.CaptureIfRequested(this);
    }

    // Catches up time away (growth seconds) at once and works out what changed, or null if nothing worth a note did.
    // For the dev aids; the game spreads its catch-ups over frames (StartCatchUp).
    AwayNote? CatchUp(double seconds)
    {
        var mark = AwayNote.MarkNow(Garden);
        Garden.CatchUp(seconds);
        var note = AwayNote.Since(Garden, mark);
        return note.Any ? note : null;
    }

    // The dev options that leave a launch's catch-up spread over frames (the rest change the garden, or capture it,
    // straight after loading, so it catches up at once first).
    static readonly HashSet<string> ThrottledArgs =
        ["profile", "grow", "away", "awaynote", "fpslog", "upright", "seed", "scale", "textsize", "backdrop", "alerts", "alertgap"];

    AwayNote.Mark? catchUpMark;
    double catchUpNoteSeconds; // the shortest spell away the note is shown for, of the spells joined in

    // Starts catching up time away (growth seconds), or adds it to the catch-up under way: _PhysicsProcess grows a
    // slice of it each tick (Tuning.CatchUpBudgetSeconds of real time), the core showing its ring (GardenView), the
    // garden untouchable till it's done (Widget); then the away note, if the time away is at least noteSeconds
    // (Jeremy, Dec 10, after the beta: a long catch-up froze the window with no sign of why).
    void StartCatchUp(double seconds, double noteSeconds)
    {
        if (!Garden.CatchingUp)
        {
            catchUpMark = AwayNote.MarkNow(Garden);
            catchUpNoteSeconds = noteSeconds;
        }
        else catchUpNoteSeconds = Math.Min(catchUpNoteSeconds, noteSeconds);
        Garden.BeginCatchUp(seconds);
        catchUpClock ??= System.Diagnostics.Stopwatch.StartNew();
    }

    System.Diagnostics.Stopwatch? catchUpClock;

    void FinishCatchUp()
    {
        double grown = Garden.CatchUpTotal;
        Garden.EndCatchUp();
        // How long it took, for the measuring (Jeremy, Dec 10): in the playtest log, beside the time it caught up.
        if (catchUpClock != null)
            Garden.Tracking.Event("Caught up", $"{Tracking.AgeText(grown)} in {catchUpClock.Elapsed.TotalSeconds:0.0} s");
        catchUpClock = null;
        if (catchUpMark == null) return;
        var note = AwayNote.Since(Garden, catchUpMark);
        catchUpMark = null;
        if (note.Any && note.Seconds >= catchUpNoteSeconds) ShowAwayNote(note);
    }

    // The settings' Export logs (for testers too), or --export=PATH (debug builds): the history, totals, journal and playtest log as five CSV files,
    // PATH and beside it PATH-totals.csv, PATH-journal.csv, PATH-events.csv and PATH-hourly.csv (by default stamped with the time in the user folder's exports).
    // With reveal, the exports folder opens with the first file selected, so a tester can find them to send.
    public void ExportTracking(string? path, bool reveal = false)
    {
        path ??= $"user://exports/tracking-{DateTime.Now:yyyyMMdd-HHmmss}.csv";
        string full = path.StartsWith("user://") || path.StartsWith("res://")
            ? ProjectSettings.GlobalizePath(path) : System.IO.Path.GetFullPath(path);
        if (!full.EndsWith(".csv")) full += ".csv";
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        string Beside(string suffix) => full[..^4] + suffix + ".csv";
        var tracking = Garden.Tracking;
        System.IO.File.WriteAllText(full, tracking.HistoryCsv());
        System.IO.File.WriteAllText(Beside("-totals"), tracking.TotalsCsv(Garden));
        System.IO.File.WriteAllText(Beside("-journal"), tracking.JournalCsv());
        System.IO.File.WriteAllText(Beside("-events"), tracking.EventsCsv());
        System.IO.File.WriteAllText(Beside("-hourly"), tracking.SnapshotsCsv());
        GD.Print($"Tracking exported: {full}");
        Toast($"Exported the history to {full}");
        if (reveal) OS.ShellShowInFileManager(full);
    }

    // Sets a new garden's core down at the widget's home spot, with a first stem so it isn't just a seed.
    void PlantAtHome()
    {
        Garden.Translate(widget.HomeSpot() - Garden.Core.Position);
        Garden.Sprout();
    }

    // Dev aid, --crawlers=N (step 7c, for screenshots and the performance check): N crawlers at once, a Home grown for
    // each (with its Berries, the Home Node bought), as --home does; where no part has a free link, a stem grows first,
    // past the caps. With no room left at all, the rest are born at the Homes there are. --crawlers=N,HEALTH starts them
    // at that health (0.45: hungry at once, to watch them eat).
    void SpawnCrawlers(int count, double? health)
    {
        Garden.Capacity = Capacity.Unlimited;
        for (int tries = 0; Garden.Colony.Crawlers.Count < count && tries < count * 4; tries++)
        {
            if (Garden.PlantHome() != null) continue;
            var parent = Garden.Nodes.Where(n => n.CanBranch && !n.Spec.IsFruit).MaxBy(n => n.Depth);
            if (parent == null || Garden.GrowBranch(parent, NodeKind.Stem) == null) break;
        }
        var homes = Garden.Nodes.Where(n => n.Spec.IsHome).ToList();
        for (int i = 0; Garden.Colony.Crawlers.Count < count && homes.Count > 0; i++) Garden.Colony.Spawn(homes[i % homes.Count]);
        if (health is { } h)
            foreach (var crawler in Garden.Colony.Crawlers) crawler.Health = h;
    }

    // Dev aid (--shaman, --elite; step 7e): grants the nodes, and one of the type is born at the first Home (else the
    // core), whatever its count.
    void SpawnSpecial(CrawlerType type, params Skill[] skills)
    {
        foreach (var skill in skills) Garden.Colony.Grant(skill);
        Garden.Colony.Spawn(Garden.Nodes.FirstOrDefault(n => n.Spec.IsHome) ?? Garden.Core, type);
    }

    // Dev aid, --jobs=research,power (or --jobs=all; step 7d): the colony learns those jobs at once, as the skill map
    // will teach them: each joins every crawler's commands and the preference pool. Not a screenshot-only aid: on a
    // --profile save the jobs are saved with it (so they stay learned without the flag). Debug builds only, as every
    // dev flag (DevArgs).
    void TeachJobs(string names)
    {
        if (names.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var job in Enum.GetValues<CommandKind>().Where(Colony.IsJob)) Garden.Colony.Learn(job);
            return;
        }
        foreach (var name in names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<CommandKind>(name, true, out var job) && Colony.IsJob(job)) Garden.Colony.Learn(job);
            else GD.PrintErr($"--jobs: {name} isn't a job the crawlers can learn yet");
        }
    }

    // Dev aid, --wild=KIND[,KIND...] (or --wild=all, one of each, for a sheet of their looks): grows those wild flowers
    // at once, each on a stem of its own from the core (a new core link and stem past the caps), whatever their lock,
    // the wild flower limit raised to fit (see Garden.GrowWild); an inline kind gets a stem beyond it, to show it
    // carries on. Every part starts full, so they show at full size. Kinds by their NodeKind name (Ember, Orchard).
    void GrowWild(string which)
    {
        var kinds = which is "" or "all"
            ? NodeSpecs.Wild.Select(s => s.Kind).ToList()
            : which.Split(',').Select(k => Enum.Parse<NodeKind>(k, true)).ToList();
        foreach (var kind in kinds)
        {
            int stems = GardenStats.Of(Garden).Stems; // (a Tendril or Big Stem takes a stem slot too)
            Garden.Capacity = Garden.Capacity with
            {
                CoreLinks = Garden.Core.Links + 1,
                Stems = Math.Max(Garden.Capacity.Stems, stems + 2),
            };
            if (Garden.GrowBranch(Garden.Core, NodeKind.Stem) is not { } stem || Garden.GrowWild(kind, stem) is not { } flower)
                continue;
            if (flower.MaxLinks == 2) Garden.GrowBranch(flower, NodeKind.Stem);
        }
        // A sheet of them all: in the middle of the screen, where there's room round it.
        if (kinds.Count > 3 && Garden.Borders is var (min, max)) Garden.Translate((min + max) / 2 - Garden.Core.Position);
        foreach (var node in Garden.Nodes) node.Power = node.Store;
        Garden.SettleLooks();
        for (int i = 0; i < 900; i++) Garden.Step(); // fifteen seconds' settling
        foreach (var node in Garden.Nodes) node.Age = Math.Max(node.Age, 10);
    }

    // Dev aid, --shaping (now, or --shaping=N at physics tick N): one of each shaping tool, their caps raised to allow
    // it. A pot where the stem with the biggest branch beyond it stands, holding it and facing a little up from its
    // way out; a trellis across the end of another branch, holding the stems there; a well off to one side; and a sway
    // controller off to the other, turned up a little.
    public void PlaceShaping()
    {
        Garden.Capacity = Garden.Capacity with
        {
            Pots = Math.Max(1, Garden.Capacity.Pots),
            Trellises = Math.Max(1, Garden.Capacity.Trellises),
            Wells = Math.Max(1, Garden.Capacity.Wells),
            Sways = Math.Max(1, Garden.Capacity.Sways),
        };
        var core = Garden.Core.Position;
        int Size(PlantNode n) => 1 + n.Branches.Sum(Size);
        var stems = Garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Stem && n.Depth >= 2).OrderByDescending(Size).ToList();
        if (stems.Count == 0) return;
        var potted = stems[0];
        var away = System.Numerics.Vector2.Normalize(potted.Position - core);
        if (Garden.Place(ShapingKind.Pot, potted.Position, MathF.Atan2(away.Y, away.X) - 0.7f) is { } pot) Garden.Tie(potted, pot);

        var others = Garden.Nodes.Where(n => !n.Spec.IsFruit && n.Branches.Count == 0 && n.Depth >= 2
            && !IsBeyond(n, potted)).Take(3).ToList();
        if (others.Count > 0 && Garden.Place(ShapingKind.Trellis, default) is { } trellis)
        {
            var middle = others.Aggregate(System.Numerics.Vector2.Zero, (sum, n) => sum + n.Position) / others.Count;
            var out_ = System.Numerics.Vector2.Normalize(middle - core);
            trellis.Position = middle + out_ * 30;
            trellis.Angle = MathF.Atan2(out_.X, -out_.Y); // across the way out
            trellis.Length = 220;
            foreach (var n in others) Garden.Tie(n, trellis);
        }
        Garden.Place(ShapingKind.Well, core + new System.Numerics.Vector2(away.Y, -away.X) * 260);
        if (Garden.Place(ShapingKind.Sway, core + new System.Numerics.Vector2(-away.Y, away.X) * 200) is { } sway) sway.Dial = 0.7f;

        static bool IsBeyond(PlantNode n, PlantNode of)
        {
            for (var p = n; p != null; p = p.Parent)
                if (p == of) return true;
            return false;
        }
    }

    void ShowGarden()
    {
        View?.QueueFree();
        View = new GardenView(Garden) { Name = "GardenView", Frozen = HiddenReason != null, Labels = args.ContainsKey("labels") };
        if (args.TryGetValue("alerts", out var alerts)) View.Alerts = alerts != "off";
        if (args.TryGetValue("alertgap", out var gap)) View.AlertGapSeconds = float.Parse(gap);
        AddChild(View);
    }

    public void NewGarden()
    {
        var borders = Garden.Borders;
        Garden = Garden.New(layout, seed);
        Garden.Borders = borders;
        journalShown = Garden.Tracking.Journal.Count;
        PlantAtHome();
        Garden.StartTutorial();
        ShowGarden();
        Save();
    }

    double fpsLogTimer;

    // --fpslog prints the frame rate four times a second, with whether it's idling, the fastest part's speed, the time
    // spent per frame (process, physics, and the renderer's CPU and GPU), draw calls and triangles.
    public override void _Process(double delta)
    {
        Textures.Warm();
        CheckVisibility(delta);
        if (!args.ContainsKey("fpslog") || (fpsLogTimer -= delta) > 0) return;
        fpsLogTimer = 0.25;
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        GD.Print($"FPS {Engine.GetFramesPerSecond():0} idle {OS.LowProcessorUsageMode} hidden {HiddenReason ?? "no"} parts {Garden.Nodes.Count}"
            + $" speed {Garden.Speed:0.00} held {Garden.Held != null}"
            + $" | ms/frame process {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.00}"
            + $" physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.00}"
            + $" render cpu {RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu():0.00}"
            + $" gpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport):0.00}"
            + $" | draw calls {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0}"
            + $" primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame):0}");
    }

    // On the next frame rather than within half a second (the display mode just changed).
    public void CheckVisibilityNow() => visibilityTimer = 0;

    // Hides or shows the garden as Visibility (or --pausetest, or Minimised mode) says.
    void CheckVisibility(double delta)
    {
        if ((visibilityTimer -= delta) > 0) return;
        visibilityTimer = VisibilityCheckSeconds;
        // (A --screenshot run draws whatever else is on the screen: a full-screen app would leave its frames blank.)
        var reason = widget.Mode == DisplayMode.Minimised ? "minimised" : args.ContainsKey("screenshot") ? null : Visibility.HiddenReason();
        double uptime = Time.GetTicksMsec() / 1000.0;
        if (pauseTest is var (at, length) && uptime >= at && uptime < at + length) reason ??= "pause test";

        double now = Time.GetUnixTimeFromSystem();
        // Asleep since the last check (the clock jumped while nothing ran)? Woken to the lock screen, the hidden spell
        // starts from before the sleep; woken straight to the garden, the sleep is caught up now.
        double last = lastCheckUnix == 0 ? now : lastCheckUnix;
        lastCheckUnix = now;
        bool slept = now - last > SleptAfterSeconds;
        if (slept && HiddenReason == null && reason == null)
        {
            Garden.Tracking.Event("Woke", $"After {Tracking.AgeText(now - last)} asleep");
            StartCatchUp((now - last) * GrowthSpeed, AwayNoteSeconds);
        }
        if (reason != null && HiddenReason == null)
        {
            if (Garden.Held != null) Garden.LetGo();
            hiddenSinceUnix = slept ? last : now;
            if (slept) Garden.Tracking.Event("Woke", $"After {Tracking.AgeText(now - last)} asleep, to the {reason} screen");
            Garden.Tracking.Event("Hidden", reason);
            Save();
        }
        else if (reason == null && HiddenReason != null)
        {
            Garden.Tracking.Event("Shown", $"After {Tracking.AgeText(now - hiddenSinceUnix)} hidden ({HiddenReason})");
            StartCatchUp((now - hiddenSinceUnix) * GrowthSpeed, AwayNoteSeconds);
            if (args.ContainsKey("fpslog")) GD.Print($"SHOWN after {now - hiddenSinceUnix:0.0} s hidden ({HiddenReason})");
        }
        if (reason != HiddenReason && args.ContainsKey("fpslog") && reason != null) GD.Print($"HIDDEN ({reason})");
        HiddenReason = reason;
        View.Frozen = reason != null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (HiddenReason != null) return; // nothing moves or grows while hidden; growth is caught up on showing
        // A catch-up under way: a slice of it this tick, and nothing else steps the garden till it's done.
        if (Garden.CatchingUp)
        {
            if (Garden.ContinueCatchUp(Tuning.CatchUpBudgetSeconds)) FinishCatchUp();
            return;
        }
        Garden.Step();
        Garden.Grow(delta * GrowthSpeed);
        ShowToolsGained();

        saveTimer -= delta;
        if (saveTimer <= 0)
        {
            saveTimer = SaveEverySeconds;
            Save();
        }
    }

    // The garden grew to a size that gains a shaping tool since the last note (live, or during a catch-up): one small
    // note says what there is to place now, from the journal's moments.
    void ShowToolsGained()
    {
        var journal = Garden.Tracking.Journal;
        if (journal.Count <= journalShown) return;
        var gained = journal.Skip(journalShown).Where(e => e.Kind == JournalKind.Tool).Select(e => e.Text).ToList();
        journalShown = journal.Count;
        if (gained.Count == 0) return;
        Toast($"{string.Join(". ", gained)}. Place {(gained.Count == 1 ? "it" : "them")} in Tending mode.", UiStyle.Tool);
    }

    // What changed in a catch-up (DESIGN.md, Step 4: While you were away), in a small panel above the plant where the
    // notes show, for longer than a note (there's more to read). It says what grew, the genes, the shaping tools gained
    // (so their note isn't shown as well) and any dip in power, from the tracking and the journal.
    void ShowAwayNote(AwayNote note)
    {
        journalShown = Garden.Tracking.Journal.Count;
        var layer = new CanvasLayer { Scale = new Vector2(widget.Dpi, widget.Dpi) };
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiStyle.Panel());
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", LineGap);
        panel.AddChild(column);
        // The title, and how long it was on its line's right, on one baseline.
        var heading = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        heading.AddChild(new Label
        {
            Text = "While you were away",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            LabelSettings = UiStyle.FontTitle(),
        });
        var duration = new Label
        {
            Text = Card.Eta(note.Seconds / GrowthSpeed),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            LabelSettings = UiStyle.FontSmall(),
        };
        heading.AddChild(UiStyle.Padded(duration, 0, UiStyle.BaselineDrop(UiStyle.SemiBold, UiStyle.SizeTitle, UiStyle.Medium, UiStyle.SizeSmall), 0, 0));
        // Then a ✕ as on the windows: the note fades out at once (Jeremy, Nov 13). The rest of the note lets every
        // click through, to the garden or the desktop under it.
        var close = new WindowControl(WindowGlyph.Close) { TooltipText = "Dismiss", SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        heading.AddChild(UiStyle.Padded(close, UiStyle.Space1, UiStyle.Px(-3), UiStyle.Px(-6), 0)); // (into the panel's padding: centred on the title)
        column.AddChild(heading);
        column.AddChild(UiStyle.Gap(UiStyle.Px(6) - 2 * LineGap)); // (6 px under the title)
        // A line a fact, without its full stop; what is left to the Almanac goes last, smaller.
        Label Line(string text, LabelSettings settings) => new()
        {
            Text = text.TrimEnd('.'),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(AwayNoteWidth, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            LabelSettings = settings,
        };
        string? more = null;
        for (int i = 0; i < note.Lines.Count; i++)
        {
            if (note.Lines[i].EndsWith("more in the Almanac.")) more = note.Lines[i];
            // A wildflower discovered is picked out.
            else column.AddChild(Line(note.Lines[i], UiStyle.FontBody(note.Highlighted.Contains(i) ? UiStyle.Accent : UiStyle.Text)));
        }
        if (more != null) column.AddChild(UiStyle.Padded(Line(more, UiStyle.FontSmall()), 0, UiStyle.Px(4) - LineGap, 0, 0)); // (4 px above it)
        layer.AddChild(panel);
        AddChild(layer);

        // Centred above the plant, kept on the screen.
        var size = panel.GetCombinedMinimumSize();
        var (min, _) = Garden.Bounds();
        var above = GetViewport().GetCanvasTransform() * new Vector2(Garden.Core.Position.X, min.Y) / widget.Dpi;
        var screen = GetViewport().GetVisibleRect().Size / widget.Dpi;
        panel.Position = new Vector2(above.X - size.X / 2, above.Y - size.Y - 16)
            .Clamp(new Vector2(8, 8), (screen - size - new Vector2(8, 8)).Max(new Vector2(8, 8)));
        panel.Size = size;
        var tween = CreateTween();
        tween.TweenProperty(panel, "modulate:a", 0.0, UiStyle.MotionNoteFade).SetDelay(AwayNoteShowSeconds);
        tween.TweenCallback(Callable.From(() => { noteCloses.Remove(close); layer.QueueFree(); }));
        noteCloses.Add(close);
        close.Pressed += () =>
        {
            noteCloses.Remove(close);
            tween.Kill();
            UiStyle.Fade(this, panel, 0).TweenCallback(Callable.From(layer.QueueFree));
        };
    }

    // The away notes' ✕s showing: the widget takes clicks over them (the window lets them through elsewhere).
    readonly List<WindowControl> noteCloses = new();

    public bool OverNoteClose(Vector2 point) => noteCloses.Any(c => IsInstanceValid(c) && c.GetGlobalRect().Grow(2).HasPoint(point));

    // A hidden spell shorter than this (growth seconds) gets no note: a glance away from the screen isn't time away.
    const double AwayNoteSeconds = 5 * 60;
    const double AwayNoteShowSeconds = 15;
    static float AwayNoteWidth => UiStyle.Px(360); // its lines wrap at this (at the text size)
    static int LineGap => UiStyle.Px(2); // between its lines

    int toastsShowing;

    // A short note above the plant that fades after a few seconds. Notes showing at once stack upward, and a note
    // near a screen edge is kept on the screen.
    void Toast(string text, Color? colour = null)
    {
        var layer = new CanvasLayer { Scale = new Vector2(widget.Dpi, widget.Dpi) };
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiStyle.NotePanel());
        panel.AddChild(new Label
        {
            Text = text,
            LabelSettings = UiStyle.FontBodyStrong(colour ?? UiStyle.Text),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        layer.AddChild(panel);
        AddChild(layer);

        // Centred above the plant, each note showing above the last, kept on the screen.
        var size = panel.GetCombinedMinimumSize();
        var (min, _) = Garden.Bounds();
        var above = GetViewport().GetCanvasTransform() * new Vector2(Garden.Core.Position.X, min.Y) / widget.Dpi
            - new Vector2(0, (size.Y + UiStyle.Space1) * toastsShowing++);
        var screen = GetViewport().GetVisibleRect().Size / widget.Dpi;
        panel.Position = new Vector2(above.X - size.X / 2, above.Y - size.Y - 16)
            .Clamp(new Vector2(8, 8), (screen - size - new Vector2(8, 8)).Max(new Vector2(8, 8)));
        panel.Size = size;
        var tween = CreateTween();
        tween.TweenProperty(panel, "modulate:a", 0.0, UiStyle.MotionNoteFade).SetDelay(6);
        tween.TweenCallback(Callable.From(() =>
        {
            toastsShowing--;
            layer.QueueFree();
        }));
    }

    // (Mid catch-up, the time not yet grown counts as not yet seen, so the next launch grows it.)
    void Save() => SaveFile.Write(new SaveData(SaveFile.Version, Garden.ToSave(),
        Time.GetUnixTimeFromSystem() - (Garden.CatchingUp ? Garden.CatchUpLeft / GrowthSpeed : 0), widget.PlantScale, widget.IdleFps,
        widget.AmbientOpacity, widget.AmbientScale, widget.AmbientIdleFps, UiStyle.Scale));

    public void SaveAndQuit()
    {
        Save();
        GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Save();
    }

    // Also covers quitting from code (the menu, a screenshot run).
    public override void _ExitTree() => Save();
}

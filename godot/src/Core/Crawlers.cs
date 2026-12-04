namespace SpaceGarden.Core;

// The crawlers (DESIGN.md, Crawlers; step 7b, headless): a 1:1 port of the old TypeScript game's crawlers
// (src/engine/Mechanics/Parts/CrawlerModel.ts, CrawlerCommands/*, data/CrawlerData.ts, GameController.ts). Its per-tick
// numbers (60 ticks a second) are per second here, in Tuning. They walk the links between the main parts (never onto
// fruit), standing at a part between steps; each runs one command at a time and, when it ends, picks the command
// with the lowest score (see Command.Score). A command is a plan of phases (walk a path, loop about a part, stand
// still), each with what happens as it ends. The rules run in the garden's economy steps (see Garden.EconomyStep),
// carrying the time left over from one phase into the next, so a crawler's clock is exact whatever the step; drawing
// (step 7c) eases between steps.

// The kinds of crawler: the base crawler only, for now (7e adds the Chieftain and the Shaman).
public enum CrawlerKind { Crawler, Chieftain, Shaman }

// Every command the crawlers will know, the base ones first. 7b ports Wander, Idle, Eat, Frustrated and Starving; the
// learned jobs (7d) and the Shaman's (7e) are added as classes in Command.All and to a type's Commands.
public enum CommandKind
{
    Wander, Idle, Eat, Frustrated, Starving,
    Research, Power, Breed, Dance, Tend, Ponder, Bless, Buff, Execute, GetExecuted,
}

// Why a crawler died (for tests and, in 7f, the records).
public enum DeathCause { Starved, Pruned, Executed }

// A kind of crawler, as the old CrawlerData: its health when born, its drain against the base crawler's
// (Tuning.CrawlerDrainPerSecond: the old Chieftain's 0.00015 is 0.75 of it), its speed in links a second, the health
// it breeds past (Breed, 7d), how many may live at once (0: any), the commands it knows and the ones it may love.
public sealed record CrawlerType(CrawlerKind Kind)
{
    public double Health { get; init; } = 1;
    public double DrainScale { get; init; } = 1;
    public double Speed { get; init; } = Tuning.CrawlerSpeed;
    public double BreedAbove { get; init; } = Tuning.CrawlerBreedAbove;
    public int MaxCount { get; init; }
    public required CommandKind[] Commands { get; init; }
    public required CommandKind[] Preferences { get; init; }
    // The old commandConfig's repeats.
    public int WanderRepeat { get; init; } = 2;
    public int IdleRepeat { get; init; } = 3;
    public int FrustratedRepeat { get; init; } = 3;
}

public static class CrawlerTypes
{
    // The base crawler (the old 'crawler'): health 1, drain 0.0002 a tick (retuned: Tuning.CrawlerDrainPerSecond),
    // speed 0.01 a tick, breeding past 1.25. Its preference pool starts as Wander only; each job learned (7d) joins it.
    public static readonly CrawlerType Crawler = new(CrawlerKind.Crawler)
    {
        Commands = [CommandKind.Wander, CommandKind.Idle, CommandKind.Eat, CommandKind.Frustrated, CommandKind.Starving],
        Preferences = [CommandKind.Wander],
    };

    public static readonly Dictionary<CrawlerKind, CrawlerType> All = new() { [CrawlerKind.Crawler] = Crawler };
}

// What a crawler is doing within its command: walking a path, looping about the part it stands on (the old idle
// loop: out to Reach and back, at Angle, for drawing), or standing still (grabbing and eating fruit).
public enum PhaseKind { Walk, Loop, Stand }

public sealed class Phase
{
    public PhaseKind Kind;
    // Walk: the parts still to reach, in order (Path[Step] is the next), and its pace (a share of the crawler's speed:
    // a wander's half).
    public List<PlantNode> Path = [];
    public int Step;
    public double Pace = 1;
    // How long it takes (a walk: worked out from its length, in a coarse step) and how long is left.
    public double Seconds, Left;
    // A loop's reach (0.3 to 1, in the old magnitude's units) and heading, for drawing.
    public float Reach, Angle;
    // What happens as it ends.
    public Action? Then;
}

public sealed class Crawler
{
    public readonly int Id;
    public readonly CrawlerType Type;
    public double Health;
    // "Loves to X": lowers that command's score (Command.Love).
    public CommandKind Preference;
    // Reserved for Execute (7e): flagged by the player, final. Saved.
    public bool Flagged;

    // The part it stands on, and while walking the next one and how far along the link it is (0-1). In a coarse step
    // a walk jumps whole, so At stays where it started until it ends.
    public PlantNode At;
    public PlantNode? Next;
    public float Progress;

    public CommandKind Command;
    public Phase? Phase;
    internal readonly Queue<Phase> Plan = new();
    // Repeats left of the current command (Wander's hops, Idle's and Frustrated's loops).
    internal int Repeats;
    // "Frustrated by X" (the card, 7c): what failed, and whether it was a step onto a part that had gone.
    public CommandKind? FrustratedBy;
    public bool FrustratedStepping;

    // The fruit it is walking to (no other crawler takes it), and the one it is carrying (off the plant: lost if it dies).
    public PlantNode? Claimed;
    public PlantNode? Carrying;

    public bool Dead { get; internal set; }
    public DeathCause? Cause { get; internal set; }

    public Crawler(int id, CrawlerType type, PlantNode at, double health, CommandKind preference)
    {
        Id = id;
        Type = type;
        At = at;
        Health = health;
        Preference = preference;
    }

    public double Speed => Type.Speed;

    // The card's Move: the old speed a tick × 1000 (the base crawler's 10).
    public int Move => (int)Math.Round(Speed / Tuning.TicksPerSecond * 1000);
}

// How a command shows (step 7c: the body's tint, the card and the Crawlers list): its colour, from the old
// CrawlerCommandColors and DESIGN.md's command table (Tend's brown and Ponder's deep purple are new), and its name.
public static class CommandLook
{
    public static uint Rgb(CommandKind kind) => kind switch
    {
        CommandKind.Wander => 0x07E000, // green
        CommandKind.Idle => 0x03AA03, // dark green
        CommandKind.Eat => 0x0093FC, // blue
        CommandKind.Frustrated => 0xE02323, // red
        CommandKind.Starving => 0x004296, // dark blue
        CommandKind.Research => 0x9370E0, // purple
        CommandKind.Power => 0xE5E570, // yellow
        CommandKind.Breed => 0x60A3FC, // light blue
        CommandKind.Dance => 0xFFFFD0, // light yellow
        CommandKind.Tend => 0xA0703C, // brown
        CommandKind.Ponder => 0x6A44B8, // deep purple
        CommandKind.Bless or CommandKind.Buff => 0xFFFFFF, // white
        CommandKind.GetExecuted => 0xE02323, // red (DESIGN.md, Decided Dec 4: Execute)
        _ => 0xCCCCCC, // Execute's grey
    };

    public static string Name(CommandKind kind) => kind == CommandKind.GetExecuted ? "Get executed" : kind.ToString();

    // What it's doing, as the card and the list say it: the command's name, or with a cause the old tooltip's "by X"
    // ("Frustrated by Eat"; "Frustrated by Eat (path cut)" when a part on its path was cut).
    public static string Action(Crawler crawler) =>
        crawler.Command == CommandKind.Frustrated && crawler.FrustratedBy is { } by
            ? $"Frustrated by {Name(by)}{(crawler.FrustratedStepping ? " (path cut)" : "")}"
            : Name(crawler.Command);

    // "Loves to Wander".
    public static string Loves(Crawler crawler) => $"Loves to {Name(crawler.Preference)}";
}

// A command, as the old BaseCommand: one object per kind (Command.All), holding no state of its own (that's on the
// crawler), so 7d and 7e add theirs as a class here and a kind in a type's Commands.
public abstract class Command
{
    public abstract CommandKind Kind { get; }
    // Its colour (the body tints to it; 7c), from the old CrawlerCommandColors (see CommandLook).
    public uint Rgb => CommandLook.Rgb(Kind);
    // Lower wins (the old genPriority: a score plus random jitter).
    public abstract double Score(Crawler crawler, Colony colony);
    // Starts the command: fills the crawler's plan.
    public abstract void Start(Crawler crawler, Colony colony);

    // The old jitter: rand × 0.15.
    protected static double Jitter(Colony colony) => colony.Dice.NextDouble() * Tuning.CrawlerScoreJitter;
    // A loved command's score is lower by this much.
    protected static double Love(Crawler crawler, CommandKind kind, double by) => crawler.Preference == kind ? by : 0;

    public static readonly Dictionary<CommandKind, Command> All = new Command[]
    {
        new WanderCommand(), new IdleCommand(), new EatCommand(), new FrustratedCommand(), new StarvingCommand(),
    }.ToDictionary(c => c.Kind);
}

// Wander (green): 1 to wanderRepeat hops to a neighbouring part at random, at half speed. 1 + rand × 0.15, −0.10 loved.
// (The old code's path to "any part but this one" took the first link; DESIGN.md says random hops.)
sealed class WanderCommand : Command
{
    public override CommandKind Kind => CommandKind.Wander;
    public override double Score(Crawler crawler, Colony colony) => 1 + Jitter(colony) - Love(crawler, Kind, Tuning.CrawlerLoveBonus);

    public override void Start(Crawler crawler, Colony colony)
    {
        crawler.Repeats = Math.Max(1, (int)Math.Ceiling(colony.Dice.NextDouble() * crawler.Type.WanderRepeat));
        Hop(crawler, colony);
    }

    static void Hop(Crawler crawler, Colony colony)
    {
        var options = Colony.Walkable(crawler.At).ToList();
        if (options.Count == 0)
        {
            colony.Frustrate(crawler, CommandKind.Wander);
            return;
        }
        var to = options[colony.Dice.Next(options.Count)];
        colony.Walk(crawler, [to], Tuning.CrawlerWanderPace, () =>
        {
            if (--crawler.Repeats > 0) Hop(crawler, colony);
        });
    }
}

// Idle (dark green): 1 to idleRepeat loops about the part, at half speed. 1 + rand × 0.15.
sealed class IdleCommand : Command
{
    public override CommandKind Kind => CommandKind.Idle;
    public override double Score(Crawler crawler, Colony colony) => 1 + Jitter(colony);

    public override void Start(Crawler crawler, Colony colony)
    {
        crawler.Repeats = Math.Max(1, (int)Math.Ceiling(colony.Dice.NextDouble() * crawler.Type.IdleRepeat));
        Next(crawler, colony);
    }

    static void Next(Crawler crawler, Colony colony) => colony.Loop(crawler, Tuning.CrawlerIdlePace, () =>
    {
        if (--crawler.Repeats > 0) Next(crawler, colony);
    });
}

// Frustrated (red): set only by a failed path or a vanished target; frustratedRepeat loops at full speed. Scores 20.
sealed class FrustratedCommand : Command
{
    public override CommandKind Kind => CommandKind.Frustrated;
    public override double Score(Crawler crawler, Colony colony) => Tuning.CrawlerNotNow;

    public override void Start(Crawler crawler, Colony colony)
    {
        crawler.Repeats = crawler.Type.FrustratedRepeat;
        Next(crawler, colony);
    }

    static void Next(Crawler crawler, Colony colony) => colony.Loop(crawler, 1, () =>
    {
        if (--crawler.Repeats > 0) Next(crawler, colony);
    });
}

// Eat (blue): health ÷ 2 below EatBelow health, else 20. Walks to the nearest part bearing a ripe Berry (any part, not
// only Homes: DESIGN.md, Decided Dec 4), claiming one there as it sets off; grabs it (GrabSeconds: it leaves the plant,
// freeing its slot), eats it (EatSeconds) and gains the fruit's power × EatRatio. No path: Starving.
sealed class EatCommand : Command
{
    public override CommandKind Kind => CommandKind.Eat;
    public override double Score(Crawler crawler, Colony colony) =>
        crawler.Health < Tuning.CrawlerEatBelow ? crawler.Health / 2 : Tuning.CrawlerNotNow;

    public override void Start(Crawler crawler, Colony colony)
    {
        if (Colony.HasFood(crawler.At))
        {
            EatHere(crawler, colony);
            return;
        }
        if (colony.FindPath(crawler.At, Colony.HasFood) is not { } path)
        {
            colony.SetCommand(crawler, CommandKind.Starving);
            return;
        }
        colony.Claim(crawler, Colony.Harvest(path[^1], colony.Dice));
        colony.Walk(crawler, path, 1, () => EatHere(crawler, colony));
    }

    static void EatHere(Crawler crawler, Colony colony)
    {
        var fruit = crawler.Claimed ?? Colony.Harvest(crawler.At, colony.Dice);
        if (fruit == null || fruit.Removed)
        {
            colony.Frustrate(crawler, CommandKind.Eat);
            return;
        }
        colony.Claim(crawler, fruit);
        colony.Grab(crawler, fruit);
        colony.Stand(crawler, Tuning.CrawlerGrabSeconds, () => colony.Stand(crawler, Tuning.CrawlerEatSeconds, () => colony.Eat(crawler)));
    }
}

// Starving (dark blue): set only when Eat finds no food. Walks to the nearest part that bears Berries and loops there
// once (or loops where it is, with no path), then picks again (Eat, while it's hungry). Scores 20.
sealed class StarvingCommand : Command
{
    public override CommandKind Kind => CommandKind.Starving;
    public override double Score(Crawler crawler, Colony colony) => Tuning.CrawlerNotNow;

    public override void Start(Crawler crawler, Colony colony)
    {
        var path = colony.FindPath(crawler.At, Colony.BearsFood);
        if (path is { Count: > 0 }) colony.Walk(crawler, path, 1, () => colony.Loop(crawler, 1, null));
        else colony.Loop(crawler, 1, null);
    }
}

// The garden's crawlers and their rules (the old GameController's crawler half). The garden owns one and calls Update
// each economy step; its dice are its own, so tests can seed them and the garden's own dice don't move.
public sealed class Colony
{
    readonly Garden garden;
    public Random Dice;
    public readonly List<Crawler> Crawlers = new();
    int nextId;

    // Coarse: a catch-up's step (DESIGN.md, Crawlers > Save and catch-up). A walk resolves whole, its time worked out
    // from its length, the crawler standing where it set off until it arrives; everything else (scores, claims,
    // loops, grabbing and eating, the health drain) runs as in the fine step.
    bool coarse;
    public bool Coarse
    {
        get => coarse;
        set
        {
            if (coarse == value) return;
            coarse = value;
            foreach (var c in Crawlers)
                if (c.Phase is { Kind: PhaseKind.Walk } walk) Rewalk(c, walk);
        }
    }

    // The base crawler's health drain a second (Tuning's; the food-gate sim tries others).
    public double DrainPerSecond = Tuning.CrawlerDrainPerSecond;

    // Seconds of crawler time run (the colony's clock).
    public double Time { get; private set; }

    // For drawing (step 7c): told each time a crawler's pose may have changed within a step (a phase begun, a link
    // walked, a phase run to its end or to the step's end), with the colony time it happened at. The view keeps these
    // as keyframes and eases between them a step behind, so bodies move smoothly though the rules run in steps.
    public Action<Crawler, double>? Moved;
    // Totals, for tests and the sim (7f takes them into Tracking).
    public int Born, Eaten;
    public readonly Dictionary<DeathCause, int> Deaths = new();
    public int Died => Deaths.Values.Sum();

    public Colony(Garden garden, Random dice)
    {
        this.garden = garden;
        Dice = dice;
    }

    // ==== LIFE ==== \\

    // A new crawler at a part (born at a Home), starting on Idle; its preference rolled from its type's pool.
    public Crawler Spawn(PlantNode at, CrawlerType? type = null, double? health = null, CommandKind? preference = null)
    {
        type ??= CrawlerTypes.Crawler;
        var crawler = new Crawler(nextId++, type, at, health ?? type.Health,
            preference ?? type.Preferences[Dice.Next(type.Preferences.Length)]);
        Crawlers.Add(crawler);
        Born++;
        SetCommand(crawler, CommandKind.Idle);
        return crawler;
    }

    // A Home finished growing: a crawler is born there if there are fewer crawlers than Homes (Jeremy, Dec 4: this
    // replaced the old rule, a Home's new fruit). A dead one is not replaced otherwise.
    internal void HomeBuilt(PlantNode home)
    {
        if (Crawlers.Count < garden.Nodes.Count(n => n.Spec.Kind == NodeKind.Home)) Spawn(home);
    }

    public void Kill(Crawler crawler, DeathCause cause)
    {
        if (crawler.Dead) return;
        crawler.Dead = true;
        crawler.Cause = cause;
        Unclaim(crawler);
        crawler.Carrying = null; // lost with it
        crawler.Phase = null;
        crawler.Plan.Clear();
        Crawlers.Remove(crawler);
        Deaths[cause] = Deaths.GetValueOrDefault(cause) + 1;
    }

    // Parts left the garden (a prune, or a wildflower ending): a crawler standing on one, or whose next step is one,
    // dies (the old removeNode), and what it carried is lost.
    internal void Removed(HashSet<PlantNode> gone)
    {
        for (int i = Crawlers.Count - 1; i >= 0; i--)
        {
            var c = Crawlers[i];
            if (gone.Contains(c.At) || (c.Next != null && gone.Contains(c.Next))) Kill(c, DeathCause.Pruned);
        }
    }

    // One step of the crawlers' lives, as the old updateCrawler: a crawler at 0 health or less dies; one past its
    // breeding health halves it and a child is born beside it (never without Breed: see Tuning.CrawlerBreedAbove); then
    // it drains and carries on with its command, picking the next as one ends.
    public void Update(double seconds)
    {
        Time += seconds;
        for (int i = 0; i < Crawlers.Count; i++)
        {
            var c = Crawlers[i];
            if (c.Health <= 0)
            {
                Kill(c, DeathCause.Starved);
                i--;
                continue;
            }
            if (c.Health > c.Type.BreedAbove)
            {
                c.Health /= 2;
                Spawn(c.At, health: c.Health);
            }
            c.Health -= DrainPerSecond * c.Type.DrainScale * seconds;
            Advance(c, seconds);
        }
    }

    // Runs a crawler's plan for this long: phase after phase, the time one leaves over going to the next, and the next
    // command picked as one ends.
    void Advance(Crawler c, double dt)
    {
        int starts = 0;
        while (dt > 1e-9 && !c.Dead)
        {
            if (c.Phase == null)
            {
                if (c.Plan.Count > 0)
                {
                    Begin(c, c.Plan.Dequeue());
                    Moved?.Invoke(c, Time - dt);
                }
                else if (++starts > 20) break; // (a command that takes no time, again and again: never, but safe)
                else SelectNext(c);
                continue;
            }
            dt = Run(c, c.Phase, dt);
            if (!c.Dead) Moved?.Invoke(c, Time - dt);
        }
    }

    // The command with the lowest score (ties: the first in the type's list) starts.
    void SelectNext(Crawler c)
    {
        CommandKind best = c.Type.Commands[0];
        double bestScore = double.MaxValue;
        foreach (var kind in c.Type.Commands)
        {
            double score = Command.All[kind].Score(c, this);
            if (score < bestScore)
            {
                best = kind;
                bestScore = score;
            }
        }
        SetCommand(c, best);
    }

    // Starts a command now, dropping what's left of the last (and its claim).
    public void SetCommand(Crawler c, CommandKind kind)
    {
        c.Plan.Clear();
        c.Phase = null;
        c.Next = null;
        c.Progress = 0;
        Unclaim(c);
        if (kind != CommandKind.Frustrated) c.FrustratedBy = null;
        c.Command = kind;
        Command.All[kind].Start(c, this);
    }

    internal void Frustrate(Crawler c, CommandKind by, bool stepping = false)
    {
        c.Carrying = null;
        SetCommand(c, CommandKind.Frustrated);
        c.FrustratedBy = by;
        c.FrustratedStepping = stepping;
    }

    // ==== PHASES ==== \\

    internal void Walk(Crawler c, List<PlantNode> path, double pace, Action? then) =>
        c.Plan.Enqueue(new Phase { Kind = PhaseKind.Walk, Path = path, Pace = pace, Then = then });

    // One idle loop about the part it stands on (the old startIdleLoop and updateIdle): out to a reach of 0.3 to 1 and
    // back, at speed × pace × LoopScale ÷ the part's radius a second, so it takes longer about a bigger part.
    internal void Loop(Crawler c, double pace, Action? then)
    {
        float reach = 0.3f + 0.7f * (float)Dice.NextDouble();
        float angle = (float)(Dice.NextDouble() * Math.Tau - Math.PI);
        c.Plan.Enqueue(new Phase { Kind = PhaseKind.Loop, Pace = pace, Reach = reach, Angle = angle, Then = then });
    }

    internal void Stand(Crawler c, double seconds, Action? then) =>
        c.Plan.Enqueue(new Phase { Kind = PhaseKind.Stand, Seconds = seconds, Then = then });

    public static double LoopSeconds(Crawler c, PlantNode at, double pace, float reach) =>
        2 * reach * at.Spec.Radius / (Tuning.CrawlerLoopScale * c.Speed * pace);

    void Begin(Crawler c, Phase phase)
    {
        c.Phase = phase;
        switch (phase.Kind)
        {
            case PhaseKind.Walk:
                phase.Step = 0;
                c.Progress = 0;
                if (phase.Path.Count == 0) phase.Left = phase.Seconds = 0;
                else if (coarse)
                {
                    c.Next = null;
                    phase.Left = phase.Seconds = phase.Path.Count / (c.Speed * phase.Pace);
                }
                else StepTo(c, phase);
                break;
            case PhaseKind.Loop:
                phase.Left = phase.Seconds = LoopSeconds(c, c.At, phase.Pace, phase.Reach);
                break;
            default:
                phase.Left = phase.Seconds;
                break;
        }
    }

    // Spends up to dt on the phase; returns the time left over once it ends (0 while it goes on).
    double Run(Crawler c, Phase phase, double dt)
    {
        if (phase.Kind == PhaseKind.Walk && !coarse && phase.Path.Count > 0)
        {
            // Link by link, at speed × pace links a second (the old updatePath).
            double rate = c.Speed * phase.Pace;
            double need = (1 - c.Progress) / rate;
            if (dt < need)
            {
                c.Progress += (float)(dt * rate);
                return 0;
            }
            dt -= need;
            c.At = c.Next!;
            c.Progress = 0;
            if (++phase.Step >= phase.Path.Count)
            {
                c.Next = null;
                End(c, phase);
                return dt;
            }
            StepTo(c, phase);
            return dt;
        }
        if (dt < phase.Left)
        {
            phase.Left -= dt;
            return 0;
        }
        dt -= phase.Left;
        phase.Left = 0;
        if (phase.Kind == PhaseKind.Walk && phase.Path.Count > 0)
        {
            // A coarse walk arrives whole; one that crossed a part gone meanwhile stops short of it, frustrated.
            int gone = phase.Path.FindIndex(n => n.Removed);
            if (gone >= 0)
            {
                if (gone > 0) c.At = phase.Path[gone - 1];
                Frustrate(c, c.Command, stepping: true);
                return dt;
            }
            c.At = phase.Path[^1];
        }
        End(c, phase);
        return dt;
    }

    // The next link of a walk (the old startNextStep): a part gone since the path was found frustrates it, and what it
    // carried is dropped.
    void StepTo(Crawler c, Phase phase)
    {
        var next = phase.Path[phase.Step];
        if (next.Removed)
        {
            c.Next = null;
            Frustrate(c, c.Command, stepping: true);
            return;
        }
        c.Next = next;
    }

    void End(Crawler c, Phase phase)
    {
        c.Phase = null;
        phase.Then?.Invoke();
    }

    // A walk under way as the step changes between fine and coarse: a coarse walk's time spent becomes links walked,
    // and a fine walk's links left become time.
    void Rewalk(Crawler c, Phase walk)
    {
        if (walk.Path.Count == 0) return;
        double rate = c.Speed * walk.Pace;
        if (coarse)
        {
            walk.Path = walk.Path.GetRange(walk.Step, walk.Path.Count - walk.Step);
            walk.Step = 0;
            walk.Left = walk.Seconds = (walk.Path.Count - c.Progress) / rate;
            c.Next = null;
        }
        else
        {
            double walked = walk.Path.Count - walk.Left * rate;
            int hops = Math.Clamp((int)Math.Floor(walked), 0, walk.Path.Count - 1);
            if (hops > 0 && !walk.Path[hops - 1].Removed) c.At = walk.Path[hops - 1];
            walk.Step = hops;
            c.Progress = (float)Math.Clamp(walked - hops, 0, 0.999);
            StepTo(c, walk);
        }
    }

    // ==== FOOD ==== \\

    // A fruit a crawler can take: a Berry more than RipeFill full (the old FRUIT_THRESHOLD), not claimed, still on the plant.
    public static bool Ripe(PlantNode fruit) =>
        fruit.Spec.Kind == NodeKind.Berries && fruit.Fill > (float)Tuning.CrawlerRipeFill && fruit.ClaimedBy == null && !fruit.Removed;

    // A part bearing Berries (a Home, a Lumber Grove), and one with a ripe Berry now.
    public static bool BearsFood(PlantNode node) => node.Spec.Fruit == NodeKind.Berries;
    public static bool HasFood(PlantNode node) => BearsFood(node) && node.Fruits.Any(Ripe);

    // A ripe Berry on this part, at random (the old harvestFruit), or null.
    internal static PlantNode? Harvest(PlantNode node, Random dice)
    {
        int ripe = node.Fruits.Count(Ripe);
        if (ripe == 0) return null;
        int pick = dice.Next(ripe);
        foreach (var fruit in node.Fruits)
            if (Ripe(fruit) && pick-- == 0) return fruit;
        return null;
    }

    internal void Claim(Crawler c, PlantNode? fruit)
    {
        if (fruit == null || c.Claimed == fruit) return;
        if (c.Claimed != null || fruit.ClaimedBy != null || fruit.Removed) return;
        c.Claimed = fruit;
        fruit.ClaimedBy = c;
    }

    void Unclaim(Crawler c)
    {
        if (c.Claimed is { } fruit && fruit.ClaimedBy == c) fruit.ClaimedBy = null;
        c.Claimed = null;
    }

    // It takes the fruit off the plant (its slot frees, so growth blobs can start another) and carries it.
    internal void Grab(Crawler c, PlantNode fruit)
    {
        garden.TakeFruit(fruit);
        c.Carrying = fruit;
    }

    // It eats what it carries: the fruit's power × EatRatio, and the fruit is used up (its +10% gone until it regrows).
    internal void Eat(Crawler c)
    {
        Unclaim(c);
        if (c.Carrying is not { } fruit) return;
        c.Health += fruit.Power * Tuning.CrawlerEatRatio;
        c.Carrying = null;
        Eaten++;
    }

    // ==== PATHS ==== \\

    // The parts a crawler can step to from here: the main parts it links to (never fruit).
    public static IEnumerable<PlantNode> Walkable(PlantNode node)
    {
        if (node.Parent != null) yield return node.Parent;
        foreach (var b in node.Branches) yield return b;
    }

    readonly Queue<PlantNode> open = new();
    readonly Dictionary<PlantNode, PlantNode?> cameFrom = new();

    // The nearest part, by links, that meets the condition: the path to it (from the next part on), empty if this one
    // does, or null if none can be reached. The garden is a tree of equal links, so a breadth-first search finds what
    // the old A* did.
    public List<PlantNode>? FindPath(PlantNode from, Func<PlantNode, bool> goal)
    {
        if (goal(from)) return [];
        open.Clear();
        cameFrom.Clear();
        open.Enqueue(from);
        cameFrom[from] = null;
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            foreach (var next in Walkable(at))
            {
                if (cameFrom.ContainsKey(next)) continue;
                cameFrom[next] = at;
                if (goal(next))
                {
                    var path = new List<PlantNode>();
                    for (var n = next; n != from; n = cameFrom[n]!) path.Add(n);
                    path.Reverse();
                    return path;
                }
                open.Enqueue(next);
            }
        }
        return null;
    }

    // ==== SAVES ==== \\

    public List<CrawlerSave> ToSave() =>
        Crawlers.Select(c => new CrawlerSave(c.Type.Kind, c.Preference, c.Health, c.At.Id, c.Flagged)).ToList();

    // A loaded crawler starts on Idle where it stood (its command and anything it carried aren't saved).
    internal void Load(CrawlerSave save, PlantNode at)
    {
        var type = CrawlerTypes.All.GetValueOrDefault(save.Type, CrawlerTypes.Crawler);
        var crawler = new Crawler(nextId++, type, at, save.Health, save.Preference) { Flagged = save.Flagged };
        Crawlers.Add(crawler);
        SetCommand(crawler, CommandKind.Idle);
    }
}

// A crawler as saved (the old ICrawlerSave, plus the flag reserved for Execute): its type, preference, health and the
// part it stands on (the part's saved id).
public sealed record CrawlerSave(CrawlerKind Type, CommandKind Preference, double Health, int Node, bool Flagged = false);

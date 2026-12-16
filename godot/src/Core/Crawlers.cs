namespace SpaceGarden.Core;

// The crawlers (DESIGN.md, Crawlers; step 7b, headless): a 1:1 port of the old TypeScript game's crawlers
// (src/engine/Mechanics/Parts/CrawlerModel.ts, CrawlerCommands/*, data/CrawlerData.ts, GameController.ts). Its per-tick
// numbers (60 ticks a second) are per second here, in Tuning. They walk the links between the main parts (never onto
// fruit), standing at a part between steps; each runs one command at a time and, when it ends, rolls the next in
// proportion to the commands' weights (see Command.Weight; Jeremy, Dec 5), or eats if it's hungry. A command is a plan of phases (walk a path, loop about a part, stand
// still), each with what happens as it ends. The rules run in the garden's economy steps (see Garden.EconomyStep),
// carrying the time left over from one phase into the next, so a crawler's clock is exact whatever the step; drawing
// (step 7c) eases between steps.

// The kinds of crawler: the base crawler, and the Elite and the Shaman (7e) once their skill nodes are owned.
public enum CrawlerKind { Crawler, Elite, Shaman }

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
// (Tuning.CrawlerDrainPerSecond: the old Elite's 0.00015 is 0.75 of it), its speed in links a second, the health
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
    // Whether the jobs the colony learns (7d) join its commands and its preference pool (the Shaman's are its own, 7e).
    public bool LearnsJobs { get; init; } = true;
    // Jobs it never learns (the Elite's Breed, 7e).
    public CommandKind[] NeverLearns { get; init; } = [];
    // Its name in running text ("a crawler", "the Shaman"), and its Codex entry's words (step 7f).
    public string Name => Kind == CrawlerKind.Crawler ? "crawler" : Kind.ToString();
    public string Description { get; init; } = "";
}

public static class CrawlerTypes
{
    // The base crawler (the old 'crawler'): health 1, drain 0.0002 a tick (retuned: Tuning.CrawlerDrainPerSecond),
    // speed 0.01 a tick, breeding past 1.25. Its preference pool starts as Wander only; each job learned joins it, as its
    // command joins Commands (see Colony.Learn).
    public static readonly CrawlerType Crawler = new(CrawlerKind.Crawler)
    {
        Commands = [CommandKind.Wander, CommandKind.Idle, CommandKind.Eat, CommandKind.Frustrated, CommandKind.Starving],
        Preferences = [CommandKind.Wander],
        Description = "Born at a Home. Eats Berries, and earns wisdom for the skill map while it lives. Works the jobs "
            + "the colony has learned, and loves one of them. Dies if it can't find food.",
    };

    // The Elite (7e; the old 'chieftain', a stat variant): 1.5 health, 0.75 of the drain, 1.5 the speed, one at most
    // (+1 with Extra Elite: Colony.MaxCount). It learns every job but Breed (Jeremy, Dec 10).
    public static readonly CrawlerType Elite = Crawler with
    {
        Kind = CrawlerKind.Elite,
        Health = Tuning.EliteTypeHealth, DrainScale = Tuning.EliteTypeDrain, Speed = Tuning.CrawlerSpeed * Tuning.EliteTypeSpeed,
        MaxCount = 1, NeverLearns = [CommandKind.Breed],
        Description = "A stronger crawler: half again the health and speed, and hungry at three quarters of the rate. "
            + "It can't learn Breed. One at a time, two with Extra Elite.",
    };

    // The Shaman (7e; the old 'shaman'): 0.65 of the drain, 0.7 the speed, one at most (+1 with Extra Shaman), never
    // breeding. Its commands are its own: the base ones and Bless, then Buff and Execute once their nodes are owned
    // (Colony.CommandsOf); it may love Wander or Bless, or Buff once owned (the old preferenceList). The old wander and
    // idle repeat once.
    public static readonly CrawlerType Shaman = new(CrawlerKind.Shaman)
    {
        DrainScale = Tuning.ShamanDrain, Speed = Tuning.CrawlerSpeed * Tuning.ShamanSpeed, BreedAbove = 10, MaxCount = 1,
        Commands = [CommandKind.Wander, CommandKind.Idle, CommandKind.Eat, CommandKind.Frustrated, CommandKind.Starving, CommandKind.Bless],
        Preferences = [CommandKind.Wander, CommandKind.Bless],
        WanderRepeat = 1, IdleRepeat = 1, LearnsJobs = false,
        Description = "A slow, long-lived crawler that works for the others: it blesses crawlers near it with speed, and "
            + "with its skills buffs parts and executes the crawlers you flag. It never breeds. One at a time, two with "
            + "Extra Shaman.",
    };

    public static readonly Dictionary<CrawlerKind, CrawlerType> All = new()
    {
        [CrawlerKind.Crawler] = Crawler, [CrawlerKind.Elite] = Elite, [CrawlerKind.Shaman] = Shaman,
    };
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
    // A loop drawn as a slow spiral out and back in, one turn, rather than a line out and back (Tend's).
    public bool Spiral;
    // A stand that uses up the fruit carried (eating it, or handing it over: drawn shrinking to nothing).
    public bool UsesUp;
    // What happens as it ends.
    public Action? Then;
}

public sealed class Crawler
{
    public readonly int Id;
    public readonly CrawlerType Type;
    public double Health;
    // "Loves to X": that command's weight is CrawlerLoveFactor times as much (Command.Love).
    public CommandKind Preference;
    // A Breed ended past its breeding health: the colony's rule halves it and a child is born, next step (only a Breed
    // breeds; Jeremy, Dec 10). Not saved.
    public bool BreedDue;
    // Flagged by the player for Execute (7e): final, saved. A Shaman then seeks it (Colony.Flag).
    public bool Flagged;
    // The Shaman coming to execute it (it trembles in place, GetExecuted, while that Shaman is on its way), and for a
    // Shaman, the crawler it's after. Not saved: a loaded flagged crawler is sought again.
    public Crawler? Executioner, Victim;
    // Executed: its health is −100 and the colony's rule kills it, next step (as the old code). Not saved.
    public bool ExecuteDue;
    // Bless (7e): seconds of it left, and how much faster it is meanwhile (+25%, +35% with Bless II). Not saved.
    public double Blessed, BlessBonus;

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

    // Its speed in links a second: its type's, × the colony's Speed skills (and Elite Speed: Colony.SpeedScaleOf, kept
    // up to date by the colony), × a Shaman's blessing while it lasts, × CarryScale while it carries a fruit (Jeremy,
    // Dec 16: carrying slows it, Strong backs makes up for it; Colony.CarryScale, kept up to date by the colony).
    public double SpeedScale = 1, CarryScale = 1;
    public double Speed => Type.Speed * SpeedScale * (Blessed > 0 ? 1 + BlessBonus : 1) * (Carrying != null ? CarryScale : 1);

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
        CommandKind.Ponder => 0xD26FD8, // pink-purple (Jeremy, playtest 3; was deep purple 0x6A44B8)
        CommandKind.Bless or CommandKind.Buff => 0xFFFFFF, // white
        CommandKind.GetExecuted => 0xE02323, // red (DESIGN.md, Decided Dec 4: Execute)
        _ => 0xCCCCCC, // Execute's grey
    };

    // (Power shows as "Charge": Jeremy, playtest 3, Dec 15.)
    public static string Name(CommandKind kind) => kind switch
    {
        CommandKind.GetExecuted => "Get executed",
        CommandKind.Power => "Charge",
        _ => kind.ToString(),
    };

    // What it's doing, as the card and the list say it: the command's name, or with a cause the old tooltip's "by X"
    // ("Frustrated by Eat"; "Frustrated by Eat (path cut)" when a part on its path was cut).
    // A Shaman executing itself says "Sepuku" (Jeremy, playtest 3, Dec 14, his spelling).
    public static string Action(Crawler crawler) =>
        crawler.Command == CommandKind.Frustrated && crawler.FrustratedBy is { } by
            ? $"Frustrated by {Name(by)}{(crawler.FrustratedStepping ? " (path cut)" : "")}"
            : crawler.Command == CommandKind.GetExecuted && Colony.SelfExecutes(crawler) ? "Sepuku"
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
    // How likely it is to be picked next: its share of the total of the weights (0: never). Replaced the old
    // genPriority's lowest-score-wins (Jeremy, Dec 5).
    public abstract double Weight(Crawler crawler, Colony colony);
    // Starts the command: fills the crawler's plan.
    public abstract void Start(Crawler crawler, Colony colony);

    // A loved command's weight is multiplied by this.
    protected static double Love(Crawler crawler, Colony colony, CommandKind kind) => crawler.Preference == kind ? colony.LoveFactor : 1;

    public static readonly Dictionary<CommandKind, Command> All = new Command[]
    {
        new WanderCommand(), new IdleCommand(), new EatCommand(), new FrustratedCommand(), new StarvingCommand(),
        new ResearchCommand(), new PowerCommand(), new BreedCommand(), new DanceCommand(), new TendCommand(),
        new PonderCommand(), new BlessCommand(), new BuffCommand(), new ExecuteCommand(), new GetExecutedCommand(),
    }.ToDictionary(c => c.Kind);
}

// Wander (green): 1 to wanderRepeat hops to a neighbouring part at random, at half speed. Weight 10 (×2 loved).
// (The old code's path to "any part but this one" took the first link; DESIGN.md says random hops.)
sealed class WanderCommand : Command
{
    public override CommandKind Kind => CommandKind.Wander;
    public override double Weight(Crawler crawler, Colony colony) => colony.WanderWeight * Love(crawler, colony, Kind);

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

// Idle (dark green): 1 to idleRepeat loops about the part, at half speed. Weight 10 (×2 loved, should it ever be).
sealed class IdleCommand : Command
{
    public override CommandKind Kind => CommandKind.Idle;
    public override double Weight(Crawler crawler, Colony colony) => colony.IdleWeight * Love(crawler, colony, Kind);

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

// Frustrated (red): set only by a failed path or a vanished target; frustratedRepeat loops at full speed. Never rolled.
sealed class FrustratedCommand : Command
{
    public override CommandKind Kind => CommandKind.Frustrated;
    public override double Weight(Crawler crawler, Colony colony) => 0;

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

// Eat (blue): never rolled; a crawler below EatBelow health always eats (Colony.SelectNext; Jeremy, Dec 5). Walks to the nearest part bearing a ripe Berry (any part, not
// only Homes: DESIGN.md, Decided Dec 4), claiming one there as it sets off; grabs it (GrabSeconds: it leaves the plant,
// freeing its slot), eats it (EatSeconds) and gains the fruit's power × EatRatio; then eats on there while it can (Jeremy,
// Dec 10: until no unclaimed Berry is left or it is past full health). No path: Starving. Below EatBelow: half full health.
sealed class EatCommand : Command
{
    public override CommandKind Kind => CommandKind.Eat;
    public override double Weight(Crawler crawler, Colony colony) => 0;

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
        colony.Stand(crawler, Tuning.CrawlerGrabSeconds, () => colony.Stand(crawler, Tuning.CrawlerEatSeconds, () =>
        {
            colony.Eat(crawler);
            // (Jeremy, Dec 10) It eats on at this part, Berry after Berry, until none unclaimed is left here or it is
            // past its full health.
            if (crawler.Health <= colony.MaxHealth(crawler.Type) && Colony.HasFood(crawler.At)) EatHere(crawler, colony);
        }, usesUp: true));
    }
}

// The carrying jobs (step 7d), as the old ResearchCommand and PowerCommand: walk to the nearest part bearing a ripe
// fruit of its kind, claiming one there as it sets off; grab it (GrabSeconds: it leaves the plant, so its part loses
// its +10% until another grows); carry it to the nearest part it may be delivered to; hand it over
// (CrawlerDeliverSeconds) and deliver. No fruit in reach: Frustrated. Whatever cuts the carry short (a death, a path
// cut, no place to take it) loses the fruit.
abstract class CarryCommand : Command
{
    // The fruit it carries.
    protected abstract NodeKind Fruit { get; }
    // Where it takes it, from where it stands (null: nowhere).
    protected abstract PlantNode? Destination(Crawler crawler, Colony colony);
    // What the fruit gives there.
    protected abstract void Deliver(Crawler crawler, Colony colony, PlantNode fruit);
    // With nowhere to take it, it hands it over where it stands (Power's old cancelPath) rather than losing it.
    protected virtual bool DeliverWhereItStands => false;

    public override void Start(Crawler crawler, Colony colony)
    {
        bool bears(PlantNode n) => Colony.HasRipe(n, Fruit);
        if (bears(crawler.At))
        {
            Harvest(crawler, colony);
            return;
        }
        if (colony.FindPath(crawler.At, bears) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Claim(crawler, Colony.Harvest(path[^1], Fruit, colony.Dice));
        colony.Walk(crawler, path, 1, () => Harvest(crawler, colony));
    }

    void Harvest(Crawler crawler, Colony colony)
    {
        var fruit = crawler.Claimed ?? Colony.Harvest(crawler.At, Fruit, colony.Dice);
        if (fruit == null || fruit.Removed)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Claim(crawler, fruit);
        colony.Grab(crawler, fruit);
        colony.Stand(crawler, Tuning.CrawlerGrabSeconds, () => Carry(crawler, colony));
    }

    void Carry(Crawler crawler, Colony colony)
    {
        var to = Destination(crawler, colony);
        if (to == crawler.At)
        {
            HandOver(crawler, colony);
            return;
        }
        if (to != null && colony.FindPath(crawler.At, n => n == to) is { } path) colony.Walk(crawler, path, 1, () => HandOver(crawler, colony));
        else if (DeliverWhereItStands) HandOver(crawler, colony);
        else colony.Frustrate(crawler, Kind);
    }

    void HandOver(Crawler crawler, Colony colony) => colony.Stand(crawler, Tuning.CrawlerDeliverSeconds, () =>
    {
        if (colony.UseUp(crawler) is { } fruit) Deliver(crawler, colony, fruit);
    }, usesUp: true);
}

// Research (purple; the Librarians): weight 30 × the share of the Notes the garden's parts can hold that are ripe (×2
// loved; 0 with none ripe). Carries a Note to the core: its power × ResearchRatio as genes, to the core's gene balance
// only (DESIGN.md, Decided Dec 4), counted as any gene reaching the core is. (The old one carried it to the Bloomling and
// ran only while there was one; here it goes to the core, which is always there.)
sealed class ResearchCommand : CarryCommand
{
    public override CommandKind Kind => CommandKind.Research;
    protected override NodeKind Fruit => NodeKind.Research;

    public override double Weight(Crawler crawler, Colony colony)
    {
        int ripe = 0, holds = 0;
        foreach (var node in colony.Garden.Nodes)
        {
            if (node.Spec.IsFruit || node.Spec.Fruit != NodeKind.Research) continue;
            holds += node.MaxFruits;
            foreach (var fruit in node.Fruits)
                if (Colony.Ripe(fruit, NodeKind.Research)) ripe++;
        }
        return Tuning.CrawlerResearchWeight * Math.Min(1, (double)ripe / Math.Max(1, holds)) * Love(crawler, colony, Kind);
    }

    protected override PlantNode? Destination(Crawler crawler, Colony colony) => colony.Garden.Core;

    protected override void Deliver(Crawler crawler, Colony colony, PlantNode fruit)
    {
        double genes = fruit.Power * colony.NoteRatio;
        colony.Garden.Deliver(genes);
        colony.GenesCarried += genes;
        colony.Researched++;
        if (colony.Owns(Skill.Learning)) colony.EarnLearning(Tuning.SkillLearningWisdom); // (Learning, Dec 16)
    }
}

// Power (yellow; the Wattkeepers; Jeremy, Dec 6, replacing Dec 5's carrying to low parts): needs a ripe Watts somewhere
// (else weight 0); weight 60 × the share of the parts it may charge (any a Buffer's buff could raise, or a Buffer) not
// charged now (×3 loved). It carries the Watts to the nearest of those not charged (worked out again once grabbed) and
// charges it: the Watts' power × PowerRatio (1) goes in, and for 4 minutes the part holds, draws and works up to 130% of
// its store (see Garden.Charged). With no target left by then, it hands the power over where it stands (charging it
// if it can be).
sealed class PowerCommand : CarryCommand
{
    public override CommandKind Kind => CommandKind.Power;
    protected override NodeKind Fruit => NodeKind.Watts;
    protected override bool DeliverWhereItStands => true;

    // A part a Wattkeeper may charge (Jeremy, Dec 6): any a Buffer's buff could raise, or a Buffer, not charged now.
    // Never a Pulsar: a charge breaks its burst (Jeremy, playtest 3, Dec 13).
    internal static bool Chargeable(PlantNode node) => !node.Spec.IsFruit && node.Spec.Kind != NodeKind.Pulsar
        && (node.Spec.TakesBuffs || node.Spec.Kind == NodeKind.Buffer);
    static bool Uncharged(PlantNode node) => Chargeable(node) && node.Charge <= 0;

    // Where a Watts would go from here: the nearest part not charged.
    internal static PlantNode? Target(PlantNode from, Colony colony) => colony.FindNearest(from, Uncharged);

    public override double Weight(Crawler crawler, Colony colony)
    {
        var nodes = colony.Garden.Nodes;
        if (!nodes.Any(n => Colony.Ripe(n, NodeKind.Watts))) return 0;
        int all = nodes.Count(Chargeable);
        if (all == 0) return 0;
        return Tuning.CrawlerPowerPull * nodes.Count(Uncharged) / all * Love(crawler, colony, Kind);
    }

    protected override PlantNode? Destination(Crawler crawler, Colony colony) => Target(crawler.At, colony);

    protected override void Deliver(Crawler crawler, Colony colony, PlantNode fruit)
    {
        double power = fruit.Power * colony.PowerRatio;
        crawler.At.Power += (float)power;
        if (Chargeable(crawler.At))
        {
            crawler.At.Charge = colony.ChargeSeconds;
            crawler.At.ChargeBonus = colony.ChargeBonusNow;
        }
        colony.PowerCarried += power;
        colony.Powered++;
    }
}

// Breed (light blue; the Handmaidens), after the old BreedCommand (Jeremy, Dec 5): weight CrawlerBreedWeight × R ÷
// (R + 2C), R the ripe Berries in the garden and C the crawlers alive (×3 loved), 0 with C >= R (so none with no ripe
// Berry). It eats as Eat does, again and again, until it is past its breeding health (CrawlerBreedAbove), and ends: the
// next step the colony's rule halves its health and a child is born (one child a Breed; the old one ate on to BREED_AT
// 1.5, but the halving at 1.25 came first, so it bred again and again while food lasted). No food in reach: Frustrated
// (the old cancelPath).
sealed class BreedCommand : Command
{
    public override CommandKind Kind => CommandKind.Breed;

    public override double Weight(Crawler crawler, Colony colony)
    {
        int ripe = 0;
        foreach (var node in colony.Garden.Nodes)
            if (Colony.Ripe(node)) ripe++;
        int crawlers = colony.Crawlers.Count;
        if (crawlers >= ripe || colony.Hungry) return 0;
        double supply = colony.FoodSupply;
        if (supply <= 0) return 0;
        double share = 1 - (crawlers + 1) * colony.BerriesNeeded * colony.BreedMargin / supply;
        return Math.Max(0, Tuning.CrawlerBreedWeight * share) * Love(crawler, colony, Kind);
    }

    public override void Start(Crawler crawler, Colony colony)
    {
        if (Colony.HasFood(crawler.At))
        {
            EatHere(crawler, colony);
            return;
        }
        if (colony.FindPath(crawler.At, Colony.HasFood) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Claim(crawler, Colony.Harvest(path[^1], colony.Dice));
        colony.Walk(crawler, path, 1, () => EatHere(crawler, colony));
    }

    void EatHere(Crawler crawler, Colony colony)
    {
        var fruit = crawler.Claimed ?? Colony.Harvest(crawler.At, colony.Dice);
        if (fruit == null || fruit.Removed)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Claim(crawler, fruit);
        colony.Grab(crawler, fruit);
        colony.Stand(crawler, Tuning.CrawlerGrabSeconds, () => colony.Stand(crawler, Tuning.CrawlerEatSeconds, () =>
        {
            colony.Eat(crawler);
            if (crawler.Health <= colony.BreedAbove(crawler)) Start(crawler, colony);
            else crawler.BreedDue = true; // (the colony's rule breeds it, next step)
        }, usesUp: true));
    }
}

// Dance (light yellow; the Worshippers; DESIGN.md, Decided Dec 4: Dance), a pure powering job (Jeremy, Dec 9): weight
// CrawlerDanceBase + CrawlerDancePull × (1 − the garden's fill) (×3 loved), 0 once the garden is full. It walks to the
// core and dances on it CrawlerDanceSeconds, all the while adding CrawlerDanceGenShare of the core's full power gen a
// second, split evenly over every part (fruit left out; a full part's neighbours take it on: Colony.Run, as a
// Ponderer's wisdom, exact within a step). A dancer that dies mid-dance gave only for the time it danced.
sealed class DanceCommand : Command
{
    public override CommandKind Kind => CommandKind.Dance;

    // The garden's fill: its parts' power over what they can hold (charged parts more), fruit left out.
    internal static double GardenFill(Garden garden)
    {
        double power = 0, cap = 0;
        foreach (var n in garden.Nodes)
        {
            if (n.Spec.IsFruit) continue;
            power += n.Power;
            cap += Garden.PowerCap(n);
        }
        return cap > 0 ? power / cap : 1;
    }

    public override double Weight(Crawler crawler, Colony colony)
    {
        double fill = GardenFill(colony.Garden);
        if (fill >= 1) return 0;
        return (Tuning.CrawlerDanceBase + Tuning.CrawlerDancePull * (1 - fill)) * Love(crawler, colony, Kind);
    }

    public override void Start(Crawler crawler, Colony colony)
    {
        var core = colony.Garden.Core;
        if (colony.FindPath(crawler.At, n => n == core) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Walk(crawler, path, 1, () => colony.Stand(crawler, Tuning.CrawlerDanceSeconds, () => colony.Danced++));
    }

    // This long of dancing: CrawlerDanceGenShare of the core's full power gen a second, split evenly over every part.
    internal static void Give(Colony colony, Crawler dancer, double seconds)
    {
        var garden = colony.Garden;
        double power = Garden.FullProductionPerSecond(garden.Core) * colony.DanceShareNow * colony.ChorusScale(dancer) * seconds;
        var parts = garden.Nodes.Where(n => !n.Spec.IsFruit
            && (!colony.DanceToStems || n.Spec.Kind is NodeKind.Core or NodeKind.Stem or NodeKind.BigStem or NodeKind.Tendril)).ToList();
        foreach (var n in parts) n.Power += (float)(power / parts.Count);
        colony.DancePower += power;
    }
}

// Tend (brown; new, DESIGN.md, Decided Dec 4: the job list; Jeremy, Dec 10, meant to be weaker than the others): weight
// CrawlerTendWeight × the share of the garden's fruit slots without a fruit (×3 loved), 0 with none missing or no grove.
// It walks to the nearest grove (a part that sends growth) not being tended, else the nearest, and for CrawlerTendSeconds
// it bobs about it (idle loops) while the grove sends growth blobs CrawlerTendBoost times as fast (PlantNode.Tending,
// counted down with the economy). No grove in reach: Frustrated. With Tend Refresh (7e; Jeremy, Dec 10), an Ember or a
// Comet Bloom (a part with a life cycle) is a target too, and its whole life clock stops while it's tended (see
// Garden's economy step); Tend's weight is unchanged.
sealed class TendCommand : Command
{
    public override CommandKind Kind => CommandKind.Tend;

    static bool Grove(PlantNode node) => node.Spec.Sends == BlobKind.Growth;
    internal static bool Fading(PlantNode node) => !node.Spec.IsFruit && node.Spec.LifeSeconds > 0;

    // The share the weight is worked from: fruit slots without a fruit ÷ the garden's fruit slots; null with none
    // missing or no grove.
    internal static double? Missing(Garden garden)
    {
        int slots = 0, fruit = 0;
        bool grove = false;
        foreach (var node in garden.Nodes)
        {
            if (node.Spec.IsFruit) continue;
            grove |= Grove(node);
            if (node.Spec.Fruit == null) continue;
            slots += node.MaxFruits;
            fruit += Math.Min(node.MaxFruits, node.Fruits.Count);
        }
        return grove && slots - fruit >= 1 ? (double)(slots - fruit) / slots : null;
    }

    public override double Weight(Crawler crawler, Colony colony) =>
        Missing(colony.Garden) is { } share ? Tuning.CrawlerTendWeight * share * Love(crawler, colony, Kind) : 0;

    public override void Start(Crawler crawler, Colony colony)
    {
        bool refresh = colony.Owns(Skill.TendRefresh);
        bool target(PlantNode n) => Grove(n) || refresh && Fading(n);
        if ((colony.FindPath(crawler.At, n => target(n) && n.Tending <= 0) ?? colony.FindPath(crawler.At, target)) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Walk(crawler, path, 1, () =>
        {
            var grove = crawler.At;
            if (!target(grove)) return;
            grove.Tending = Tuning.CrawlerTendSeconds;
            grove.TendBoost = colony.TendBoost;
            colony.Tended++;
            Bob(crawler, colony, grove);
        });
    }

    // Slow spirals about the grove while its tend lasts (Jeremy, playtest 3, Dec 13: "a slow circle / spiral instead of a
    // fast line"; they were idle loops at full pace).
    static void Bob(Crawler crawler, Colony colony, PlantNode grove) => colony.Loop(crawler, Tuning.CrawlerTendPace, () =>
    {
        if (grove.Tending > 0 && crawler.At == grove && !grove.Removed) Bob(crawler, colony, grove);
    }, spiral: true);
}

// Ponder (deep purple; new, Jeremy, Dec 5): weight CrawlerPonderWeight (×3 loved). It stands and thinks where it is for
// CrawlerPonderSeconds, earning CrawlerPonderWisdomPerMinute more wisdom while it does (see Colony.Update).
sealed class PonderCommand : Command
{
    public override CommandKind Kind => CommandKind.Ponder;
    public override double Weight(Crawler crawler, Colony colony) => colony.PonderWeight * Love(crawler, colony, Kind);
    // It wanders slowly while it thinks (Jeremy, playtest 3: standing still "looks broken"): one hop to a random
    // neighbour, paced so the walk takes CrawlerPonderSeconds at its speed now (about a third of a wander's pace).
    // Where it can't step anywhere, it stands for that time as before.
    public override void Start(Crawler crawler, Colony colony)
    {
        var options = Colony.Walkable(crawler.At).ToList();
        if (options.Count == 0)
        {
            colony.Stand(crawler, Tuning.CrawlerPonderSeconds, null);
            return;
        }
        var to = options[colony.Dice.Next(options.Count)];
        colony.Walk(crawler, [to], PonderPace(crawler), null);
    }

    // One link in CrawlerPonderSeconds.
    internal static double PonderPace(Crawler crawler) => 1 / (crawler.Speed * Tuning.CrawlerPonderSeconds);
}

// Bless (white; the Shaman's, the old BuffCommand; Jeremy, Dec 10): weight ShamanBlessWeight while another crawler not
// blessed now stands on the Shaman's part or the next one (×3 loved), else 0. The Shaman casts where it stands for
// ShamanCastSeconds on one of them (one on its own part first, else one next to it, at random); the crawler isn't
// paused, and if it's alive when the cast ends it is 1 + Colony.BlessBonus as fast for ShamanBlessSeconds.
sealed class BlessCommand : Command
{
    public override CommandKind Kind => CommandKind.Bless;

    static bool Next(PlantNode a, PlantNode b) => a.Parent == b || b.Parent == a;
    internal static bool Blessable(Crawler shaman, Crawler c) =>
        c != shaman && !c.Dead && c.Blessed <= 0 && (c.At == shaman.At || Next(c.At, shaman.At));

    public override double Weight(Crawler crawler, Colony colony) =>
        colony.Crawlers.Any(c => Blessable(crawler, c)) ? Tuning.ShamanBlessWeight * Love(crawler, colony, Kind) : 0;

    public override void Start(Crawler crawler, Colony colony)
    {
        var near = colony.Crawlers.Where(c => Blessable(crawler, c)).ToList();
        if (near.Count == 0)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        var here = near.Where(c => c.At == crawler.At).ToList();
        if (here.Count > 0) near = here;
        var target = near[colony.Dice.Next(near.Count)];
        colony.Stand(crawler, Tuning.ShamanCastSeconds, () =>
        {
            if (target.Dead) return;
            target.Blessed = Tuning.ShamanBlessSeconds;
            target.BlessBonus = colony.BlessBonus;
            colony.Blessings++;
        });
    }
}

// Buff (white; the Shaman's, new; Jeremy, Dec 10): weighs by the links to the nearest part that takes a buff and has
// none (or under BuffRefreshSeconds of one): ShamanBuffWeights (60 at 1 link or less, 40 at 2, 20 at 3), else 0 (×3
// loved). It walks there and in ShamanCastSeconds buffs it as a Buffer's mote would (Garden.Buffs). No such part in
// reach: Frustrated.
sealed class BuffCommand : Command
{
    public override CommandKind Kind => CommandKind.Buff;

    internal static bool Unbuffed(PlantNode n) => !n.Spec.IsFruit && n.Spec.TakesBuffs && n.Buff < Tuning.BuffRefreshSeconds;

    public override double Weight(Crawler crawler, Colony colony)
    {
        var weights = Tuning.ShamanBuffWeights;
        return colony.LinksTo(crawler.At, Unbuffed, weights.Length - 1) is { } links ? weights[links] * Love(crawler, colony, Kind) : 0;
    }

    public override void Start(Crawler crawler, Colony colony)
    {
        if (colony.FindPath(crawler.At, Unbuffed) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        colony.Walk(crawler, path, 1, () => colony.Stand(crawler, Tuning.ShamanCastSeconds, () =>
        {
            var part = crawler.At;
            if (part.Removed || !part.Spec.TakesBuffs) return;
            colony.Garden.Buffs(part);
            colony.ShamanBuffs++;
            // The part flashes white, as when a buff blob is absorbed (Jeremy, playtest 3, Dec 13).
            part.Glow = 1;
            part.GlowRgb = 0xFFFFFF;
        }));
    }
}

// Execute (grey; the Shaman's; DESIGN.md, Decided Dec 4: Execute; Jeremy, Dec 10: weight ShamanExecuteWeight while a
// flagged crawler waits that no other Shaman is after). The Shaman picks the nearest one and follows it a link at a
// time; the victim carries on with its job, and only when it next picks does it take GetExecuted and wait where it is
// (Colony.Pick; Jeremy, playtest 3, Dec 14). On the victim's part, the Shaman waits for that (ExecuteWaitSeconds at a
// time), then takes ShamanCastSeconds to perform it, the victim dies (Executed: its health −100, as the old code, and
// the colony's rule kills it), and the Shaman loops back and rests ShamanRestSeconds. A Shaman that turns to anything
// else lets its victim go (Colony.SetCommand).
sealed class ExecuteCommand : Command
{
    public override CommandKind Kind => CommandKind.Execute;

    internal static bool Waiting(Crawler shaman, Crawler c) =>
        c.Flagged && !c.Dead && !c.ExecuteDue && c != shaman && c.Type.Kind != CrawlerKind.Shaman // (a Shaman executes itself)
        && (c.Executioner is not { } other || other == shaman || other.Dead || other.Victim != c);

    public override double Weight(Crawler crawler, Colony colony) =>
        colony.Crawlers.Any(c => Waiting(crawler, c)) ? Tuning.ShamanExecuteWeight * Love(crawler, colony, Kind) : 0;

    public override void Start(Crawler crawler, Colony colony)
    {
        Crawler? WaitingAt(PlantNode n) => colony.Crawlers.FirstOrDefault(c => c.At == n && Waiting(crawler, c));
        if (colony.FindPath(crawler.At, n => WaitingAt(n) != null) is not { } path)
        {
            colony.Frustrate(crawler, Kind);
            return;
        }
        var victim = WaitingAt(path.Count == 0 ? crawler.At : path[^1])!;
        crawler.Victim = victim;
        victim.Executioner = crawler;
        Follow(crawler, victim, colony);
    }

    // A link toward the victim, or on its part a wait until it has taken GetExecuted, then the execution.
    static void Follow(Crawler crawler, Crawler victim, Colony colony)
    {
        if (victim.Dead || crawler.Victim != victim)
        {
            crawler.Victim = null;
            return;
        }
        if (victim.At == crawler.At)
        {
            if (victim.Command != CommandKind.GetExecuted)
            {
                colony.Stand(crawler, Tuning.ExecuteWaitSeconds, () => Follow(crawler, victim, colony));
                return;
            }
            colony.Stand(crawler, Tuning.ShamanCastSeconds, () =>
            {
                crawler.Victim = null;
                if (victim.Dead) return;
                victim.Health = -100;
                victim.ExecuteDue = true;
                colony.Executions++;
                colony.Loop(crawler, 1, () => colony.Stand(crawler, Tuning.ShamanRestSeconds, null));
            });
            return;
        }
        if (colony.FindPath(crawler.At, n => n == victim.At) is not { Count: > 0 } path)
        {
            crawler.Victim = null;
            colony.Frustrate(crawler, CommandKind.Execute);
            return;
        }
        colony.Walk(crawler, path.GetRange(0, 1), 1, () => Follow(crawler, victim, colony));
    }
}

// Get Executed (red; the old GetExecutedCommand): never rolled; picked by a crawler a Shaman is after, when its job ends
// (Colony.Pick). It waits where it stands, a second at a time, while that Shaman is still after it (trembling once the
// Shaman is within ExecuteTrembleLinks: Colony.ExecutionerNear); let go, it picks again.
sealed class GetExecutedCommand : Command
{
    public override CommandKind Kind => CommandKind.GetExecuted;
    public override double Weight(Crawler crawler, Colony colony) => 0;

    public override void Start(Crawler crawler, Colony colony)
    {
        // A flagged Shaman: it takes ShamanCastSeconds where it stands, then dies Executed, by its own hand.
        if (Colony.SelfExecutes(crawler) && !crawler.ExecuteDue)
        {
            colony.Stand(crawler, Tuning.ShamanCastSeconds, () =>
            {
                if (crawler.Dead) return;
                crawler.Health = -100;
                crawler.ExecuteDue = true;
                colony.Executions++;
                Wait(crawler, colony);
            });
            return;
        }
        Wait(crawler, colony);
    }

    static void Wait(Crawler crawler, Colony colony) => colony.Stand(crawler, 1, () =>
    {
        if (crawler.ExecuteDue || crawler.Executioner is { Dead: false } shaman && shaman.Victim == crawler) Wait(crawler, colony);
        else crawler.Executioner = null;
    });
}

// Starving (dark blue): set only when Eat finds no food. Walks to the nearest part that bears Berries and loops there
// once (or loops where it is, with no path), then picks again (Eat, while it's hungry). Never rolled.
sealed class StarvingCommand : Command
{
    public override CommandKind Kind => CommandKind.Starving;
    public override double Weight(Crawler crawler, Colony colony) => 0;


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
    // Breed's margin (Tuning.CrawlerBreedMargin; the food-gate sim tries others).
    public double BreedMargin = Tuning.CrawlerBreedMargin;
    // A Note's worth in genes, as a share of its power (Tuning.CrawlerResearchRatio; the parity aid tries others).
    public double ResearchRatio = Tuning.CrawlerResearchRatio;
    // A Watts' worth in power, as a multiple of its own (Tuning.CrawlerPowerRatio; the parity aid tries others).
    public double PowerRatio = Tuning.CrawlerPowerRatio;
    // How long a Wattkeeper's charge lasts and how much more it lets a part hold and work (Tuning's; the parity aid
    // tries others).
    public float ChargeSeconds = Tuning.CrawlerChargeSeconds, ChargeBonus = Tuning.CrawlerChargeBonus;
    // Whether a dance's power goes only to the core and the stems (the Big Stems and Tendrils too), not every part: a
    // tuning aid's (FoodGateTests.NodeWorthAid, DANCESPLIT=stems; Jeremy, Dec 9).
    public bool DanceToStems;
    // A dance's share of the core's gen a second (Tuning.CrawlerDanceGenShare; the node aid tries 0, a control).
    public double DanceShare = Tuning.CrawlerDanceGenShare;

    // ==== FOOD SUPPLY (Breed, 7d) ==== \\
    // The growth blobs that reached a Berry-bearer powered enough to ripen fruit (its first on the blob's walk, full or
    // not: Garden.Walk), minute by minute over the last CrawlerSupplyMinutes on the garden's clock (Tracking.Age, so it
    // runs with or without crawlers), and when a crawler last went Starving or starved. Saved (FoodSave).
    readonly int[] foodMinutes = new int[Tuning.CrawlerSupplyMinutes];
    long foodMinute;
    double lastHungry = double.NegativeInfinity;

    double Clock => garden.Tracking.Age;

    // Moves the minutes on to now, clearing those that passed.
    void RollMinutes()
    {
        long now = (long)Math.Floor(Clock / 60);
        if (now - foodMinute >= foodMinutes.Length) Array.Clear(foodMinutes);
        else for (long m = foodMinute + 1; m <= now; m++) foodMinutes[m % foodMinutes.Length] = 0;
        foodMinute = Math.Max(foodMinute, now);
    }

    internal void FoodBlob()
    {
        RollMinutes();
        foodMinutes[foodMinute % foodMinutes.Length]++;
    }

    // Those blobs over the last CrawlerSupplyMinutes (the minute under way counts as one of them), and the Berries they
    // could grow (a blob's BlobGrowth of a Berry's FruitGrowth): what the food-bearers could feed with room to grow,
    // which Berries grown can't show, as a fed colony keeps its Homes full. (A Big Grove's bigger blobs count as one.)
    public int FoodBlobs
    {
        get
        {
            RollMinutes();
            return foodMinutes.Sum();
        }
    }

    public double FoodSupply => FoodBlobs * (double)Tuning.BlobGrowth / Tuning.FruitGrowth;

    // What one base crawler eats over that time: its drain ÷ a full Berry's worth (about 40 an hour).
    public double BerriesNeeded =>
        DrainPerSecond * LongevityScale * Tuning.CrawlerSupplyMinutes * 60 / (NodeBase.FruitStore * EatRatio);

    // A crawler went Starving or starved within CrawlerStarvingBrakeSeconds: the colony is short of food now.
    public bool Hungry => Clock - lastHungry < Tuning.CrawlerStarvingBrakeSeconds;

    public FoodSave FoodToSave()
    {
        RollMinutes();
        int n = foodMinutes.Length;
        // Oldest minute first, the minute under way last.
        var minutes = Enumerable.Range(1, n).Select(i => foodMinutes[(foodMinute + i) % n]).ToList();
        return new FoodSave(minutes, double.IsNegativeInfinity(lastHungry) ? null : Clock - lastHungry);
    }

    internal void LoadFood(FoodSave save)
    {
        foodMinute = (long)Math.Floor(Clock / 60);
        int n = foodMinutes.Length;
        var minutes = save.Minutes.TakeLast(n).ToList();
        for (int i = 0; i < minutes.Count; i++)
            foodMinutes[(foodMinute - (minutes.Count - 1 - i) + n * 2) % n] = minutes[i];
        if (save.SinceHungry is { } since) lastHungry = Clock - since;
    }

    // Seconds of crawler time run (the colony's clock).
    public double Time { get; private set; }

    // For drawing (step 7c): told each time a crawler's pose may have changed within a step (a phase begun, a link
    // walked, a phase run to its end or to the step's end), with the colony time it happened at. The view keeps these
    // as keyframes and eases between them a step behind, so bodies move smoothly though the rules run in steps.
    public Action<Crawler, double>? Moved;
    // Totals, for tests and the sim (7f takes them into Tracking): crawlers born, Berries eaten, Notes and Watts
    // delivered, and the genes and power they brought.
    public int Born, Eaten, Researched, Powered;
    public double GenesCarried, PowerCarried;
    // The other jobs (7d): children bred, dances finished and the power they gave, tends (and those that completed
    // what was forming).
    public int Bred, Danced, Tended;
    // The Shaman's (7e): crawlers blessed, parts buffed, crawlers executed.
    public int Blessings, ShamanBuffs, Executions;
    public double DancePower;

    // Wisdom (7d, minimal; DESIGN.md, Wisdom and the skill map): every living crawler earns CrawlerWisdomPerMinute, one
    // pondering CrawlerPonderWisdomPerMinute more. The balance (to spend on the skill map, later) and the lifetime
    // total. Saved. Earned step by step in Update, so a catch-up counts it as living through it would.
    public double Wisdom, WisdomEarned;

    // Wisdom a minute now (the Crawlers window's "+x/min"), a Shrine's bonus included.
    public double WisdomPerMinute
    {
        get
        {
            var lit = garden.ShrineLit();
            return Crawlers.Sum(c => (BaseWisdomPerMinute + (Pondering(c) ? PonderWisdomPerMinute : 0)) * WisdomScale(c, lit));
        }
    }

    // A Shrine (7g): a crawler on a part within its reach earns ShrineBonus more of all its wisdom. Lit is the parts in
    // a Shrine's reach (Garden.ShrineLit), worked out once a step.
    double WisdomScale(Crawler c, HashSet<PlantNode>? lit) => lit != null && lit.Contains(c.At) ? 1 + garden.ShrineBonus : 1;
    HashSet<PlantNode>? shrineLit;

    // Whether a crawler stands in a Shrine's reach now (its card's line).
    public bool InShrineReach(Crawler c) => garden.ShrineLit()?.Contains(c.At) == true;

    static bool Pondering(Crawler c) => c.Command == CommandKind.Ponder;

    // Wisdom earned: the balance up to its cap (WisdomCap; a balance already over it is kept, but grows no more).
    // WisdomEarned, the lifetime total, counts all of it.
    void Earn(double wisdom)
    {
        WisdomEarned += wisdom;
        double cap = WisdomCap;
        if (Wisdom < cap) Wisdom = Math.Min(cap, Wisdom + wisdom);
        WisdomFullAt = Wisdom >= cap ? WisdomFullAt ?? garden.Tracking.Age : null;
    }

    // The most wisdom the balance holds (Jeremy, playtest 3, Dec 12): the next three nodes' costs together (fewer
    // near the end of the map; 0 once it's complete).
    public double WisdomCap => Skills.NextCosts(3);

    // When the balance last reached its cap and stayed there (garden age; null while under it). For the away note.
    public double? WisdomFullAt;

    internal Garden Garden => garden;

    // The skill map's purchases (7d; DESIGN.md, Wisdom and the skill map), paid from Wisdom through Garden.BuySkill.
    // Saved. Owns is how the jobs and stats ask (see SKILLS below).
    public SkillState Skills { get; } = new();

    // Whether the colony owns a node of the skill map (the hub always).
    public bool Owns(Skill id) => Skills.Owns(id);

    // Whether the wisdom covers some node next to one owned (the skill map's alert).
    public bool SkillAffordable => Skills.AnyAffordable(Wisdom);

    // Buys a node if it's next to one owned and the wisdom covers it (see Garden.BuySkill, which logs it).
    internal bool BuySkill(Skill id)
    {
        if (Skills.CanBuy(id, Wisdom) is false) return false;
        Wisdom = Skills.Buy(id, Wisdom)!.Value;
        Gained(id);
        return true;
    }

    // A node owned without paying (a loaded save, dev presets): as bought, its effects too.
    public void Grant(Skill id)
    {
        if (Skills.Owns(id)) return;
        Skills.Grant(id);
        Gained(id);
    }

    // ==== SKILLS (7d; Jeremy, Dec 10; the numbers in Tuning, Skill…) ==== \\
    // A job node teaches its job (Colony.Learn). The 7e nodes (the Shaman's and the Elite's, Tend Refresh) are read
    // where they act: the types (NextType, MaxCount), the commands (CommandsOf) and Tend (TendCommand).

    // The job a node teaches, if it's one of the colony's six.
    public static CommandKind? JobOf(Skill id) => id switch
    {
        Skill.Research => CommandKind.Research,
        Skill.Ponder => CommandKind.Ponder,
        Skill.Power => CommandKind.Power,
        Skill.Dance => CommandKind.Dance,
        Skill.Tend => CommandKind.Tend,
        Skill.Breed => CommandKind.Breed,
        _ => null,
    };

    void Gained(Skill id)
    {
        if (JobOf(id) is { } job) Learn(job);
        foreach (var c in Crawlers)
        {
            c.SpeedScale = SpeedScaleOf(c.Type);
            c.CarryScale = CarryScale;
        }
    }

    // How many of these the colony owns (a chain's levels).
    int Levels(Skill a, Skill b) => (Owns(a) ? 1 : 0) + (Owns(b) ? 1 : 0);
    int Levels(Skill a, Skill b, Skill c) => Levels(a, b) + (Owns(c) ? 1 : 0);

    // A Note's genes as a share of its power: ResearchRatio, +15% for each of Research II and III.
    public double NoteRatio => ResearchRatio * (1 + Tuning.SkillResearchStep * Levels(Skill.Research2, Skill.Research3));
    // Ponder's bonus wisdom a minute: +40% for each of Ponder II and III.
    public double PonderWisdomPerMinute =>
        Tuning.CrawlerPonderWisdomPerMinute * (1 + Tuning.SkillPonderStep * Levels(Skill.Ponder2, Skill.Ponder3));
    // Every living crawler's wisdom a minute: +20% with Wisdom+.
    public double BaseWisdomPerMinute => Tuning.CrawlerWisdomPerMinute * (Owns(Skill.Wisdom) ? 1 + Tuning.SkillWisdomBonus : 1);
    // A charge's bonus: ChargeBonus, +5 points for each of Power II and III.
    public float ChargeBonusNow => ChargeBonus + Tuning.SkillChargeStep * Levels(Skill.Power2, Skill.Power3);
    // A dance's share of the core's gen: DanceShare, +25 points for each of Dance II and III.
    public double DanceShareNow => DanceShare + Tuning.SkillDanceStep * Levels(Skill.Dance2, Skill.Dance3);
    // A tend's boost to its grove's growth blobs: ×2, +0.25 for each of Tend II and III.
    public float TendBoost => Tuning.CrawlerTendBoost + Tuning.SkillTendStep * Levels(Skill.Tend2, Skill.Tend3);
    // Wander's, Idle's and Ponder's weights (Idle to Ponder: 5 less, 5 less, 10 more).
    public double WanderWeight => Tuning.CrawlerWanderWeight - (Owns(Skill.IdleToPonder) ? Tuning.SkillIdleToPonderLess : 0);
    public double IdleWeight => Tuning.CrawlerIdleWeight - (Owns(Skill.IdleToPonder) ? Tuning.SkillIdleToPonderLess : 0);
    public double PonderWeight => Tuning.CrawlerPonderWeight + (Owns(Skill.IdleToPonder) ? Tuning.SkillIdleToPonderMore : 0);

    // Full health, a share of the type's (Sturdy: +15% each): what a crawler is born with at a Home, and what eating
    // and breeding are measured against.
    public double SturdyScale => 1 + Tuning.SkillSturdyStep * Levels(Skill.Sturdy1, Skill.Sturdy2, Skill.Sturdy3);
    // A Elite with Elite Health: its own +50% (7e).
    public double MaxHealth(CrawlerType type) =>
        type.Health * SturdyScale * (type.Kind == CrawlerKind.Elite && Owns(Skill.EliteHealth) ? 1 + Tuning.SkillEliteHealth : 1);
    // It eats below half its full health (Tuning.CrawlerEatBelow of it).
    public double EatBelow(Crawler c) => Tuning.CrawlerEatBelow * MaxHealth(c.Type);
    // It breeds past its type's share of full health (1.6; 1.25 with Breed II), if it knows Breed (a Elite won't, 7e).
    public double BreedAbove(Crawler c) => (Owns(Skill.Breed2) ? Tuning.SkillBreed2Above : c.Type.BreedAbove) * MaxHealth(c.Type);
    // Speed: +10% each.
    public double SpeedScale => 1 + Tuning.SkillSpeedStep * Levels(Skill.Speed1, Skill.Speed2, Skill.Speed3);

    // The ring's nodes (Jeremy, Dec 16). Carrying: 70% of a crawler's speed, +15 points for each of Strong backs I, II.
    public double CarryScale => 1 - Tuning.CrawlerCarrySlow + Tuning.SkillStrongBacksStep * Levels(Skill.StrongBacks1, Skill.StrongBacks2);

    // Greenstep: how much faster a part a crawler walks onto sends power, 15% for each of Greenstep I, II (0: none).
    public float GreenstepBonus => Tuning.SkillGreenstepStep * Levels(Skill.Greenstep1, Skill.Greenstep2);

    // How many times a loved job weighs: ×3, ×5 with Devotion.
    public double LoveFactor => Owns(Skill.Devotion) ? Tuning.SkillDevotionLove : Tuning.CrawlerLoveFactor;

    // Chorus: a dance's spread, × 1 + 10% for each other crawler dancing on the core now, up to +40%.
    public double ChorusScale(Crawler dancer)
    {
        if (!Owns(Skill.Chorus)) return 1;
        var core = garden.Core;
        int others = Crawlers.Count(c => c != dancer && Dancing(c, core));
        return 1 + Math.Min(Tuning.SkillChorusCap, Tuning.SkillChorusStep * others);
    }

    static bool Dancing(Crawler c, PlantNode core) =>
        !c.Dead && c.Command == CommandKind.Dance && c.At == core && c.Phase is { Kind: PhaseKind.Stand };
    // Health from a fruit, a share of its power (Eating: +0.10 a full Berry each).
    public double EatRatio => Tuning.CrawlerEatRatio
        + Tuning.SkillEatingHealth / NodeBase.FruitStore * Levels(Skill.Eating1, Skill.Eating2, Skill.Eating3);
    // The drain, a share of DrainPerSecond (Longevity: −10% each).
    public double LongevityScale => 1 - Tuning.SkillLongevityStep * Levels(Skill.Longevity1, Skill.Longevity2, Skill.Longevity3);

    // The jobs learned (7d; DESIGN.md, Wisdom and the skill map), in the order learned. Saved.
    readonly List<CommandKind> learned = new();
    public IReadOnlyList<CommandKind> Learned => learned;

    // The jobs a colony can learn: Research, Power, Breed, Dance, Tend and Ponder (the Shaman's are its own, 7e).
    public static bool IsJob(CommandKind kind) =>
        kind is CommandKind.Research or CommandKind.Power or CommandKind.Breed or CommandKind.Dance or CommandKind.Tend
            or CommandKind.Ponder
        && Command.All.ContainsKey(kind);

    // Learning a job (the skill map will call this): its command joins every crawler's (that learns jobs), and the
    // preference pool, so crawlers born from now on may love it (those alive keep theirs). Returns whether it was new.
    public bool Learn(CommandKind job)
    {
        if (!IsJob(job) || learned.Contains(job)) return false;
        learned.Add(job);
        return true;
    }

    // What a crawler can do: its type's commands, then the jobs learned (ties go to the first, so the base ones; a
    // Elite never Breed), or a Shaman's own nodes: Buff, then Execute, once owned (7e).
    public IEnumerable<CommandKind> CommandsOf(CrawlerType type) =>
        type.Kind == CrawlerKind.Shaman ? type.Commands.Concat(ShamanSkills(lovable: false))
        : type.LearnsJobs ? type.Commands.Concat(learned.Except(type.NeverLearns)) : type.Commands;

    // What a newborn may love: its type's pool, then the jobs learned (a Shaman: Buff once owned).
    public CommandKind[] PreferencesOf(CrawlerType type)
    {
        if (type.Kind == CrawlerKind.Shaman) return [.. type.Preferences, .. ShamanSkills(lovable: true)];
        if (!type.LearnsJobs || learned.Count == 0) return type.Preferences;
        return [.. type.Preferences, .. learned.Except(type.NeverLearns)];
    }

    IEnumerable<CommandKind> ShamanSkills(bool lovable)
    {
        if (Owns(Skill.Buff)) yield return CommandKind.Buff;
        if (Owns(Skill.Execute) && !lovable) yield return CommandKind.Execute;
    }

    // ==== THE SHAMAN AND THE CHIEFTAIN (7e; Jeremy, Dec 10; the numbers in Tuning) ==== \\

    // How many of a type may live at once (0: any): one Elite, +1 with Extra Elite; one Shaman, +1 with Extra Shaman.
    public int MaxCount(CrawlerType type) => type.MaxCount == 0 ? 0 : type.MaxCount + type.Kind switch
    {
        CrawlerKind.Elite when Owns(Skill.ExtraElite) => 1,
        CrawlerKind.Shaman when Owns(Skill.ExtraShaman) => 1,
        _ => 0,
    };

    // Whether a type may be born now: the base crawler always; the Elite and the Shaman once their node is owned,
    // while fewer than their MaxCount live.
    public bool Available(CrawlerType type) => type.Kind switch
    {
        CrawlerKind.Elite when !Owns(Skill.Elite) => false,
        CrawlerKind.Shaman when !Owns(Skill.Shaman) => false,
        _ => type.MaxCount == 0 || Crawlers.Count(c => c.Type.Kind == type.Kind) < MaxCount(type),
    };

    // The next crawler born (at a Home or by breeding): a random type of those available, as the old
    // determineNextCrawler (the dice are rolled only with a choice to make).
    public CrawlerType NextType()
    {
        var types = CrawlerTypes.All.Values.Where(Available).ToList();
        return types.Count == 1 ? types[0] : types[Dice.Next(types.Count)];
    }

    // A crawler's speed scale: the Speed nodes', × 1.5 for a Elite with Elite Speed.
    public double SpeedScaleOf(CrawlerType type) =>
        SpeedScale * (type.Kind == CrawlerKind.Elite && Owns(Skill.EliteSpeed) ? 1 + Tuning.SkillEliteSpeed : 1);

    // How much faster a blessed crawler is: +25%, +35% with Bless II.
    public double BlessBonus => Tuning.ShamanBlessBonus + (Owns(Skill.Bless2) ? Tuning.SkillBless2 : 0);

    // Whether the player can flag a crawler for Execute: with Execute owned, one not flagged yet, and not a Shaman (no
    // Shaman would seek it but another).
    // (A Shaman too, since playtest 3, Dec 14: it executes itself; see GetExecutedCommand.)
    public bool CanFlag(Crawler c) => Owns(Skill.Execute) && !c.Flagged && !c.Dead;

    // Flags it; a Shaman seeks it next time it picks (see ExecuteCommand), or a flagged Shaman executes itself once its
    // job ends.
    public bool Flag(Crawler c)
    {
        if (!CanFlag(c)) return false;
        c.Flagged = true;
        return true;
    }

    // Whether the player can take a flag back (Jeremy, playtest 3, Dec 14): until a Shaman starts the job, that is
    // until one has chosen it (ExecuteCommand) or, for a flagged Shaman, until it takes Get Executed itself.
    public bool CanUnflag(Crawler c) => c.Flagged && !c.Dead && !c.ExecuteDue && HuntedBy(c) == null &&
        !(SelfExecutes(c) && c.Command == CommandKind.GetExecuted);

    public bool Unflag(Crawler c)
    {
        if (!CanUnflag(c)) return false;
        c.Flagged = false;
        return true;
    }

    // The links from a part to the nearest that meets the condition, if it's no more than max away (0: this one).
    internal int? LinksTo(PlantNode from, Func<PlantNode, bool> goal, int max)
    {
        int d = 0;
        foreach (var ring in Rings(from, max))
        {
            foreach (var n in ring)
                if (goal(n)) return d;
            d++;
        }
        return null;
    }

    IEnumerable<List<PlantNode>> Rings(PlantNode from, int links)
    {
        var seen = new HashSet<PlantNode> { from };
        var ring = new List<PlantNode> { from };
        for (int d = 0; d <= links && ring.Count > 0; d++)
        {
            yield return ring;
            var next = new List<PlantNode>();
            foreach (var n in ring)
                foreach (var m in Walkable(n))
                    if (seen.Add(m)) next.Add(m);
            ring = next;
        }
    }
    public readonly Dictionary<DeathCause, int> Deaths = new();
    public int Died => Deaths.Values.Sum();

    public Colony(Garden garden, Random dice)
    {
        this.garden = garden;
        Dice = dice;
    }

    // ==== LIFE ==== \\

    // A new crawler at a part (born at a Home, at full health: MaxHealth), starting on Idle; its preference rolled from
    // its type's pool.
    // (Bred: a Breed's child, for the playtest log.) Its type's first is a journal moment and a Codex entry (step 7f).
    public Crawler Spawn(PlantNode at, CrawlerType? type = null, double? health = null, CommandKind? preference = null,
        bool bred = false)
    {
        type ??= NextType();
        var pool = PreferencesOf(type);
        var crawler = new Crawler(nextId++, type, at, health ?? MaxHealth(type), preference ?? pool[Dice.Next(pool.Length)])
        {
            SpeedScale = SpeedScaleOf(type), CarryScale = CarryScale,
        };
        Crawlers.Add(crawler);
        Born++;
        SetCommand(crawler, CommandKind.Idle);
        garden.Tracking.CrawlerBorn(type);
        garden.Tracking.Event("Crawler", $"{(bred ? "Bred" : "Born")}: {Described(crawler)} at {Tracking.Named(at.Spec)}, "
            + $"{Crawlers.Count} alive");
        return crawler;
    }

    // "an Elite that loves to Research" (the playtest log).
    static string Described(Crawler c) =>
        $"{Tracking.Article(c.Type.Name).ToLowerInvariant()} {c.Type.Name} that loves to {CommandLook.Name(c.Preference)}";

    // A Home finished growing: a crawler is born there if there are fewer crawlers than Homes (Jeremy, Dec 4: this
    // replaced the old rule, a Home's new fruit). A dead one is not replaced otherwise.
    internal void HomeBuilt(PlantNode home)
    {
        if (Crawlers.Count < garden.Nodes.Count(n => n.Spec.IsHome)) Spawn(home); // (a Shrine and a Wild Home count: 7g)
    }

    public void Kill(Crawler crawler, DeathCause cause)
    {
        if (crawler.Dead) return;
        crawler.Dead = true;
        crawler.Cause = cause;
        Unclaim(crawler);
        crawler.Carrying = null; // lost with it
        crawler.Victim = null;
        crawler.Phase = null;
        crawler.Plan.Clear();
        Crawlers.Remove(crawler);
        Deaths[cause] = Deaths.GetValueOrDefault(cause) + 1;
        if (cause == DeathCause.Starved) lastHungry = Clock;
        garden.Tracking.Event("Crawler", $"{cause}: {Described(crawler)}, {Crawlers.Count} alive");
        if (cause == DeathCause.Executed && Owns(Skill.LastRites)) LastRites(crawler);
    }

    // Last rites (Jeremy, Dec 16): an executed crawler leaves a ripe Berry on the nearest part that bears Berries and has
    // room for one, and the colony gains SkillLastRitesMinutes of its base wisdom.
    void LastRites(Crawler crawler)
    {
        Earn(BaseWisdomPerMinute * Tuning.SkillLastRitesMinutes);
        if (crawler.At.Removed) return;
        var path = FindPath(crawler.At, n => n.Spec.Fruit == NodeKind.Berries && n.CanFruit);
        var at = path == null ? null : path.Count == 0 ? crawler.At : path[^1];
        if (at != null && garden.GrowFruit(at) is { } berry) berry.Power = berry.Store;
    }

    // Wisdom from the Learning node (a Note delivered).
    internal void EarnLearning(double wisdom) => Earn(wisdom);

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
    // breeding health (BreedAbove) by a Breed (BreedDue: only the Breed job breeds, Jeremy, Dec 10, since Eat can now
    // eat past that line too) halves it and a child is born beside it; then it drains and carries on with its command,
    // picking the next as one ends.
    public void Update(double seconds)
    {
        Time += seconds;
        shrineLit = garden.ShrineLit();
        for (int i = 0; i < Crawlers.Count; i++)
        {
            var c = Crawlers[i];
            if (c.Health <= 0)
            {
                Kill(c, c.ExecuteDue ? DeathCause.Executed : DeathCause.Starved);
                i--;
                continue;
            }
            if (c.BreedDue)
            {
                c.BreedDue = false; // (one child a Breed)
                if (c.Health > BreedAbove(c))
                {
                    c.Health /= 2;
                    Spawn(c.At, health: c.Health, bred: true);
                    Bred++;
                }
            }
            Earn(BaseWisdomPerMinute * WisdomScale(c, shrineLit) * seconds / 60);
            c.Health -= DrainPerSecond * LongevityScale * c.Type.DrainScale * seconds;
            c.Blessed = Math.Max(0, c.Blessed - seconds);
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

    // The next command (Jeremy, Dec 5): a hungry crawler (below EatBelow health) always eats; otherwise one is rolled in
    // proportion to the commands' weights (none weighing anything: Idle).
    void SelectNext(Crawler c) => SetCommand(c, Pick(c));

    internal CommandKind Pick(Crawler c)
    {
        // A Shaman is after it: its job done, it waits to be executed (Jeremy, playtest 3, Dec 14).
        if (HuntedBy(c) != null || SelfExecutes(c)) return CommandKind.GetExecuted;
        var kinds = CommandsOf(c.Type).ToList();
        if (c.Health < EatBelow(c) && kinds.Contains(CommandKind.Eat)) return CommandKind.Eat;
        var weights = kinds.Select(k => Math.Max(0, Command.All[k].Weight(c, this))).ToList();
        double total = weights.Sum();
        if (total <= 0) return CommandKind.Idle;
        double roll = Dice.NextDouble() * total;
        for (int i = 0; i < kinds.Count; i++)
        {
            if (weights[i] <= 0) continue;
            roll -= weights[i];
            if (roll < 0) return kinds[i];
        }
        return kinds[weights.FindLastIndex(w => w > 0)];
    }

    // The Shaman after this crawler now, if any.
    internal static Crawler? HuntedBy(Crawler c) =>
        c.Executioner is { Dead: false } shaman && shaman.Victim == c ? shaman : null;

    // A flagged Shaman: no other Shaman seeks it; its job done, it turns red and executes itself (Jeremy, playtest 3,
    // Dec 14).
    internal static bool SelfExecutes(Crawler c) => c.Flagged && c.Type.Kind == CrawlerKind.Shaman;

    // Whether the Shaman after this crawler is within ExecuteTrembleLinks links of it (the view trembles it then); a
    // Shaman executing itself always trembles.
    public bool ExecutionerNear(Crawler c) => SelfExecutes(c) ||
        HuntedBy(c) is { } shaman && FindPath(shaman.At, n => n == c.At) is { } path && path.Count <= Tuning.ExecuteTrembleLinks;

    // Each command's chance of being picked next (for tests and the card): its share of the total weight.
    public Dictionary<CommandKind, double> Chances(Crawler c)
    {
        var kinds = CommandsOf(c.Type).ToList();
        if (c.Health < EatBelow(c) && kinds.Contains(CommandKind.Eat)) return new() { [CommandKind.Eat] = 1 };
        var weights = kinds.ToDictionary(k => k, k => Math.Max(0, Command.All[k].Weight(c, this)));
        double total = weights.Values.Sum();
        return total <= 0
            ? new() { [CommandKind.Idle] = 1 }
            : weights.Where(w => w.Value > 0).ToDictionary(w => w.Key, w => w.Value / total);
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
        c.Victim = null; // (a Shaman turning to anything else lets its victim go; Execute sets it again)
        c.Command = kind;
        if (kind == CommandKind.Starving) lastHungry = Clock;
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
    internal void Loop(Crawler c, double pace, Action? then, bool spiral = false)
    {
        float reach = 0.3f + 0.7f * (float)Dice.NextDouble();
        float angle = (float)(Dice.NextDouble() * Math.Tau - Math.PI);
        c.Plan.Enqueue(new Phase { Kind = PhaseKind.Loop, Pace = pace, Reach = reach, Angle = angle, Spiral = spiral, Then = then });
    }

    internal void Stand(Crawler c, double seconds, Action? then, bool usesUp = false) =>
        c.Plan.Enqueue(new Phase { Kind = PhaseKind.Stand, Seconds = seconds, Then = then, UsesUp = usesUp });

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

    void EarnPondering(Crawler c, double seconds) =>
        Earn(PonderWisdomPerMinute * WisdomScale(c, shrineLit) * seconds / 60);

    // Spends up to dt on the phase; returns the time left over once it ends (0 while it goes on).
    double Run(Crawler c, Phase phase, double dt)
    {
        if (phase.Kind == PhaseKind.Walk && !coarse && phase.Path.Count > 0)
        {
            // Link by link, at speed × pace links a second (the old updatePath).
            double rate = c.Speed * phase.Pace;
            double need = (1 - c.Progress) / rate;
            // Pondering as it wanders (playtest 3): wisdom for the time it walks thinking, as for standing below.
            if (c.Command == CommandKind.Ponder) EarnPondering(c, Math.Min(dt, need));
            if (dt < need)
            {
                c.Progress += (float)(dt * rate);
                return 0;
            }
            dt -= need;
            c.At = c.Next!;
            c.Progress = 0;
            Tread(c.At);
            if (++phase.Step >= phase.Path.Count)
            {
                c.Next = null;
                End(c, phase);
                return dt;
            }
            StepTo(c, phase);
            return dt;
        }
        // Pondering: wisdom for the time it thinks, standing or (in a coarse step) walking its slow hop whole (exact
        // within a step, so a catch-up agrees).
        if (c.Command == CommandKind.Ponder && phase.Kind is PhaseKind.Stand or PhaseKind.Walk)
            EarnPondering(c, Math.Min(dt, phase.Left));
        // Dancing on the core: power for the time it dances (the same).
        if (c.Command == CommandKind.Dance && phase.Kind == PhaseKind.Stand) DanceCommand.Give(this, c, Math.Min(dt, phase.Left));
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
            foreach (var n in phase.Path) Tread(n); // (a coarse walk: every part it crossed, as it arrives)
        }
        End(c, phase);
        return dt;
    }

    // Greenstep: a part walked onto sends power faster for a while (walking it again starts the clock over).
    void Tread(PlantNode n)
    {
        float bonus = GreenstepBonus;
        if (bonus <= 0) return;
        n.Trodden = Tuning.SkillGreenstepSeconds;
        n.TroddenBonus = bonus;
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

    // A fruit a crawler can take: one of its kind (a Berry, unless told) more than RipeFill full (the old
    // FRUIT_THRESHOLD), not claimed, still on the plant.
    public static bool Ripe(PlantNode fruit) => Ripe(fruit, NodeKind.Berries);
    public static bool Ripe(PlantNode fruit, NodeKind kind) =>
        fruit.Spec.Kind == kind && fruit.Fill > (float)Tuning.CrawlerRipeFill && fruit.ClaimedBy == null && !fruit.Removed;

    // A part bearing Berries (a Home or its wild kinds, an Orchard), and one with a ripe Berry now.
    public static bool BearsFood(PlantNode node) => node.Spec.Fruit == NodeKind.Berries;
    public static bool HasFood(PlantNode node) => BearsFood(node) && node.Fruits.Any(Ripe);

    // A part with a ripe fruit of this kind now.
    public static bool HasRipe(PlantNode node, NodeKind kind)
    {
        foreach (var fruit in node.Fruits)
            if (Ripe(fruit, kind)) return true;
        return false;
    }

    // A ripe fruit of its kind (a Berry, unless told) on this part, at random (the old harvestFruit), or null.
    internal static PlantNode? Harvest(PlantNode node, Random dice) => Harvest(node, NodeKind.Berries, dice);
    internal static PlantNode? Harvest(PlantNode node, NodeKind kind, Random dice)
    {
        int ripe = node.Fruits.Count(f => Ripe(f, kind));
        if (ripe == 0) return null;
        int pick = dice.Next(ripe);
        foreach (var fruit in node.Fruits)
            if (Ripe(fruit, kind) && pick-- == 0) return fruit;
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
        if (UseUp(c) is not { } fruit) return;
        c.Health += fruit.Power * EatRatio;
        Eaten++;
    }

    // The fruit it carries is used up (eaten or delivered): gone for good. Returns it, or null if it had none.
    internal PlantNode? UseUp(Crawler c)
    {
        Unclaim(c);
        var fruit = c.Carrying;
        c.Carrying = null;
        return fruit;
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

    // The parts within this many links of one, by walkable links (itself included).
    internal IEnumerable<PlantNode> Within(PlantNode from, int links)
    {
        var seen = new HashSet<PlantNode> { from };
        var ring = new List<PlantNode> { from };
        for (int d = 0; d <= links && ring.Count > 0; d++)
        {
            foreach (var n in ring) yield return n;
            var next = new List<PlantNode>();
            foreach (var n in ring)
                foreach (var m in Walkable(n))
                    if (seen.Add(m)) next.Add(m);
            ring = next;
        }
    }

    // The nearest part, by links, that meets the condition (this one, if it does), or null (the old findNode).
    public PlantNode? FindNearest(PlantNode from, Func<PlantNode, bool> goal) =>
        FindPath(from, goal) is { } path ? path.Count == 0 ? from : path[^1] : null;

    // ==== SAVES ==== \\

    public List<CrawlerSave> ToSave() =>
        Crawlers.Select(c => new CrawlerSave(c.Type.Kind, c.Preference, c.Health, c.At.Id, c.Flagged)).ToList();

    // The lifetime totals (step 7f: the records' crawlers born and lost, and what their jobs did), or null before any
    // crawler was born or died.
    public ColonyTotalsSave? TotalsToSave() => Born == 0 && Died == 0 ? null : new(Born, Bred, new(Deaths), Eaten,
        Researched, GenesCarried, Powered, PowerCarried, Danced, DancePower, Tended, Blessings, ShamanBuffs, Executions);

    internal void LoadTotals(ColonyTotalsSave t)
    {
        (Born, Bred, Eaten, Researched, GenesCarried, Powered, PowerCarried) =
            (t.Born, t.Bred, t.Eaten, t.Researched, t.GenesCarried, t.Powered, t.PowerCarried);
        (Danced, DancePower, Tended, Blessings, ShamanBuffs, Executions) =
            (t.Danced, t.DancePower, t.Tended, t.Blessings, t.ShamanBuffs, t.Executions);
        foreach (var (cause, count) in t.Deaths) Deaths[cause] = count;
    }

    // A loaded crawler starts on Idle where it stood (its command and anything it carried aren't saved).
    internal void Load(CrawlerSave save, PlantNode at)
    {
        var type = CrawlerTypes.All.GetValueOrDefault(save.Type, CrawlerTypes.Crawler);
        var crawler = new Crawler(nextId++, type, at, save.Health, save.Preference) { Flagged = save.Flagged, SpeedScale = SpeedScaleOf(type), CarryScale = CarryScale };
        Crawlers.Add(crawler);
        SetCommand(crawler, CommandKind.Idle);
    }
}

// A crawler as saved (the old ICrawlerSave, plus the flag reserved for Execute): its type, preference, health and the
// part it stands on (the part's saved id).
public sealed record CrawlerSave(CrawlerKind Type, CommandKind Preference, double Health, int Node, bool Flagged = false);

// Breed's food record (step 7d), saved so a loaded garden breeds as it would have: the Berries grown each minute of the
// last CrawlerSupplyMinutes, oldest first, the minute under way last; and how long ago a crawler last went Starving or
// starved (null: never).
public sealed record FoodSave(List<int> Minutes, double? SinceHungry = null);

// The colony's lifetime totals (step 7f; see Colony.TotalsToSave): crawlers born (bred among them) and dead by cause,
// Berries eaten, Notes carried and their genes, Watts carried and their power, dances and their power, tends, and the
// Shaman's blessings, buffs and executions.
public sealed record ColonyTotalsSave(int Born, int Bred, Dictionary<DeathCause, int> Deaths, int Eaten, int Researched,
    double GenesCarried, int Powered, double PowerCarried, int Danced = 0, double DancePower = 0, int Tended = 0,
    int Blessings = 0, int ShamanBuffs = 0, int Executions = 0);

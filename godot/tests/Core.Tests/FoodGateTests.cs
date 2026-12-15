using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7b's gate (DESIGN.md, Crawlers > Built in 7b): one grove feeds one crawler with a margin (Jeremy, Dec 4: the
// tuning target; see OneGrove), and a stable garden feeds its crawlers, away time included. Berries
// grow only from growth blobs (a Berry needs FruitGrowth ÷ BlobGrowth = 10 of them absorbed), so supply is set by the
// groves and where the Homes stand; demand by the lifespan clock (Tuning.CrawlerDrainPerSecond) and a Berry's worth
// (power × EatRatio, 0.65 full).
//
// THE STABLE GARDEN: a garden a smart player (SmartPlayer, the pacing runs' Medium player) has tended for 7 days from
// planting, seed 1 to 3, at its caps then (about 30 stems, 10 generators, 3 groves, 20 labs, the Hub out). The player
// buys the Home Node and plants K Homes in place of K labs (a lab is a one-link flower, as a Home is), choosing either
// the labs nearest a grove ("near": a player who has noticed Homes by a grove fill faster) or the labs farthest from
// the core ("far": the worst spots a player might pick). Each Home is born with its crawler, so K crawlers. Then the
// garden is left alone for three days (the catch-up cap): no tending, passive growth on. Nothing is planted for the
// crawlers beyond the Homes.
public class FoodGateTests
{
    const double Hour = 3600, Day = 24 * Hour;

    // ==== THE STABLE GARDEN ==== \\

    static readonly ConcurrentDictionary<int, string> grownSaves = new();

    // A garden tended for this many days from planting (the pacing runs' Tended), kept as a save so each test starts
    // from the same one.
    static Garden Tended(int seed, double days = 7)
    {
        string json = grownSaves.GetOrAdd(seed * 1000 + (int)days, _ =>
        {
            var garden = Garden.New(Layout.Radial, seed);
            garden.Sprout();
            double hours = days * 24;
            for (double t = 0; t < hours; t += SmartPlayer.CheckHours)
            {
                if (SmartPlayer.Awake(t)) SmartPlayer.Tend(garden);
                garden.Grow(Math.Min(SmartPlayer.CheckHours, hours - t) * Hour);
            }
            return JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        });
        return Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, seed);
    }

    public enum Spot { Near, Far }

    // The tended garden with K Homes planted in place of K labs (see the note at the top), and their crawlers.
    static Garden Stable(int seed, int homes, Spot spot, double drain = Tuning.CrawlerDrainPerSecond)
    {
        var garden = Tended(seed);
        garden.Colony.DrainPerSecond = drain;
        garden.CoreBought = Math.Max(garden.CoreBought, Tuning.HomeStep + 1);
        var groves = garden.Nodes.Where(n => n.Spec.Sends == BlobKind.Growth).ToList();
        for (int k = 0; k < homes; k++)
        {
            var labs = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Parent != null).ToList();
            if (labs.Count == 0) throw new InvalidOperationException("no lab left to replace");
            var lab = spot == Spot.Far
                ? labs.MaxBy(n => n.Depth)!
                : labs.MinBy(n => groves.Min(g => Hops(garden, n, g)))!;
            var parent = lab.Parent!;
            garden.Prune(lab);
            var home = garden.GrowBranch(parent, NodeKind.Home) ?? throw new InvalidOperationException("no room for a Home");
            home.Power = home.Store / 2;
        }
        garden.ForgetPrune();
        return garden;
    }

    static int Hops(Garden garden, PlantNode from, PlantNode to) => garden.Colony.FindPath(from, n => n == to)?.Count ?? 999;

    static int Count(Garden garden, NodeKind kind) => garden.Nodes.Count(n => n.Spec.Kind == kind);

    // ==== MEASURING ==== \\

    public sealed record Result(int Groves, int Homes, int Crawlers, int Alive, int Starved, int Eaten, int BerriesGrown,
        double Hours, double LowestHealth, double Seconds, int Researched = 0, int Powered = 0, int Bred = 0, int Danced = 0,
        int Tended = 0, double Wisdom = 0)
    {
        public double BerriesPerHomeHour => BerriesGrown / (Hours * Homes);
        public double EatenPerCrawlerHour => Eaten / (Hours * Crawlers);
    }

    // Leaves the garden alone this long, live (fine, a step at a time) or as a catch-up (coarse), and counts.
    static Result Leave(Garden garden, double hours, bool coarse)
    {
        int crawlers = garden.Colony.Crawlers.Count, homes = Count(garden, NodeKind.Home);
        int berries0 = garden.Tracking.Grown.GetValueOrDefault(NodeKind.Berries), eaten0 = garden.Colony.Eaten;
        int starved0 = garden.Colony.Deaths.GetValueOrDefault(DeathCause.Starved);
        int researched0 = garden.Colony.Researched, powered0 = garden.Colony.Powered;
        int bred0 = garden.Colony.Bred, danced0 = garden.Colony.Danced, tended0 = garden.Colony.Tended;
        double wisdom0 = garden.Colony.WisdomEarned;
        double lowest = garden.Colony.Crawlers.Select(c => c.Health).DefaultIfEmpty(1).Min();
        var clock = Stopwatch.StartNew();
        if (coarse) garden.CatchUp(hours * Hour, cap: double.MaxValue); // (the gates run 72 h, past the game's cap)
        else
        {
            // (A minute at a time, noting the lowest health: a live session's steps are the same whatever the chunks.)
            for (double t = 0; t < hours * Hour; t += 60)
            {
                garden.Grow(60);
                foreach (var c in garden.Colony.Crawlers) lowest = Math.Min(lowest, c.Health);
            }
        }
        clock.Stop();
        if (coarse) lowest = double.NaN; // (not sampled inside a catch-up)
        return new Result(garden.Nodes.Count(n => n.Spec.Sends == BlobKind.Growth), homes, crawlers,
            garden.Colony.Crawlers.Count, garden.Colony.Deaths.GetValueOrDefault(DeathCause.Starved) - starved0,
            garden.Colony.Eaten - eaten0, garden.Tracking.Grown.GetValueOrDefault(NodeKind.Berries) - berries0, hours, lowest,
            clock.Elapsed.TotalSeconds, garden.Colony.Researched - researched0, garden.Colony.Powered - powered0,
            garden.Colony.Bred - bred0, garden.Colony.Danced - danced0, garden.Colony.Tended - tended0,
            garden.Colony.WisdomEarned - wisdom0);
    }

    // The Berries the Homes could grow if every ripe one were taken at once (the supply's ceiling): no crawlers, and
    // each step every ripe Berry on a Home is picked.
    static double Ceiling(Garden garden, double hours)
    {
        foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed);
        var homes = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Home).ToList();
        int picked = 0;
        for (double t = 0; t < hours * Hour; t += Tuning.EconomyStepSeconds * 8)
        {
            garden.Grow(Tuning.EconomyStepSeconds * 8);
            foreach (var home in homes)
                foreach (var berry in home.Fruits.Where(Colony.Ripe).ToList())
                {
                    garden.TakeFruit(berry);
                    picked++;
                }
        }
        return picked / (hours * homes.Count);
    }

    // A crawler's demand: Berries an hour, eating full ones (0.65 each) as it drains.
    static double Demand(double drain = Tuning.CrawlerDrainPerSecond) => drain * Hour / (100 * Tuning.CrawlerEatRatio);

    
    // ==== THE GATE ==== \\

    // The stable garden (seed 1, three Homes in the far labs' places, the worst spots) left alone for three days (the catch-up cap until Dec 10)
    // at the tuned lifespan: no crawler starves, none drops below the hunger line by more than a walk's worth, and the
    // Homes grow more than the crawlers eat.
    [Fact]
    public void AStableGardenFeedsItsCrawlersThroughThreeDaysAway()
    {
        var garden = Stable(1, 3, Spot.Far);
        Assert.Equal(3, garden.Colony.Crawlers.Count);
        var result = Leave(garden, 72, coarse: true);
        Assert.Equal(0, result.Starved);
        Assert.Equal(3, result.Alive);
        Assert.All(garden.Colony.Crawlers, c => Assert.True(c.Health > 0.3));
        Assert.InRange(result.EatenPerCrawlerHour, 0.9 * Demand(), 1.2 * Demand()); // they eat as they drain
        Assert.True(result.BerriesGrown >= result.Eaten);
    }

    // The tuning target (Jeremy, Dec 4): one grove feeds one crawler, with a margin. The tended garden cut down to its
    // first grove, a Home two links from it: three days away (caught up), then a day lived through, noting its lowest
    // health. The crawler eats as it drains and never goes hungry for long.
    [Fact]
    public void OneGroveFeedsOneCrawler()
    {
        var garden = OneGrove(1, 0, Spot.Near, 1);
        var away = Leave(garden, 72, coarse: true);
        Assert.Equal(0, away.Starved);
        Assert.Equal(1, away.Alive);
        Assert.InRange(away.EatenPerCrawlerHour, 0.9 * Demand(), 1.2 * Demand());
        var lived = Leave(garden, 24, coarse: false);
        Assert.Equal(1, lived.Alive);
        Assert.True(lived.LowestHealth > 0.25, $"lowest health {lived.LowestHealth:0.00}");
        // The margin: the same Home, its Berries picked as they ripen, grows at least 1.5 times what a crawler eats.
        Assert.True(Ceiling(OneGrove(1, 0, Spot.Near, 1), 6) > 1.5 * Demand());
    }

    // A garden with no grove grows no Berries: its crawlers eat what's there and starve, live or caught up, at the
    // same time give or take a meal.
    [Fact]
    public void WithoutGrovesCrawlersStarveAndTheCatchUpSaysWhen()
    {
        double DiesAt(bool coarse)
        {
            var garden = Small(3);
            foreach (var grove in garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Grove).ToList()) garden.Prune(grove);
            garden.ForgetPrune();
            foreach (var home in garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Home).ToList())
                garden.GrowFruit(home)!.Power = 100; // one Berry each
            Assert.Equal(3, garden.Colony.Crawlers.Count);
            double hours = 0;
            double chunk = Tuning.CrawlerLifeSeconds / Hour / 20;
            while (garden.Colony.Crawlers.Count > 0 && hours < 10)
            {
                if (coarse) garden.CatchUp(chunk * Hour);
                else garden.Grow(chunk * Hour);
                hours += chunk;
            }
            Assert.Equal(3, garden.Colony.Deaths[DeathCause.Starved]);
            Assert.Equal(3, garden.Colony.Eaten);
            return hours;
        }
        double life = Tuning.CrawlerLifeSeconds / Hour;
        // Born full, they eat their one Berry at half health (+0.65) and starve 1.15 lives later: about 1.65 lives.
        Assert.InRange(DiesAt(coarse: false), 1.5 * life, 1.9 * life);
        Assert.InRange(DiesAt(coarse: true), 1.5 * life, 1.9 * life);
    }

    // The coarse catch-up against living through it, over the catch-up cap: the small garden, several seeds, at the
    // tuned lifespan and at the old 83 s (a meal a minute, the hardest case for the catch-up). Survivors and deaths
    // agree exactly; Berries eaten within 5%.
    [Theory]
    [InlineData(Tuning.CrawlerLifeSeconds)]
    [InlineData(83.0)]
    public void ACatchUpAgreesWithLivingThroughIt(double lifeSeconds)
    {
        var fine = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Small(s, 1 / lifeSeconds), 72, coarse: false)).ToArray();
        var coarse = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Small(s, 1 / lifeSeconds), 72, coarse: true)).ToArray();
        Assert.Equal(fine.Sum(r => r.Alive), coarse.Sum(r => r.Alive));
        Assert.Equal(fine.Sum(r => r.Starved), coarse.Sum(r => r.Starved));
        double eatenFine = fine.Sum(r => r.Eaten), eatenCoarse = coarse.Sum(r => r.Eaten);
        Assert.InRange(eatenCoarse, 0.95 * eatenFine, 1.05 * eatenFine);
    }

    // The same with the carrying jobs learned (step 7d): the small garden with a lab, Research and Power taught.
    // As it is, nothing there falls under half full, so only Research works: survivors and deaths agree exactly, Berries
    // eaten and Notes delivered within 5%. With a Bloomling that won't fill soon (a 1,000,000 target) as a sink, Power
    // has work too; the sink drains the Homes' power and their Berries stop ripening, so there the crawlers never tire
    // (no drain: survival is the first case's) and Notes and Watts delivered agree within 5%.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACatchUpAgreesWithLivingThroughItWhileCarrying(bool sink)
    {
        var fine = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Carrying(s, sink), 72, coarse: false)).ToArray();
        var coarse = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Carrying(s, sink), 72, coarse: true)).ToArray();
        string Say(Result[] r) => $"alive {r.Sum(x => x.Alive)}, starved {r.Sum(x => x.Starved)}, eaten {r.Sum(x => x.Eaten)}, "
            + $"researched {r.Sum(x => x.Researched)}, powered {r.Sum(x => x.Powered)}";
        string both = $"fine: {Say(fine)}; coarse: {Say(coarse)}";
        Console.WriteLine(both);
        Assert.Equal(fine.Sum(r => r.Alive), coarse.Sum(r => r.Alive));
        Assert.Equal(fine.Sum(r => r.Starved), coarse.Sum(r => r.Starved));
        var counts = sink ? new Func<Result, int>[] { r => r.Researched, r => r.Powered } : [r => r.Eaten, r => r.Researched];
        foreach (var count in counts)
        {
            double f = fine.Sum(count), c = coarse.Sum(count);
            Assert.True(f > 1000, both);
            Assert.True(c >= 0.95 * f && c <= 1.05 * f, both);
        }
    }

    // The same with all six jobs learned (step 7d, jobs): the carrying garden, Breed, Dance, Tend and Ponder taught too.
    // Breeding makes the count of crawlers part of the outcome, so survivors (and so births) and deaths must agree
    // exactly; Berries eaten, Notes delivered, tends and wisdom earned within 5%. With the sink, Power and Dance have
    // work too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACatchUpAgreesWithLivingThroughItWithEveryJob(bool sink)
    {
        Garden Make(int seed)
        {
            var garden = Carrying(seed, sink);
            foreach (var job in new[] { CommandKind.Breed, CommandKind.Dance, CommandKind.Tend, CommandKind.Ponder })
                garden.Colony.Learn(job);
            return garden;
        }
        var fine = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Make(s), 72, coarse: false)).ToArray();
        var coarse = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Leave(Make(s), 72, coarse: true)).ToArray();
        string Say(Result[] r) => $"alive {r.Sum(x => x.Alive)}, starved {r.Sum(x => x.Starved)}, bred {r.Sum(x => x.Bred)}, "
            + $"eaten {r.Sum(x => x.Eaten)}, researched {r.Sum(x => x.Researched)}, powered {r.Sum(x => x.Powered)}, "
            + $"danced {r.Sum(x => x.Danced)}, tended {r.Sum(x => x.Tended)}, wisdom {r.Sum(x => x.Wisdom):0}";
        string both = $"fine: {Say(fine)}; coarse: {Say(coarse)}";
        Console.WriteLine(both);
        Assert.Equal(fine.Sum(r => r.Alive), coarse.Sum(r => r.Alive));
        Assert.Equal(fine.Sum(r => r.Starved), coarse.Sum(r => r.Starved));
        Assert.InRange(coarse.Sum(r => r.Bred), 0.95 * fine.Sum(r => r.Bred), 1.05 * fine.Sum(r => r.Bred));
        if (sink) Assert.True(fine.Sum(r => r.Bred) > 10, both); // (as it is, the small garden's supply feeds no more crawlers)
        var counts = sink
            ? new Func<Result, double>[] { r => r.Researched, r => r.Powered, r => r.Danced, r => r.Tended, r => r.Wisdom }
            : [r => r.Eaten, r => r.Researched, r => r.Danced, r => r.Tended, r => r.Wisdom];
        foreach (var count in counts)
        {
            double f = fine.Sum(count), c = coarse.Sum(count);
            Assert.True(f > 1000, both);
            Assert.True(c >= 0.95 * f && c <= 1.05 * f, both);
        }
    }

    // Step 7e: the Shaman (Bless, Buff, Execute) and the Elite (Elite Speed) in the small garden with a lab and its
    // two carrying jobs, crawlers that never tire, a Shaman and a Elite born at the core and one crawler flagged,
    // seeds 1 to 4, 24 hours live and caught up: the survivors and the executions agree exactly, blessings and buffs
    // within 5%.
    [Fact]
    public void ACatchUpAgreesWithLivingThroughItWithTheShaman()
    {
        (int Alive, int Executed, int Blessed, int Buffed, int Researched) Run(int seed, bool coarse)
        {
            var garden = Carrying(seed, sink: true);
            var colony = garden.Colony;
            foreach (var skill in new[] { Skill.Shaman, Skill.Bless2, Skill.Buff, Skill.Execute, Skill.Elite, Skill.EliteSpeed })
                colony.Grant(skill);
            colony.Spawn(garden.Core, CrawlerTypes.Shaman);
            colony.Spawn(garden.Core, CrawlerTypes.Elite);
            garden.FlagCrawler(colony.Crawlers.First(c => c.Type.Kind == CrawlerKind.Crawler));
            Leave(garden, 24, coarse);
            return (colony.Crawlers.Count, colony.Executions, colony.Blessings, colony.ShamanBuffs, colony.Researched);
        }
        var fine = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Run(s, false)).ToArray();
        var coarse = Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(s => Run(s, true)).ToArray();
        string Say((int Alive, int Executed, int Blessed, int Buffed, int Researched)[] r) =>
            $"alive {r.Sum(x => x.Alive)}, executed {r.Sum(x => x.Executed)}, blessed {r.Sum(x => x.Blessed)}, "
            + $"buffed {r.Sum(x => x.Buffed)}, researched {r.Sum(x => x.Researched)}";
        string both = $"fine: {Say(fine)}; coarse: {Say(coarse)}";
        Console.WriteLine(both);
        Assert.Equal(fine.Sum(r => r.Alive), coarse.Sum(r => r.Alive));
        Assert.Equal(4, fine.Sum(r => r.Executed));
        Assert.Equal(4, coarse.Sum(r => r.Executed));
        foreach (var count in new Func<(int, int, int Blessed, int Buffed, int Researched), double>[] { r => r.Blessed, r => r.Buffed, r => r.Researched })
        {
            double f = fine.Sum(count), c = coarse.Sum(count);
            Assert.True(f > 100, both);
            Assert.True(c >= 0.95 * f && c <= 1.05 * f, both);
        }
    }

    // FOODGATE=5: Breed against the food gate (step 7d, jobs). The one-grove sweep (every basic grove of seeds 1-3, a
    // Home near it, one crawler) and the stable gardens (seeds 1-3, 3 Homes near the groves), left alone (caught up):
    // with no jobs, with Breed alone, and with all six, at each margin of BREEDMARGIN (default 1.25,1.5; Breed's
    // supply rule, Tuning.CrawlerBreedMargin) over BREEDHOURS (default 72). Counts the crawlers alive at the end and the
    // most alive at once (sampled each hour), born, starved, and the gardens left with none.
    [Fact]
    public void BreedFoodGate()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "5", "a tuning aid, run by hand (FOODGATE=5)");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        var groves = seeds.SelectMany(s => Enumerable.Range(0, Groves(s)).Select(g => (Seed: s, Grove: g))).ToArray();
        CommandKind[] all = [CommandKind.Research, CommandKind.Power, CommandKind.Breed, CommandKind.Dance, CommandKind.Tend, CommandKind.Ponder];
        var margins = (Environment.GetEnvironmentVariable("BREEDMARGIN") ?? "1.25,1.5").Split(',').Select(s => double.Parse(s, inv)).ToArray();
        double hours = double.Parse(Environment.GetEnvironmentVariable("BREEDHOURS") ?? "72", inv);
        var sets = new List<(string Name, CommandKind[] Jobs, double Margin)> { ("no jobs", [], 0) };
        foreach (double m in margins)
        {
            sets.Add(($"Breed, margin {m}", [CommandKind.Breed], m));
            sets.Add(($"all six, margin {m}", all, m));
        }
        (Result Result, int Most) Run(Garden g, CommandKind[] jobs, double margin)
        {
            foreach (var job in jobs) g.Colony.Learn(job);
            if (margin > 0) g.Colony.BreedMargin = margin;
            int crawlers = g.Colony.Crawlers.Count, most = crawlers, born = g.Colony.Bred, died = g.Colony.Deaths.GetValueOrDefault(DeathCause.Starved);
            int eaten = g.Colony.Eaten;
            for (int h = 0; h < hours; h++)
            {
                g.CatchUp(Hour);
                most = Math.Max(most, g.Colony.Crawlers.Count);
            }
            var r = new Result(0, 0, crawlers, g.Colony.Crawlers.Count, g.Colony.Deaths.GetValueOrDefault(DeathCause.Starved) - died,
                g.Colony.Eaten - eaten, 0, hours, double.NaN, 0, Bred: g.Colony.Bred - born);
            return (r, most);
        }
        foreach (var (name, jobs, margin) in sets)
        {
            var one = groves.AsParallel().AsOrdered().Select(c => Run(OneGrove(c.Seed, c.Grove, Spot.Near, 1), jobs, margin)).ToArray();
            var full = seeds.AsParallel().AsOrdered().Select(s => Run(Stable(s, 3, Spot.Near), jobs, margin)).ToArray();
            string Say((Result Result, int Most)[] r) => $"alive {string.Join("/", r.Select(x => x.Result.Alive))} (most {string.Join("/", r.Select(x => x.Most))}), "
                + $"bred {r.Sum(x => x.Result.Bred)}, starved {r.Sum(x => x.Result.Starved)}, none left {r.Count(x => x.Result.Alive == 0)}/{r.Length}, "
                + $"eaten {r.Average(x => x.Result.Eaten / hours):0}/h a garden";
            text.AppendLine($"{hours} h, {name}: one grove: {Say(one)}");
            text.AppendLine($"{hours} h, {name}: stable K=3: {Say(full)}");
        }
        Assert.Skip(text.ToString());
    }

    // The small garden with a stem from the core bearing a lab (its Notes grown, full), and Research and Power learned;
    // with a sink, a Bloomling beside the lab whose evolution needs 1,000,000 power (Second Path: Power takes a Bloomling first, so it may bloom within the 72 h, and into a flower that never ends; the old default, Core Growth, bloomed an Ember that burned out under a crawler), and crawlers that never tire.
    internal static Garden Carrying(int seed, bool sink)
    {
        var garden = Small(seed, drain: sink ? 0 : Tuning.CrawlerDrainPerSecond);
        garden.Capacity = Capacity.Unlimited;
        var stem = garden.GrowBranch(garden.Core, NodeKind.Stem) ?? throw new InvalidOperationException();
        var lab = garden.GrowBranch(stem, NodeKind.Lab) ?? throw new InvalidOperationException();
        while (garden.GrowFruit(lab) is { } note) note.Power = 100;
        if (sink) (garden.PlantBloomling() ?? throw new InvalidOperationException()).Evolution = new Evolution { Kind = EvolutionKind.SecondPath, Target = 1e6 };
        foreach (var n in garden.Nodes)
            if (!n.Spec.IsFruit && !n.IsBloomling) n.Power = n.Store;
        garden.Colony.Learn(CommandKind.Research);
        garden.Colony.Learn(CommandKind.Power);
        return garden;
    }

    // ==== THE TUNING AID ==== \\

    // The numbers behind the lifespan (run by hand: FOODGATE=1 dotnet test --filter FoodGate): the stable gardens'
    // Berry supply per Home against a crawler's demand, and three days left alone at several lifespans.
    [Fact]
    public void FoodGate()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "1", "a tuning aid, run by hand (FOODGATE=1)");
        var text = new StringBuilder();
        void Log(string line)
        {
            lock (text) text.AppendLine(line);
        }
        int[] seeds = [1, 2, 3];
        var clock = Stopwatch.StartNew();
        Parallel.ForEach(seeds, seed => Tended(seed));
        Log($"Tended gardens grown in {clock.Elapsed.TotalSeconds:0} s");
        foreach (int seed in seeds)
        {
            var g = Tended(seed);
            Log($"seed {seed}: {Count(g, NodeKind.Stem)} stems, {Count(g, NodeKind.Generator)} generators, {Count(g, NodeKind.Lab)} labs, "
                + $"{g.Nodes.Count(n => n.Spec.Sends == BlobKind.Growth)} grove kinds, {g.Nodes.Count(n => !n.Spec.IsFruit)} main, "
                + $"{g.Nodes.Count(n => n.Spec.IsFruit)} fruit, free links {g.Nodes.Count(n => !n.Spec.IsFruit && n.CanBranch)}, "
                + $"forming {g.Nodes.Count(n => n.Forming != null)}, power {g.FullPowerBalance()}");
        }

        // The ceiling: Berries a Home can grow an hour, by how many Homes and where.
        Log("\nSupply ceiling (every ripe Berry taken at once), Berries an hour per Home, over 12 h, seeds 1-3:");
        var ks = new[] { 1, 2, 3, 4, 6, 8 };
        foreach (var spot in new[] { Spot.Near, Spot.Far })
        {
            var rows = ks.Select(k => seeds.AsParallel().Select(s => Ceiling(Stable(s, k, spot), 12)).ToArray()).ToArray();
            Log($"  {spot,-4} " + string.Join("  ", ks.Select((k, i) => $"K={k}: {rows[i].Average():0.0} ({rows[i].Min():0.0}-{rows[i].Max():0.0})")));
        }

        // Three days alone at several lifespans (full to empty), K Homes and crawlers.
        Log($"\nThree days alone (fine), eating at {Tuning.CrawlerEatBelow} health, +{100 * Tuning.CrawlerEatRatio:0.00} a full Berry:");
        foreach (double lifeHours in new[] { 83.0 / 3600, 0.5, 1, 2, 4, 8 })
        {
            double drain = 1 / (lifeHours * Hour);
            foreach (var spot in new[] { Spot.Near, Spot.Far })
                foreach (int k in new[] { 3, 6 })
                {
                    var results = seeds.AsParallel().AsOrdered()
                        .Select(s => Leave(Stable(s, k, spot, drain), 72, coarse: false)).ToArray();
                    Log($"  life {lifeHours * 60,6:0.0} min, demand {Demand(drain),5:0.00}/h, {spot,-4} K={k}: "
                        + $"starved {string.Join("/", results.Select(r => r.Starved))} of {k}, "
                        + $"eaten {results.Average(r => r.EatenPerCrawlerHour):0.00}/h a crawler, "
                        + $"grown {results.Average(r => r.BerriesPerHomeHour):0.00}/h a Home, "
                        + $"lowest health {results.Min(r => r.LowestHealth):0.00}, {results.Average(r => r.Seconds):0} s");
                }
        }
        Log($"\nTotal {clock.Elapsed.TotalSeconds:0} s");
        Assert.Skip(text.ToString());
    }

    // The risks (FOODGATE=2): one Home alone at each lab's spot (its supply ceiling, by its hops to the nearest grove),
    // and three days while the player keeps tending (buying stems, so new leaves and buds compete for growth blobs).
    [Fact]
    public void FoodGateRisks()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "2", "a tuning aid, run by hand (FOODGATE=2)");
        var text = new StringBuilder();
        int[] seeds = [1, 2, 3];
        var spots = new ConcurrentBag<(int Seed, int Hops, int Depth, double Ceiling, string Way)>();
        Parallel.ForEach(seeds, seed =>
        {
            var garden = Tended(seed);
            int labs = garden.Nodes.Count(n => n.Spec.Kind == NodeKind.Lab);
            Parallel.For(0, labs, i =>
            {
                var g = Tended(seed);
                g.CoreBought = Math.Max(g.CoreBought, Tuning.HomeStep + 1);
                var lab = g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab).ElementAt(i);
                var parent = lab.Parent!;
                g.Prune(lab);
                g.ForgetPrune();
                var home = g.GrowBranch(parent, NodeKind.Home)!;
                int hops = g.Nodes.Where(n => n.Spec.Sends == BlobKind.Growth).Min(gr => Hops(g, home, gr));
                var way = string.Join(" < ", (g.Colony.FindPath(home, n => n.Spec.Sends == BlobKind.Growth) ?? []).Select(n => n.Spec.Name));
                double ceiling = Ceiling(g, 12);
                spots.Add((seed, hops, home.Depth, ceiling, $"Home < {way}; after 12 h the Home is {home.Fill:0%} full with {home.Fruits.Count} Berries at {string.Join(", ", home.Fruits.Select(b => b.Fill.ToString("0%")))}, its stem {home.Parent!.Fill:0%}"));
            });
        });
        text.AppendLine("One Home alone in a lab's place: Berries an hour it can grow (ceiling), by hops to the nearest grove kind:");
        foreach (var group in spots.GroupBy(s => Math.Min(s.Hops, 8)).OrderBy(g => g.Key))
            text.AppendLine($"  {group.Key}{(group.Key == 8 ? "+" : "")} hops: {group.Count()} spots, "
                + $"{group.Average(s => s.Ceiling):0.0}/h (lowest {group.Min(s => s.Ceiling):0.0}), "
                + $"under 1.54/h (a 1 h life): {group.Count(s => s.Ceiling < 1.54)}, under 6/h: {group.Count(s => s.Ceiling < 6)}");

        foreach (var s in spots.Where(s => s.Ceiling < 6)) text.AppendLine($"  starved spot, seed {s.Seed}: {s.Way}");

        // Tended on: the player checks in every two hours while awake and buys and grows as in the pacing runs.
        foreach (double lifeHours in new[] { 83.0 / 3600, 1 })
            foreach (var spot in new[] { Spot.Near, Spot.Far })
            {
                var results = seeds.AsParallel().AsOrdered().Select(s =>
                {
                    var g = Stable(s, 3, spot, 1 / (lifeHours * Hour));
                    int eaten0 = g.Colony.Eaten;
                    double lowest = 1;
                    for (double t = 0; t < 72; t += SmartPlayer.CheckHours)
                    {
                        if (SmartPlayer.Awake(t + 7 * 24)) SmartPlayer.Tend(g);
                        for (int m = 0; m < 120; m++)
                        {
                            g.Grow(60);
                            foreach (var c in g.Colony.Crawlers) lowest = Math.Min(lowest, c.Health);
                        }
                    }
                    return (Starved: g.Colony.Deaths.GetValueOrDefault(DeathCause.Starved), Pruned: g.Colony.Deaths.GetValueOrDefault(DeathCause.Pruned),
                        Eaten: (g.Colony.Eaten - eaten0) / 72.0 / 3, Lowest: lowest, Stems: Count(g, NodeKind.Stem));
                }).ToArray();
                text.AppendLine($"Tended 3 days, life {lifeHours * 60:0.0} min, {spot} K=3: starved {string.Join("/", results.Select(r => r.Starved))}, "
                    + $"pruned {string.Join("/", results.Select(r => r.Pruned))}, eaten {results.Average(r => r.Eaten):0.00}/h a crawler, "
                    + $"lowest {results.Min(r => r.Lowest):0.00}, stems after {string.Join("/", results.Select(r => r.Stems))}");
            }
        Assert.Skip(text.ToString());
    }

    // FOODGATE=4: what the jobs' weights would see in the stable garden (seeds 1-3, K Homes near the groves, Research
    // and Power learned), sampled every 10 s over an hour lived through: the core's fill, ripe Berries, crawlers, the
    // parts forming a fruit or a bud, and the share of Notes ripe.
    [Fact]
    public void JobsWeightAid()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "4", "a tuning aid, run by hand (FOODGATE=4)");
        var text = new StringBuilder();
        foreach (int k in new[] { 3, 6 })
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var g = Stable(seed, k, Spot.Near);
                g.Colony.Learn(CommandKind.Research);
                g.Colony.Learn(CommandKind.Power);
                g.Grow(600);
                var core = new List<double>(); var ripe = new List<double>(); var crawlers = new List<double>();
                var fruit = new List<double>(); var buds = new List<double>(); var notes = new List<double>();
                for (int i = 0; i < 360; i++)
                {
                    g.Grow(10);
                    core.Add(g.Core.Fill);
                    ripe.Add(g.Nodes.Count(n => Colony.Ripe(n)));
                    crawlers.Add(g.Colony.Crawlers.Count);
                    fruit.Add(g.Nodes.Count(n => n.FormingFruit));
                    buds.Add(g.Nodes.Count(n => n.FormingBud));
                    int holds = 0, r = 0;
                    foreach (var n in g.Nodes)
                    {
                        if (n.Spec.IsFruit || n.Spec.Fruit != NodeKind.Research) continue;
                        holds += n.MaxFruits;
                        r += n.Fruits.Count(f => Colony.Ripe(f, NodeKind.Research));
                    }
                    notes.Add((double)r / Math.Max(1, holds));
                }
                string S(List<double> xs, string f = "0.0") => $"{xs.Average().ToString(f)} ({xs.Min().ToString(f)}-{xs.Max().ToString(f)})";
                text.AppendLine($"seed {seed} K={k}: core fill {S(core, "0.00")}, core store {g.Core.Store:0}, ripe Berries {S(ripe)}, "
                    + $"crawlers {S(crawlers)}, forming fruit {S(fruit)}, forming buds {S(buds)}, Notes ripe {S(notes, "0.00")}");
            }
        Assert.Skip(text.ToString());
    }

    // FOODGATE=6: what the jobs are worth against the parts (step 7d, jobs). The stable garden (seeds 1-3) as tended, and
    // with 3 Homes near the groves in 3 labs' places and their crawlers taught Research, Power, Dance, Tend and Ponder
    // (not Breed, so the count holds; or JOBS=a,b to pick), each lived through for 6 hours after half an hour's warm-up.
    // Per crawler-hour: its time on each command and each job's output; per part-hour: a lab's genes reaching the core,
    // a generator's power, a grove's growth, a Home's upkeep; and both gardens' totals.
    [Fact]
    public void JobsWorthAid()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "6", "a tuning aid, run by hand (FOODGATE=6)");
        double hours = double.Parse(Environment.GetEnvironmentVariable("WORTHHOURS") ?? "6", System.Globalization.CultureInfo.InvariantCulture);
        var jobs = (Environment.GetEnvironmentVariable("JOBS") ?? "Research,Power,Dance,Tend,Ponder")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<CommandKind>).ToArray();
        var text = new StringBuilder();
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        var lines = seeds.AsParallel().AsOrdered().Select(seed =>
        {
            var sb = new StringBuilder();
            foreach (bool homes in new[] { false, true })
            {
                var g = homes ? Stable(seed, 3, Spot.Near) : Tended(seed);
                foreach (var job in jobs) if (homes) g.Colony.Learn(job);
                foreach (var n in g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Power == 0)) n.Power = n.Store / 2;
                g.Grow(1800);
                var col = g.Colony;
                double genes0 = g.Genes, carried0 = col.GenesCarried, power0 = col.PowerCarried, dance0 = col.DancePower;
                int tended0 = col.Tended, eaten0 = col.Eaten, researched0 = col.Researched, powered0 = col.Powered, danced0 = col.Danced;
                double wisdom0 = col.WisdomEarned, crawlerSeconds = 0, gen = 0, upkeepHomes = 0, groveGrowth = 0, production = 0, upkeep = 0;
                var time = new Dictionary<CommandKind, double>();
                int steps = (int)(hours * Hour / Tuning.EconomyStepSeconds);
                for (int i = 0; i < steps; i++)
                {
                    g.Grow(Tuning.EconomyStepSeconds);
                    foreach (var c in col.Crawlers) time[c.Command] = time.GetValueOrDefault(c.Command) + Tuning.EconomyStepSeconds;
                    crawlerSeconds += col.Crawlers.Count * Tuning.EconomyStepSeconds;
                    if (i % 80 == 0) // (every 30 s)
                    {
                        foreach (var n in g.Nodes)
                        {
                            if (n.Spec.Kind == NodeKind.Generator) gen += Garden.ProductionPerSecond(n) * 30;
                            if (n.Spec.Kind == NodeKind.Home) upkeepHomes += Garden.UpkeepPerSecond(n) * 30;
                            if (n.Spec.Sends == BlobKind.Growth) groveGrowth += Garden.BlobsPerHour(n) * Tuning.BlobGrowth * 30 / Hour;
                            production += Garden.ProductionPerSecond(n) * 30;
                            upkeep += Garden.UpkeepPerSecond(n) * 30;
                        }
                    }
                }
                double ch = crawlerSeconds / Hour;
                int labs = Count(g, NodeKind.Lab), gens = Count(g, NodeKind.Generator), groves = g.Nodes.Count(n => n.Spec.Sends == BlobKind.Growth);
                double labGenes = g.Genes - genes0 - (col.GenesCarried - carried0);
                sb.AppendLine($"seed {seed}, {(homes ? "3 Homes, " + col.Crawlers.Count + " crawlers alive at the end" : "as tended (labs)")}: "
                    + $"{labs} labs, {gens} generators, {groves} groves; genes {(g.Genes - genes0) / hours:0}/h "
                    + $"(labs {labGenes / hours:0}/h, {labGenes / hours / Math.Max(1, labs):0}/h a lab); "
                    + $"generators {gen / hours / Math.Max(1, gens):0} power/h each; groves {groveGrowth / hours / Math.Max(1, groves):0.0} growth/h each; "
                    + $"garden power made {production / hours:0}/h, upkeep {upkeep / hours:0}/h");
                if (!homes) continue;
                sb.AppendLine($"   {ch:0.0} crawler-hours; a crawler-hour: Research {(col.GenesCarried - carried0) / ch:0} genes ({(col.Researched - researched0) / ch:0.0} Notes), "
                    + $"Power {(col.PowerCarried - power0) / ch:0} power ({(col.Powered - powered0) / ch:0.0} Watts), Dance {(col.DancePower - dance0) / ch:0} power ({(col.Danced - danced0) / ch:0.0} dances), "
                    + $"Tend {(col.Tended - tended0) / ch:0.0} tends, "
                    + $"wisdom {(col.WisdomEarned - wisdom0) / ch:0.0} (Ponder's {(col.WisdomEarned - wisdom0 - ch * 60) / ch:0.00}), eats {(col.Eaten - eaten0) / ch:0.0} Berries; "
                    + $"a Home's upkeep {upkeepHomes / hours / 3:0}/h");
                sb.AppendLine("   time: " + string.Join(", ", time.OrderByDescending(t => t.Value).Select(t => $"{t.Key} {t.Value / crawlerSeconds:0%}")));
            }
            return sb.ToString();
        }).ToArray();
        foreach (var l in lines) text.Append(l);
        Assert.Skip(text.ToString());
    }

    // FOODGATE=7: the density sweep (step 7d, jobs). The stable garden (seeds 1-3) with K Homes in the places of the K
    // labs nearest its groves (K from DENSITYK, default 0,1,2,3,5,7), their crawlers taught Research, Power, Dance, Tend
    // and Ponder (not Breed), lived through for 3 hours after half an hour's warm-up. Per K: the labs' genes and the
    // crawlers' genes an hour, the power made against the upkeep, and starvation; so where the total peaks.
    [Fact]
    public void JobsDensityAid()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "7", "a tuning aid, run by hand (FOODGATE=7)");
        var ks = (Environment.GetEnvironmentVariable("DENSITYK") ?? "0,1,2,3,5,7").Split(',').Select(int.Parse).ToArray();
        const double hours = 3;
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        var cases = ks.SelectMany(k => seeds.Select(s => (K: k, Seed: s))).ToArray();
        var results = cases.AsParallel().AsOrdered().Select(c =>
        {
            var g = c.K == 0 ? Tended(c.Seed) : Stable(c.Seed, c.K, Spot.Near);
            foreach (var job in new[] { CommandKind.Research, CommandKind.Power, CommandKind.Dance, CommandKind.Tend, CommandKind.Ponder })
                g.Colony.Learn(job);
            foreach (var n in g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Power == 0)) n.Power = n.Store / 2;
            g.Grow(1800);
            var col = g.Colony;
            double genes0 = g.Genes, carried0 = col.GenesCarried, power0 = col.PowerCarried + col.DancePower, made = 0, upkeep = 0;
            int starved0 = col.Deaths.GetValueOrDefault(DeathCause.Starved);
            int steps = (int)(hours * Hour / Tuning.EconomyStepSeconds);
            for (int i = 0; i < steps; i += 80)
            {
                g.Grow(80 * Tuning.EconomyStepSeconds);
                foreach (var n in g.Nodes)
                {
                    made += Garden.ProductionPerSecond(n) * 30;
                    upkeep += Garden.UpkeepPerSecond(n) * 30;
                }
            }
            double carried = col.GenesCarried - carried0;
            return (c.K, c.Seed, Labs: Count(g, NodeKind.Lab), Crawlers: col.Crawlers.Count, LabGenes: (g.Genes - genes0 - carried) / hours,
                Carried: carried / hours, Delivered: (col.PowerCarried + col.DancePower - power0) / hours, Made: made / hours, Upkeep: upkeep / hours,
                Starved: col.Deaths.GetValueOrDefault(DeathCause.Starved) - starved0, Fill: g.Nodes.Where(n => !n.Spec.IsFruit).Average(n => Math.Min(1, n.Fill)));
        }).ToArray();
        var text = new StringBuilder("K Homes: labs, crawlers alive | genes/h from labs + carried (Research) = total | power made - upkeep, delivered by crawlers | mean fill | starved\n");
        foreach (var r in results)
            text.AppendLine($"K={r.K} seed {r.Seed}: {r.Labs} labs, {r.Crawlers} crawlers | {r.LabGenes:0} + {r.Carried:0} = {r.LabGenes + r.Carried:0} "
                + $"| {r.Made - r.Upkeep:0}/h net, {r.Delivered:0}/h delivered | fill {r.Fill:0%} | starved {r.Starved}");
        Assert.Skip(text.ToString());
    }


    // FOODGATE=8: Research parity (Jeremy, Dec 5). Only Research is learned. The baseline is the stable garden as the
    // smart player tended it (no Homes, no crawlers). Then K Homes and G new groves take labs' places (groves at the
    // labs farthest from any grove, to spread the growth; then Homes at the labs nearest a grove), K from PARITYK
    // (default 0,2,4,6,8,10,12), G = round(K × PARITYGROVES) (default 0.5); the crawlers learn JOBS (default Research); the
    // Homes take PARITYREPLACE's places (default Lab; Generator for the power jobs: Jeremy, Dec 6). Each lived through for 3 hours after half an
    // hour's warm-up, with a Note worth its full power (ResearchRatio 1), so the Notes' power carried is measured and the
    // genes at any ratio r are the labs' + r × that. Per K: working parts (not stems, Homes or fruit) and crawlers per
    // part, the labs' genes (to the core and the Hub: Jeremy, Dec 6), the Notes carried and their power, and the ratio
    // that gives the baseline's genes.
    [Fact]
    public void ResearchParityAid()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "8", "a tuning aid, run by hand (FOODGATE=8)");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var ks = (Environment.GetEnvironmentVariable("PARITYK") ?? "0,2,4,6,8,10,12").Split(',').Select(int.Parse).ToArray();
        double perK = double.Parse(Environment.GetEnvironmentVariable("PARITYGROVES") ?? "0.5", inv);
        double hours = double.Parse(Environment.GetEnvironmentVariable("PARITYHOURS") ?? "3", inv);
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        var cases = ks.SelectMany(k => seeds.Select(s => (K: k, Seed: s))).ToArray();
        var results = cases.AsParallel().AsOrdered().Select(c =>
        {
            int groves = (int)Math.Round(c.K * perK);
            var g = Environment.GetEnvironmentVariable("PARITYUNITS") == "1" ? Units(c.Seed, c.K, int.Parse(Environment.GetEnvironmentVariable("LABS") ?? "0"))
                : Mixed(c.Seed, c.K, groves, Enum.Parse<NodeKind>(Environment.GetEnvironmentVariable("PARITYREPLACE") ?? "Lab"),
                    int.Parse(Environment.GetEnvironmentVariable("PERHOME") ?? "1"), int.Parse(Environment.GetEnvironmentVariable("GROVETOLAB") ?? "0"));
            foreach (var job in (Environment.GetEnvironmentVariable("JOBS") ?? "Research").Split(',').Select(Enum.Parse<CommandKind>)) g.Colony.Learn(job);
            g.Colony.ResearchRatio = 1;
            if (Environment.GetEnvironmentVariable("POWERRATIO") is { } powerRatio) g.Colony.PowerRatio = double.Parse(powerRatio, inv);
            if (Environment.GetEnvironmentVariable("CHARGESECONDS") is { } charge) g.Colony.ChargeSeconds = float.Parse(charge, inv);
            if (Environment.GetEnvironmentVariable("CHARGEBONUS") is { } bonus) g.Colony.ChargeBonus = float.Parse(bonus, inv);
            foreach (var n in g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Power == 0)) n.Power = n.Store / 2;
            g.Grow(1800);
            var col = g.Colony;
            double genes0 = g.Genes, hub0 = g.HubGenes, carried0 = col.GenesCarried, danced0 = col.DancePower, powered0 = col.PowerCarried, net = 0, coreFill = 0;
            int dances0 = col.Danced, watts0 = col.Powered;
            int notes0 = col.Researched, starved0 = col.Deaths.GetValueOrDefault(DeathCause.Starved), eaten0 = col.Eaten;
            for (double t = 0; t < hours * Hour; t += 60)
            {
                g.Grow(60);
                net += g.Nodes.Sum(n => Garden.ProductionPerSecond(n) - Garden.UpkeepPerSecond(n)) * 60;
                coreFill += g.Core.Fill / (hours * 60);
            }
            double carried = (col.GenesCarried - carried0) / hours;
            int working = g.Nodes.Count(n => !n.Spec.IsFruit && n.Spec.Kind is not (NodeKind.Core or NodeKind.Stem or NodeKind.Home or NodeKind.BigStem));
            return (c.K, c.Seed, Groves: g.Nodes.Count(n => n.Spec.Sends == BlobKind.Growth), Labs: Count(g, NodeKind.Lab), Working: working,
                Gens: Count(g, NodeKind.Generator), Crawlers: col.Crawlers.Count, LabGenes: (g.Genes - genes0 + g.HubGenes - hub0) / hours - carried, HubGenes: (g.HubGenes - hub0) / hours, NotePower: carried,
                Notes: (col.Researched - notes0) / hours, Eaten: (col.Eaten - eaten0) / hours, Dances: (col.Danced - dances0) / hours, Watts: (col.Powered - watts0) / hours, Powered: (col.PowerCarried - powered0) / hours,
                Danced: (col.DancePower - danced0) / hours, Net: net / hours, CoreFill: coreFill,
                Starved: col.Deaths.GetValueOrDefault(DeathCause.Starved) - starved0,
                HomeFill: g.Nodes.Where(n => n.Spec.Kind == NodeKind.Home).Select(n => n.Fill).DefaultIfEmpty(0).Average(),
                GroveFill: g.Nodes.Where(n => n.Spec.Kind == NodeKind.Grove).Select(n => n.Fill).DefaultIfEmpty(0).Average(),
                Deaths: string.Join(" ", col.Deaths.Where(d => d.Value > 0).Select(d => $"{d.Key} {d.Value}")));
        }).ToArray();
        var text = new StringBuilder($"PARITYGROVES {perK}, {hours} h. K Homes: groves, labs, working parts, crawlers alive (per part) | labs' genes/h, Notes/h carried (power/h) | ratio for parity | eaten/h, starved\n");
        foreach (var r in results)
        {
            var b = results.First(x => x.K == 0 && x.Seed == r.Seed);
            string parity = r.NotePower > 0 ? $"{(b.LabGenes - r.LabGenes) / r.NotePower:0.000}" : "-";
            text.AppendLine($"K={r.K} seed {r.Seed}: {r.Groves} groves, {r.Labs} labs, {r.Gens} generators, {r.Working} parts, {r.Crawlers} crawlers (1 per {r.Working / Math.Max(1.0, r.Crawlers):0.0}) "
                + $"| {r.LabGenes:0} genes (Hub {r.HubGenes:0}), {r.Notes:0.0} Notes ({r.NotePower:0} power) | parity ratio {parity} | {r.Dances:0} dances ({r.Danced:0} power), {r.Watts:0} Watts ({r.Powered:0} power), power made - upkeep {r.Net:0}, core fill {r.CoreFill:0%} | eaten {r.Eaten:0.0}/h, starved {r.Starved} | all deaths: {r.Deaths} | Home fill {r.HomeFill:0%}, grove fill {r.GroveFill:0%}");
        }
        // The genes at each tried ratio (RATIOS, default 0.05,0.1,0.2,0.5), as K grows: where the total peaks.
        foreach (double ratio in (Environment.GetEnvironmentVariable("RATIOS") ?? "0.05,0.1,0.2,0.5").Split(',').Select(s => double.Parse(s, inv)))
        {
            text.Append($"ratio {ratio}: genes/h by K ({string.Join(",", ks)}):");
            foreach (int seed in seeds)
                text.Append($" seed {seed} " + string.Join(" ", results.Where(r => r.Seed == seed).Select(r => $"{r.LabGenes + ratio * r.NotePower:0}")) + ";");
            text.AppendLine();
        }
        Assert.Skip(text.ToString());
    }

    // The stable garden with G new groves in labs' places, then K Homes in labs' (or, say, generators' with no branch of
    // their own) places (see ResearchParityAid).
    static Garden Mixed(int seed, int homes, int groves, NodeKind homesIn = NodeKind.Lab, int perHome = 1, int grovesToLabs = 0)
    {
        var garden = Tended(seed);
        garden.CoreBought = Math.Max(garden.CoreBought, Tuning.HomeStep + 1);
        PlantNode Replace(Func<List<PlantNode>, List<PlantNode>, PlantNode> pick, NodeKind kind, NodeKind from = NodeKind.Lab)
        {
            var labs = garden.Nodes.Where(n => n.Spec.Kind == from && n.Parent != null && (from == NodeKind.Lab || n.Branches.Count == 0)).ToList();
            if (labs.Count == 0) throw new InvalidOperationException($"no {from} left to replace");
            var growers = garden.Nodes.Where(n => n.Spec.Sends == BlobKind.Growth).ToList();
            var lab = pick(labs, growers);
            var parent = lab.Parent!;
            garden.Prune(lab);
            var part = garden.GrowBranch(parent, kind) ?? throw new InvalidOperationException($"no room for a {kind}");
            part.Power = part.Store / 2;
            return part;
        }
        for (int i = 0; i < groves; i++)
            Replace((labs, growers) => labs.MaxBy(n => growers.Min(g => Hops(garden, n, g)))!, NodeKind.Grove);
        for (int k = 0; k < homes; k++)
        {
            var home = Replace((labs, growers) => labs.MinBy(n => growers.Min(g => Hops(garden, n, g)))!, NodeKind.Home, homesIn);
            if (perHome <= 1) continue;
            // (More crawlers beside its own, PERHOME in all, its Berries grown and ripe so they don't starve at the start.)
            while (garden.GrowFruit(home) is { } berry) berry.Power = berry.Store;
            while (garden.Colony.Crawlers.Count < perHome * (k + 1)) garden.Colony.Spawn(home); // (a Home is born with one only while there are fewer crawlers than Homes)
        }
        // With any Home, GROVETOLAB basic groves (with no branch of their own, the deepest first) made labs (Jeremy, Dec 6).
        for (int i = 0; i < (homes > 0 ? grovesToLabs : 0); i++)
        {
            var grove = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Grove && n.Parent != null && n.Branches.Count == 0)
                .MaxBy(n => n.Depth) ?? throw new InvalidOperationException("no grove left to make a lab");
            var parent = grove.Parent!;
            garden.Prune(grove);
            var lab = garden.GrowBranch(parent, NodeKind.Lab) ?? throw new InvalidOperationException("no room for a lab");
            lab.Power = lab.Store / 2;
        }
        garden.ForgetPrune();
        return garden;
    }

    // Jeremy's Wattkeeper unit (Dec 6: "1 home + 3 groves should sustain 3 wattkeepers"): each of K units takes 4
    // generators' places (generators with no branch of their own, the nearest a grove first), the first becoming a Home
    // and the other three groves, and the Home's crawler gets two more beside it, so 3 crawlers a unit; the Home starts
    // with its Berries ripe
    // (PARITYUNITS=1 in ResearchParityAid).
    static Garden Units(int seed, int units, int labs = 0)
    {
        var garden = Tended(seed);
        garden.CoreBought = Math.Max(garden.CoreBought, Tuning.HomeStep + 1);
        for (int u = 0; u < units; u++)
        {
            PlantNode? home = null;
            foreach (var kind in new[] { NodeKind.Home, NodeKind.Grove, NodeKind.Grove, NodeKind.Grove })
            {
                var growers = garden.Nodes.Where(n => n.Spec.Sends == BlobKind.Growth).ToList();
                var gen = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Generator && n.Parent != null && n.Branches.Count == 0)
                    .MinBy(n => growers.Min(g => Hops(garden, n, g))) ?? throw new InvalidOperationException("no generator left to replace");
                var parent = gen.Parent!;
                garden.Prune(gen);
                var part = garden.GrowBranch(parent, kind) ?? throw new InvalidOperationException($"no room for a {kind}");
                part.Power = part.Store / 2;
                home ??= part;
            }
            // (Its Berries grown and ripe, so the three don't starve before the new groves feed them.)
            while (garden.GrowFruit(home!) is { } berry) berry.Power = berry.Store;
            garden.Colony.Spawn(home!);
            garden.Colony.Spawn(home!);
        }
        // Then, with any unit, LABS more generators made labs (Jeremy, Dec 6: the room the crawlers should free).
        for (int i = 0; i < (units > 0 ? labs : 0); i++)
        {
            var growers = garden.Nodes.Where(n => n.Spec.Sends == BlobKind.Growth).ToList();
            var gen = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Generator && n.Parent != null && n.Branches.Count == 0)
                .MinBy(n => growers.Min(g => Hops(garden, n, g))) ?? throw new InvalidOperationException("no generator left to make a lab");
            var parent = gen.Parent!;
            garden.Prune(gen);
            var lab = garden.GrowBranch(parent, NodeKind.Lab) ?? throw new InvalidOperationException("no room for a lab");
            lab.Power = lab.Store / 2;
        }
        garden.ForgetPrune();
        return garden;
    }
    // ==== ONE GROVE ==== \\

    // The tuning target (Jeremy, Dec 4): one grove feeds one crawler, with a margin. The tended garden cut down to one
    // grove: every other part that sends growth blobs or bears Berries (other groves, Seed Pods, Orchards...) is
    // replaced by a lab, so the passive growth of an untended garden can't bring a second grove; the grove kept is the
    // keep-th basic Grove. Then K Homes in labs' places, nearest the grove ("near") or farthest from it ("far").
    static Garden OneGrove(int seed, int keep, Spot spot, int homes, double drain = Tuning.CrawlerDrainPerSecond)
    {
        var garden = Tended(seed);
        garden.Colony.DrainPerSecond = drain;
        garden.CoreBought = Math.Max(garden.CoreBought, Tuning.HomeStep + 1);
        var groves = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Grove).ToList();
        var grove = groves[keep % groves.Count];
        foreach (var other in garden.Nodes.Where(n => n != grove && n.Parent != null
                     && (n.Spec.Sends is BlobKind.Growth or BlobKind.All || Colony.BearsFood(n))).ToList())
        {
            var parent = other.Parent!;
            garden.Prune(other);
            garden.GrowBranch(parent, NodeKind.Lab);
        }
        for (int k = 0; k < homes; k++)
        {
            var labs = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab).ToList();
            var lab = spot == Spot.Near ? labs.MinBy(n => Hops(garden, n, grove))! : labs.MaxBy(n => Hops(garden, n, grove))!;
            var parent = lab.Parent!;
            garden.Prune(lab);
            var home = garden.GrowBranch(parent, NodeKind.Home) ?? throw new InvalidOperationException("no room for a Home");
            home.Power = home.Store / 2;
        }
        garden.ForgetPrune();
        foreach (var n in garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Power == 0)) n.Power = n.Store / 2;
        return garden;
    }

    static int Groves(int seed) => Tended(seed).Nodes.Count(n => n.Spec.Kind == NodeKind.Grove);

    // FOODGATE=3: Berries one grove can grow for one Home (the ceiling), every grove of seeds 1-3, near and far; then
    // a day alone with one grove and one or two crawlers, at several lifespans.
    [Fact]
    public void OneGroveFoodGate()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "3", "a tuning aid, run by hand (FOODGATE=3)");
        var text = new StringBuilder();
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        var cases = seeds.SelectMany(s => Enumerable.Range(0, Groves(s)).Select(g => (Seed: s, Grove: g))).ToArray();
        text.AppendLine($"{cases.Length} groves in seeds 1-3; one kept at a time.");
        foreach (var spot in new[] { Spot.Near, Spot.Far })
        {
            var ceilings = cases.AsParallel().AsOrdered().Select(c =>
            {
                var g = OneGrove(c.Seed, c.Grove, spot, 1);
                var grove = g.Nodes.First(n => n.Spec.Kind == NodeKind.Grove);
                var home = g.Nodes.First(n => n.Spec.Kind == NodeKind.Home);
                return (Ceiling: Ceiling(g, 12), Hops: Hops(g, home, grove), Fill: grove.Fill);
            }).ToArray();
            text.AppendLine($"  {spot}: ceiling {ceilings.Average(c => c.Ceiling):0.0} Berries/h (lowest {ceilings.Min(c => c.Ceiling):0.0}, "
                + $"highest {ceilings.Max(c => c.Ceiling):0.0}); each: "
                + string.Join(", ", ceilings.Select(c => $"{c.Ceiling:0.0}@{c.Hops}h{c.Fill:0%}")));
        }
        foreach (double lifeMinutes in new[] { 83.0 / 60, 2, Tuning.CrawlerLifeSeconds / 60, 3, 4, 6, 10 })
            foreach (int k in new[] { 1, 2 })
                foreach (var spot in new[] { Spot.Near, Spot.Far })
                {
                    double drain = 1 / (lifeMinutes * 60);
                    var results = cases.AsParallel().AsOrdered().Select(c => Leave(OneGrove(c.Seed, c.Grove, spot, k, drain), 24, coarse: true)).ToArray();
                    text.AppendLine($"life {lifeMinutes,5:0.0} min (demand {Demand(drain),5:0.0}/h), 1 grove : {k} crawler{(k > 1 ? "s" : " ")}, {spot,-4}: "
                        + $"gardens with a death {results.Count(r => r.Starved > 0)}/{results.Length}, crawlers starved {results.Sum(r => r.Starved)}/{k * results.Length}, "
                        + $"eaten {results.Average(r => r.Eaten / r.Hours / k):0.0}/h a crawler");
                }
        Assert.Skip(text.ToString());
    }

    // ==== A SMALL GARDEN ==== \\

    // A small garden for the fast tests: core - stem - stem - stem - stem - stem, a generator and a grove on the first
    // two, Homes on the next three (three crawlers), a second grove at the tip; every leaf, Burr and Watts grown, nothing
    // growing passively, so growth blobs go to the Berries (or fade).
    // (7g: with a Home's upkeep at 10, the three Homes drained more than the branch could carry, and no Berry ripened.
    // Jeremy, Dec 10: power the fixture, as these tests check the catch-up, not the balance. So the last two Homes
    // stand on a stem of their own beside a generator: core - s1 - s2 - s3 - s4 - s5, s4 and s5 each with a side stem
    // bearing a Home and a generator.)
    internal static Garden Small(int seed, double drain = Tuning.CrawlerDrainPerSecond)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.Colony.DrainPerSecond = drain;
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(8, 3, 1);
        garden.CoreBought = Tuning.HomeStep + 1;
        PlantNode Grow(PlantNode on, NodeKind kind) => garden.GrowBranch(on, kind) ?? throw new InvalidOperationException();
        var s1 = Grow(garden.Core, NodeKind.Stem);
        Grow(s1, NodeKind.Generator);
        var s2 = Grow(s1, NodeKind.Stem);
        Grow(s2, NodeKind.Grove);
        var s3 = Grow(s2, NodeKind.Stem);
        Grow(s3, NodeKind.Home);
        var s4 = Grow(s3, NodeKind.Stem);
        var h4 = Grow(s4, NodeKind.Stem);
        Grow(h4, NodeKind.Home);
        Grow(h4, NodeKind.Generator);
        var s5 = Grow(s4, NodeKind.Stem);
        var h5 = Grow(s5, NodeKind.Stem);
        Grow(h5, NodeKind.Home);
        Grow(h5, NodeKind.Generator);
        Grow(s5, NodeKind.Grove);
        foreach (var n in garden.Nodes.ToList())
            if (n.Spec.Kind != NodeKind.Home)
                while (garden.GrowFruit(n) != null) { }
        foreach (var n in garden.Nodes) n.Power = n.Spec.IsFruit ? 100 : n.Store;
        return garden;
    }

    // ==== COST ==== \\

    // The crawlers' headless cost (run by hand: CRAWLERCOST=1): a 250-part garden (a random plant, as --parts grows
    // one, with three Homes) with 0, 10 and 30 crawlers dropped at random parts, an hour of economy steps live and as a
    // catch-up, and the colony's update alone. Crawlers with no food in reach are the costly case: every Eat and Starving
    // is a path search over the whole garden. Then the catch-up against living through it in the stable gardens.
    [Fact]
    public void CrawlerCost()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("CRAWLERCOST") == "1", "a measurement, run by hand (CRAWLERCOST=1)");
        var text = new StringBuilder();
        Garden Make(int crawlers, double drain)
        {
            // (A random plant grown to 250 parts as the --parts stress test grows one, with three Homes and their Berries.)
            var garden = Garden.New(Layout.Radial, 1);
            garden.Colony.DrainPerSecond = drain;
            garden.Capacity = Capacity.Unlimited;
            while (garden.Nodes.Count < 235 && garden.Sprout() != null) { }
            for (int h = 0; h < 3; h++) garden.PlantHome();
            while (garden.Nodes.Count < 250 && garden.Sprout() != null) { }
            foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed);
            foreach (var n in garden.Nodes) n.Power = n.Spec.IsFruit ? 100 : n.Store;
            var main = garden.Nodes.Where(n => !n.Spec.IsFruit).ToList();
            var dice = new Random(5);
            for (int i = 0; i < crawlers; i++) garden.Colony.Spawn(main[dice.Next(main.Count)], health: dice.NextDouble());
            return garden;
        }
        int steps = (int)(Hour / Tuning.EconomyStepSeconds);
        foreach (double life in new[] { 83.0, Tuning.CrawlerLifeSeconds })
            foreach (bool coarse in new[] { false, true })
                foreach (int n in new[] { 0, 10, 30 })
                {
                    var whole = new List<double>();
                    var alone = new List<double>();
                    int parts = 0;
                    for (int run = 0; run < 3; run++)
                    {
                        var garden = Make(n, 1 / life);
                        parts = garden.Nodes.Count;
                        garden.Colony.Coarse = coarse;
                        garden.Grow(60 * Tuning.EconomyStepSeconds); // (warm)
                        var clock = Stopwatch.StartNew();
                        garden.Grow(Hour);
                        whole.Add(clock.Elapsed.TotalMilliseconds * 1000 / steps);
                        // The colony's own share: its update alone, step after step, over the garden as it now stands.
                        clock.Restart();
                        for (int i = 0; i < steps; i++) garden.Colony.Update(Tuning.EconomyStepSeconds);
                        alone.Add(clock.Elapsed.TotalMilliseconds * 1000 / steps);
                    }
                    double Median(List<double> xs) => xs.Order().ElementAt(1);
                    text.AppendLine($"life {life,5:0} s, {(coarse ? "coarse" : "fine  ")}, {parts} parts, {n,2} crawlers: "
                        + $"a step {Median(whole),6:0.0} µs, the crawlers alone {Median(alone),5:0.00} µs a step");
                }
        // The catch-up against living through it, in the stable gardens (seeds 1-3, three far Homes), over 72 h.
        foreach (double life in new[] { 83.0, Tuning.CrawlerLifeSeconds })
            foreach (bool coarse in new[] { false, true })
            {
                var results = new[] { 1, 2, 3 }.AsParallel().AsOrdered()
                    .Select(s => Leave(Stable(s, 3, Spot.Far, 1 / life), 72, coarse)).ToArray();
                text.AppendLine($"72 h, life {life} s, {(coarse ? "coarse" : "fine  ")}: alive {string.Join("/", results.Select(r => r.Alive))}, "
                    + $"starved {string.Join("/", results.Select(r => r.Starved))}, eaten {string.Join("/", results.Select(r => r.Eaten))}, "
                    + $"{results.Average(r => r.Seconds):0.0} s each");
            }
        Assert.Skip(text.ToString());
    }

    // FOODGATE=9: a crawler against a node (Jeremy, Dec 9: "each crawler should give the same benefit as ~1 node; count
    // nodes maxed out with Hub points; count crawlers with no upgrades"). The tended garden (seeds 1-3) with every Hub
    // path at its top level. A node's worth: the genes (core + Hub) lost with one lab, or one generator, pruned (the
    // nearest the core, the middle and the deepest, each alone). A crawler's worth: one Home in the middle lab's place with
    // CRAWLERS crawlers (default 3) that never tire or eat (drain 0: the Home and groves they need are left for later),
    // learning one job each run (NODEJOBS, default Research,Power,Dance,Tend), against the same Home with no job learned. DANCESPLIT=stems: a dance's power to the core and stems only.
    // Each lived through for NODEHOURS (default 3) after an hour's warm-up; jobs at their game values.
    [Fact]
    public void NodeWorthAid()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FOODGATE") == "9", "a tuning aid, run by hand (FOODGATE=9)");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        double hours = double.Parse(Environment.GetEnvironmentVariable("NODEHOURS") ?? "3", inv);
        int crawlers = int.Parse(Environment.GetEnvironmentVariable("CRAWLERS") ?? "3");
        var jobs = (Environment.GetEnvironmentVariable("NODEJOBS") ?? "Research,Power,Dance,Tend").Split(',').ToArray();
        int[] seeds = [1, 2, 3];
        Parallel.ForEach(seeds, seed => Tended(seed));
        // A case: what is done to the Hub-maxed garden. "base"; "lab 0/1/2", "generator 0/1/2" (pruned: nearest the core,
        // middle, deepest; "labs", "generators" all three); "home" (no job); or a job's name.
        string[] kinds = ["base", "lab 0", "lab 1", "lab 2", "labs", "generator 0", "generator 1", "generator 2", "generators", "home", .. jobs];
        // (NODEREPEATS: each case lived through this many times, the crawlers' dice seeded anew after the first; the summary
        // at the end averages a crawler's worth over them, each job against the no-job Home of the same dice.)
        int repeats = int.Parse(Environment.GetEnvironmentVariable("NODEREPEATS") ?? "1");
        var cases = seeds.SelectMany(s => kinds.SelectMany(k => Enumerable.Range(0, repeats).Select(r => (Seed: s, Case: k, Rep: r)))).ToArray();
        var results = cases.AsParallel().AsOrdered().Select(c =>
        {
            var g = Tended(c.Seed);
            foreach (var path in Hubs.Paths) g.HubLevels[path.Kind] = path.MaxLevel;
            // (Saved and loaded, as loading works the levels out: they only take hold as the boosts are next worked out.)
            g = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(JsonSerializer.Serialize(g.ToSave(), SaveJson.Options), SaveJson.Options)!, c.Seed);
            // (NODEGENSOFF: this many generators pruned in every case first, the middle one each time, so the garden is short of power.)
            for (int i = 0; i < int.Parse(Environment.GetEnvironmentVariable("NODEGENSOFF") ?? "0"); i++)
            {
                var gens = g.Nodes.Where(n => n.Spec.Kind == NodeKind.Generator && n.Parent != null).OrderBy(n => n.Depth).ThenBy(n => n.Id).ToList();
                g.Prune(gens[gens.Count / 2]);
                g.ForgetPrune();
            }
            if (c.Rep > 0) g.Colony.Dice = new Random(c.Seed * 1000 + c.Rep);
            int working0 = g.Nodes.Count(n => !n.Spec.IsFruit && n.Spec.Kind is not (NodeKind.Core or NodeKind.Stem or NodeKind.BigStem or NodeKind.Hub));
            if (c.Case.StartsWith("lab") || c.Case.StartsWith("generator"))
            {
                var kind = c.Case.StartsWith("lab") ? NodeKind.Lab : NodeKind.Generator;
                var all = g.Nodes.Where(n => n.Spec.Kind == kind && n.Parent != null).OrderBy(n => n.Depth).ThenBy(n => n.Id).ToList();
                // ("labs", "generators": all three at once, the loss shared by three, for less noise.)
                var picked = new[] { all[0], all[all.Count / 2], all[^1] };
                foreach (var n in c.Case.EndsWith("s") ? picked : [picked[c.Case[^1] - '0']]) g.Prune(n);
                g.ForgetPrune();
            }
            else if (c.Case != "base")
            {
                g.CoreBought = Math.Max(g.CoreBought, Tuning.HomeStep + 1);
                g.Colony.DrainPerSecond = 0;
                // In the middle lab's place (every link is taken; the "home" case, no job, has it too, so the change is the crawlers').
                var labs = g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Parent != null).OrderBy(n => n.Depth).ThenBy(n => n.Id).ToList();
                var lab = labs[labs.Count / 2];
                var parent = lab.Parent!;
                g.Prune(lab);
                g.ForgetPrune();
                var home = g.GrowBranch(parent, NodeKind.Home) ?? throw new InvalidOperationException("no room for a Home");
                home.Power = home.Store;
                while (g.Colony.Crawlers.Count < crawlers) g.Colony.Spawn(home);
                // (Controls, Dec 10: "Dance0", dancers giving nothing; "free", no job but the power of every crawler dancing
                // all the time, a quarter of the core's gen a second each, split evenly over every part.)
                if (c.Case == "Dance0") g.Colony.DanceShare = 0;
                if (c.Case is not ("home" or "free")) g.Colony.Learn(c.Case == "Dance0" ? CommandKind.Dance : Enum.Parse<CommandKind>(c.Case));
                g.Colony.DanceToStems = Environment.GetEnvironmentVariable("DANCESPLIT") == "stems";
            }
            foreach (var n in g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Power == 0)) n.Power = n.Store / 2;
            g.Grow(Hour);
            double sent0 = g.GenesSent;
            int tended0 = g.Colony.Tended;
            double missing = 0;
            double genes0 = g.Genes + g.HubGenes, carried0 = g.Colony.GenesCarried, net = 0, fill = 0, made = 0, upkeep = 0, danced0 = g.Colony.DancePower, free = 0;
            int samples = 0;
            var time = new Dictionary<CommandKind, int>();
            for (double t = 0; t < hours * Hour; t += 60)
            {
                if (c.Case == "free")
                    for (int s = 0; s < 60; s++)
                    {
                        g.Grow(1);
                        var parts = g.Nodes.Where(n => !n.Spec.IsFruit).ToList();
                        double power = Garden.FullProductionPerSecond(g.Core) * Tuning.CrawlerDanceGenShare * crawlers;
                        foreach (var n in parts) n.Power += (float)(power / parts.Count);
                        free += power;
                    }
                else g.Grow(60);
                foreach (var cr in g.Colony.Crawlers) time[cr.Command] = time.GetValueOrDefault(cr.Command) + 1;
                missing += TendCommand.Missing(g) ?? 0;
                made += g.Nodes.Sum(n => Garden.ProductionPerSecond(n)) * 60;
                upkeep += g.Nodes.Sum(n => Garden.UpkeepPerSecond(n)) * 60;
                net += g.Nodes.Sum(n => Garden.ProductionPerSecond(n) - Garden.UpkeepPerSecond(n)) * 60;
                fill += g.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab).Select(n => Math.Min(1.3, n.Fill)).DefaultIfEmpty(0).Average();
                samples++;
            }
            return (c.Seed, c.Case, c.Rep, Sent: (g.GenesSent - sent0) / hours, Genes: (g.Genes + g.HubGenes - genes0) / hours, Carried: (g.Colony.GenesCarried - carried0) / hours,
                Labs: Count(g, NodeKind.Lab), Gens: Count(g, NodeKind.Generator), Working: working0, Net: net / hours, LabFill: fill / samples,
                Alive: g.Colony.Crawlers.Count, HubComplete: g.HubComplete, Levels: g.HubLevelsBought,
                Diag: $"produced {(g.GenesSent - sent0) / hours:0} genes/h, tends {(g.Colony.Tended - tended0) / hours:0}/h ({tended0} in the warm-up), fruit missing {missing / samples:0%}, made {made / hours:0}/h, upkeep {upkeep / hours:0}/h, danced {(g.Colony.DancePower - danced0 + free) / hours:0}/h, parts at the end {g.Nodes.Count(n => !n.Spec.IsFruit)}, fruit {g.Nodes.Count(n => n.Spec.IsFruit)}, time: "
                    + string.Join(" ", time.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value / (double)Math.Max(1, time.Values.Sum()):0%}")));
        }).ToArray();
        var text = new StringBuilder($"Hub maxed, {hours} h, {crawlers} crawlers (no drain). Genes/h (core + Hub); change against base, a node's or a crawler's\n");
        foreach (int seed in seeds)
        {
            var b = results.First(r => r.Seed == seed && r.Case == "base" && r.Rep == 0);
            var home = results.First(r => r.Seed == seed && r.Case == "home" && r.Rep == 0);
            text.AppendLine($"seed {seed}: base {b.Genes:0} genes/h, {b.Labs} labs, {b.Gens} generators, {b.Working} working parts ({b.Genes / b.Working:0} a part), "
                + $"net power {b.Net:0}/h, lab fill {b.LabFill:0%}, Hub complete {b.HubComplete}, Hub levels {b.Levels}");
            foreach (var r in results.Where(r => r.Seed == seed && r.Case != "base" && r.Rep == 0))
            {
                bool job = r.Case != "home" && !r.Case.StartsWith("lab") && !r.Case.StartsWith("generator");
                string worth = job ? $"a crawler {(r.Genes - home.Genes) / crawlers:+0;-0} genes/h ({(r.Genes - home.Genes) / crawlers / (b.Genes / b.Working):0.00} of an average part)"
                    : r.Case == "home" ? "" : $"a node worth {(b.Genes - r.Genes) / (r.Case.EndsWith("s") ? 3 : 1):0} genes/h";
                text.AppendLine($"   {r.Case}: {r.Genes:0} ({r.Genes - b.Genes:+0;-0}) {worth} | carried {r.Carried:0}, net power {r.Net:0}/h, lab fill {r.LabFill:0%}, alive {r.Alive}");
                if (!r.Case.StartsWith("lab") && !r.Case.StartsWith("generator")) text.AppendLine($"      {r.Diag}");
            }
        }
        // A crawler's worth by the genes the labs produced (sent), not those that reached the core or Hub (Jeremy, Dec 10).
        text.AppendLine("By genes produced: a crawler's worth in average parts (job − no-job Home of the same dice), each run, and the mean");
        var byJob = new Dictionary<string, List<double>>();
        foreach (int seed in seeds)
        {
            var b = results.First(r => r.Seed == seed && r.Case == "base" && r.Rep == 0);
            double part = b.Sent / b.Working;
            text.AppendLine($"   seed {seed}: base produced {b.Sent:0} genes/h ({part:0} a part), arrived {b.Genes:0}");
            foreach (var job in jobs)
            {
                var worths = Enumerable.Range(0, repeats).Select(rep =>
                    (results.First(r => r.Seed == seed && r.Case == job && r.Rep == rep).Sent
                        - results.First(r => r.Seed == seed && r.Case == "home" && r.Rep == rep).Sent) / crawlers / part).ToList();
                (byJob.TryGetValue(job, out var list) ? list : byJob[job] = new()).AddRange(worths);
                text.AppendLine($"   seed {seed} {job}: {string.Join(" ", worths.Select(w => w.ToString("+0.00;-0.00")))} | mean {worths.Average():+0.00;-0.00}");
            }
        }
        foreach (var (job, worths) in byJob) text.AppendLine($"   {job} by genes produced, every seed and dice: mean {worths.Average():+0.00;-0.00}");
        if (repeats > 1)
        {
            text.AppendLine($"Over {repeats} dice: a crawler's worth in average parts, each run (job − no-job Home of the same dice), and the mean");
            var all = new Dictionary<string, List<double>>();
            foreach (int seed in seeds)
            {
                var b = results.First(r => r.Seed == seed && r.Case == "base" && r.Rep == 0);
                double part = b.Genes / b.Working;
                foreach (var job in jobs)
                {
                    var worths = Enumerable.Range(0, repeats).Select(rep =>
                        (results.First(r => r.Seed == seed && r.Case == job && r.Rep == rep).Genes
                            - results.First(r => r.Seed == seed && r.Case == "home" && r.Rep == rep).Genes) / crawlers / part).ToList();
                    (all.TryGetValue(job, out var list) ? list : all[job] = new()).AddRange(worths);
                    text.AppendLine($"   seed {seed} {job}: {string.Join(" ", worths.Select(w => w.ToString("+0.00;-0.00")))} | mean {worths.Average():+0.00;-0.00}");
                }
            }
            foreach (var (job, worths) in all) text.AppendLine($"   {job} over every seed and dice: mean {worths.Average():+0.00;-0.00}");
        }
        Assert.Skip(text.ToString());
    }
}

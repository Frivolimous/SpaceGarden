using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7d, the other learned jobs (DESIGN.md, Crawlers > the command table and Built in 7d (jobs)): Breed, Dance, Tend
// and Ponder, their weights (Jeremy, Dec 5), what they do, their edge cases (no food, a full core, nothing forming, a
// death mid-job), and the colony's wisdom. The catch-up's agreement is in FoodGateTests.
public class JobsTests
{
    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - a - b, two stems in a line, every cap open, nothing growing alone, full of power, no crawlers yet.
    static (Garden Garden, PlantNode A, PlantNode B) Line(int seed = 7)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return (garden, a, b);
    }

    // A flower on this part with its fruit grown, each this full.
    static PlantNode Bearing(Garden garden, PlantNode on, NodeKind kind, int fruit = 3, float fill = 1)
    {
        var flower = Add(garden, on, kind);
        flower.Power = flower.Store;
        for (int i = 0; i < fruit; i++) Add(garden, flower, NodeSpecs.All[kind].Fruit!.Value).Power = NodeBase.FruitStore * fill;
        return flower;
    }

    // The colony alone (no economy, so the parts' power stays as set), this long.
    static void Live(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Colony.Update(Tuning.EconomyStepSeconds);
    }

    static Crawler Worker(Garden garden, PlantNode at, CommandKind job, double health = 1)
    {
        garden.Colony.Learn(job);
        var crawler = garden.Colony.Spawn(at, health: health, preference: CommandKind.Wander);
        garden.Colony.SetCommand(crawler, job);
        return crawler;
    }

    static double W(CommandKind kind, Crawler crawler, Garden garden) => Command.All[kind].Weight(crawler, garden.Colony);

    // ==== LEARNING ==== \\

    [Fact]
    public void AllSixJobsCanBeLearned()
    {
        var (garden, _, _) = Line();
        var jobs = Enum.GetValues<CommandKind>().Where(Colony.IsJob).ToArray();
        Assert.Equal([CommandKind.Research, CommandKind.Power, CommandKind.Breed, CommandKind.Dance, CommandKind.Tend,
            CommandKind.Ponder], jobs);
        foreach (var job in jobs) Assert.True(garden.Colony.Learn(job));
        Assert.Equal([.. CrawlerTypes.Crawler.Commands, .. jobs], garden.Colony.CommandsOf(CrawlerTypes.Crawler));
    }

    // ==== BREED ==== \\

    [Fact]
    public void BreedWeighsByRipeBerriesPerCrawlerAndNeverWhenCrawlersOutnumberThem()
    {
        var (garden, a, b) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden)); // no Berry
        var home = Bearing(garden, b, NodeKind.Home, fill: 0.5f); // unripe
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
        home.Fruits[0].Power = 100; // R = 1, C = 1: C >= R
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
        foreach (var berry in home.Fruits) berry.Power = 100; // R = 3, C = 1
        Assert.Equal(10.0 * 3 / (3 + 2), W(CommandKind.Breed, crawler, garden), 9);
        crawler.Preference = CommandKind.Breed;
        Assert.Equal(10.0 * 3 / 5 * 3, W(CommandKind.Breed, crawler, garden), 9); // loved: ×3
        garden.Colony.Spawn(garden.Core); // C = 2: 3 / 7
        Assert.Equal(10.0 * 3 / 7 * 3, W(CommandKind.Breed, crawler, garden), 9);
        garden.Colony.Spawn(garden.Core); // C = 3 = R
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
    }

    // A crawler at 0.4 health eats Berry after Berry until it is past its breeding health, and ends: a child is born
    // the next step, one only, though Berries are left.
    [Fact]
    public void BreedEatsUntilItCanBreedThenOneChildIsBornAndItEnds()
    {
        var (garden, a, b) = Line();
        Bearing(garden, b, NodeKind.Home); // 3 Berries: after two, 1 left for 2 crawlers, so no Breed again
        foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed); // (the Home's)
        var crawler = Worker(garden, garden.Core, CommandKind.Breed, health: 0.4);
        var seen = new List<CommandKind>();
        for (int i = 0; i < 200 && garden.Colony.Bred == 0; i++)
        {
            garden.Colony.Update(Tuning.EconomyStepSeconds);
            seen.Add(crawler.Command);
        }
        Assert.Equal(1, garden.Colony.Bred);
        Assert.Equal(2, garden.Colony.Eaten); // 0.4 + 0.65 = 1.05, then 1.7: past 1.25
        Assert.Equal(2, garden.Colony.Crawlers.Count);
        Assert.InRange(crawler.Health, 0.8, 0.86); // halved
        Assert.Equal(crawler.Health, garden.Colony.Crawlers[1].Health, 9);
        Assert.NotEqual(CommandKind.Breed, seen[^2]); // it had ended before the child came
        Live(garden, 30);
        Assert.Equal(1, garden.Colony.Bred);
    }

    [Fact]
    public void BreedWithNoFoodInReachIsFrustrated()
    {
        var (garden, _, _) = Line();
        var crawler = Worker(garden, garden.Core, CommandKind.Breed);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Breed, crawler.FrustratedBy);
    }

    // ==== DANCE ==== \\

    [Fact]
    public void DanceWeighsMoreAsTheCoreRunsLowAndNotAtAllWhenItIsFull()
    {
        var (garden, _, _) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        var core = garden.Core;
        Assert.Equal(0, W(CommandKind.Dance, crawler, garden));
        core.Power = core.Store * 0.5f;
        Assert.Equal(5 + 40 * 0.5, W(CommandKind.Dance, crawler, garden), 4);
        core.Power = 0;
        Assert.Equal(45, W(CommandKind.Dance, crawler, garden), 4);
        crawler.Preference = CommandKind.Dance;
        Assert.Equal(135, W(CommandKind.Dance, crawler, garden), 4);
    }

    // It walks to the core and hops on it for 7 s, each hop a 20th of the core's store (280 on an 800 core), past full
    // if it must; one that dies mid-dance gives only the hops it finished.
    [Fact]
    public void DanceWalksToTheCoreAndPowersItEvenPastFull()
    {
        var (garden, a, b) = Line();
        var core = garden.Core;
        core.Power = core.Store * 0.9f;
        float before = core.Power;
        var crawler = Worker(garden, b, CommandKind.Dance);
        Live(garden, 2 / Tuning.CrawlerSpeed + 0.1); // the walk: 2 links
        Assert.Equal(core, crawler.At);
        Live(garden, Tuning.CrawlerDanceHops + 0.1);
        Assert.Equal(1, garden.Colony.Danced);
        Assert.Equal(core.Store * 0.05 * 7, garden.Colony.DancePower, 3);
        Assert.Equal(before + core.Store * 0.35f, core.Power, 1);
        Assert.True(core.Fill > 1); // uncapped

        var dying = Worker(garden, core, CommandKind.Dance);
        Live(garden, 3.5);
        garden.Colony.Kill(dying, DeathCause.Executed);
        Live(garden, 5);
        Assert.Equal(1, garden.Colony.Danced);
        Assert.Equal(core.Store * 0.05 * 10, garden.Colony.DancePower, 3); // 7 + 3 hops
    }

    // ==== TEND ==== \\

    [Fact]
    public void TendWeighsByTheEmptySlotsAndBudsFormingAndNotAtAllWithNothingForming()
    {
        var (garden, a, b) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        Bearing(garden, b, NodeKind.Home); // slots: 2 + 2 leaves, 3 Berries (full)
        Assert.Equal(0, W(CommandKind.Tend, crawler, garden)); // nothing forming
        a.Forming = NodeKind.Leaf; // a fruit forming: 4 empty of 7
        Assert.Equal(60.0 * 4 / 7, W(CommandKind.Tend, crawler, garden), 9);
        b.Forming = NodeKind.Lab; // and a bud: 5 of 7
        Assert.Equal(60.0 * 5 / 7, W(CommandKind.Tend, crawler, garden), 9);
        crawler.Preference = CommandKind.Tend;
        Assert.Equal(60.0 * 5 / 7 * 3, W(CommandKind.Tend, crawler, garden), 9);

        var (bare, c, d) = Line(); // only stems: 4 empty slots + 2 buds of 4 = 1.5, capped
        var other = bare.Colony.Spawn(bare.Core, preference: CommandKind.Wander);
        c.Forming = NodeKind.Lab;
        d.Forming = NodeKind.Lab;
        Assert.Equal(60, W(CommandKind.Tend, other, bare), 9);
    }

    // It walks to the nearest part forming something and stands 3 s, then adds three growth blobs' worth: a fruit at
    // 0.8 of its growth completes.
    [Fact]
    public void TendGrowsWhatIsFormingAndMayCompleteIt()
    {
        var (garden, a, b) = Line();
        b.Forming = NodeKind.Leaf;
        b.Growth = 0.8f;
        var crawler = Worker(garden, garden.Core, CommandKind.Tend);
        Live(garden, 2 / Tuning.CrawlerSpeed + Tuning.CrawlerTendSeconds + 0.1);
        Assert.Equal(b, crawler.At);
        Assert.Equal(1, garden.Colony.Tended);
        Assert.Equal(1, garden.Colony.Completed);
        Assert.Single(b.Fruits);
        Assert.Null(b.Forming);

        a.Forming = NodeKind.Lab; // a bud: 0.3 of its 3
        a.Growth = 0;
        garden.Colony.SetCommand(crawler, CommandKind.Tend);
        Live(garden, 1 / Tuning.CrawlerSpeed + Tuning.CrawlerTendSeconds + 0.1);
        Assert.Equal(2, garden.Colony.Tended);
        Assert.Equal(Tuning.CrawlerTendGrowth, a.Growth, 4);
    }

    [Fact]
    public void TendWithNothingFormingIsFrustratedAndAFormingThatEndsFirstGetsNothing()
    {
        var (garden, a, b) = Line();
        var crawler = Worker(garden, garden.Core, CommandKind.Tend);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Tend, crawler.FrustratedBy);

        b.Forming = NodeKind.Leaf;
        garden.Colony.SetCommand(crawler, CommandKind.Tend);
        Live(garden, 1);
        b.Forming = null; // it finished (or was cancelled) on the way
        Live(garden, 2 / Tuning.CrawlerSpeed + Tuning.CrawlerTendSeconds);
        Assert.Equal(0, garden.Colony.Tended);
        Assert.Empty(b.Fruits);
    }

    // ==== PONDER AND WISDOM ==== \\

    [Fact]
    public void PonderWeighsAsWanderDoes()
    {
        var (garden, _, _) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        Assert.Equal(10, W(CommandKind.Ponder, crawler, garden));
        crawler.Preference = CommandKind.Ponder;
        Assert.Equal(30, W(CommandKind.Ponder, crawler, garden));
    }

    // Every living crawler earns 1 a minute; pondering, half as much again. A dead one earns nothing.
    [Fact]
    public void CrawlersEarnWisdomAndPonderingAddsHalf()
    {
        var (garden, _, _) = Line();
        var idler = garden.Colony.Spawn(garden.Core, health: 1);
        var ponderer = Worker(garden, garden.Core, CommandKind.Ponder);
        Assert.Equal(2.5, garden.Colony.WisdomPerMinute, 9);
        Live(garden, Tuning.CrawlerPonderSeconds); // (27 steps: 10.125 s; it may ponder again for the last 0.125 s)
        double lived = 27 * Tuning.EconomyStepSeconds;
        Assert.InRange(garden.Colony.Wisdom, 2 * lived / 60 + 0.5 * 10 / 60 - 1e-9, 2 * lived / 60 + 0.5 * lived / 60 + 1e-9);
        garden.Colony.Kill(idler, DeathCause.Executed);
        garden.Colony.Kill(ponderer, DeathCause.Executed);
        garden.Colony.Spawn(garden.Core, health: 1); // one left: 1 a minute
        double before = garden.Colony.Wisdom;
        Live(garden, 60);
        Assert.Equal(before + 1, garden.Colony.Wisdom, 6);
        Assert.Equal(garden.Colony.Wisdom, garden.Colony.WisdomEarned, 9);
    }

    [Fact]
    public void WisdomIsSaved()
    {
        var (garden, _, _) = Line();
        Assert.Null(garden.ToSave().Wisdom); // none earned yet
        garden.Colony.Spawn(garden.Core);
        Live(garden, 120);
        garden.Colony.Wisdom -= 1.5; // (as if spent)
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7);
        Assert.Equal(garden.Colony.Wisdom, loaded.Colony.Wisdom, 9);
        Assert.Equal(garden.Colony.WisdomEarned, loaded.Colony.WisdomEarned, 9);
        Assert.Equal(0.5, loaded.Colony.Wisdom, 6);
    }
}

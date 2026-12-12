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

    // Breed weighs by the food supply (Jeremy, Dec 5): 10 × (1 − (C + 1) × d × 1.25 ÷ S), S the Berries the growth
    // blobs reaching food-bearers over the last hour could grow and d what a crawler eats in an hour; 0 when that runs
    // out, when C >= the ripe Berries, and for 10 minutes after a crawler went Starving.
    [Fact]
    public void BreedWeighsByTheFoodSupplyAgainstTheColonysNeed()
    {
        var (garden, a, b) = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core, preference: CommandKind.Wander);
        double d = Tuning.CrawlerDrainPerSecond * 3600 / (100 * Tuning.CrawlerEatRatio);
        Assert.Equal(d, colony.BerriesNeeded, 9); // about 40 an hour
        Assert.InRange(d, 39, 40);
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden)); // no Berry
        Bearing(garden, b, NodeKind.Home); // 3 ripe Berries, but no growth blob has reached it
        Assert.Equal(0, colony.FoodBlobs);
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden)); // no supply
        for (int i = 0; i < 2000; i++) colony.FoodBlob(); // 2000 blobs: 200 Berries an hour
        double Expect(int c) => Math.Max(0, 10 * (1 - (c + 1) * d * 1.25 / 200));
        Assert.Equal(Expect(1), W(CommandKind.Breed, crawler, garden), 5);
        crawler.Preference = CommandKind.Breed;
        Assert.Equal(Expect(1) * 3, W(CommandKind.Breed, crawler, garden), 5); // loved: ×3
        colony.Spawn(garden.Core); // C = 2: 3 × 49.5 of 200
        Assert.Equal(Expect(2) * 3, W(CommandKind.Breed, crawler, garden), 5);
        colony.Spawn(garden.Core); // C = 3 = R: 0 whatever the supply
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
        colony.Kill(colony.Crawlers[^1], DeathCause.Executed);
        for (int i = 0; i < 4000; i++) colony.FoodBlob(); // 600 Berries an hour: C = 2, (C + 1) × 49.5 under it
        Assert.True(W(CommandKind.Breed, crawler, garden) > 0);

        // The brake: a crawler goes Starving, and for 10 minutes nobody breeds.
        colony.SetCommand(colony.Crawlers[^1], CommandKind.Starving);
        Assert.True(colony.Hungry);
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
        garden.Tracking.Age += Tuning.CrawlerStarvingBrakeSeconds + 1;
        Assert.False(colony.Hungry);
        Assert.True(W(CommandKind.Breed, crawler, garden) > 0);
        // The supply is the last hour's: an hour on, it has gone.
        garden.Tracking.Age += 3600;
        Assert.Equal(0, colony.FoodBlobs);
        Assert.Equal(0, W(CommandKind.Breed, crawler, garden));
    }

    // The food record is saved, so a loaded garden breeds as it would have.
    [Fact]
    public void TheFoodRecordIsSaved()
    {
        var (garden, _, b) = Line();
        var colony = garden.Colony;
        colony.Spawn(garden.Core);
        for (int i = 0; i < 500; i++) colony.FoodBlob();
        garden.Tracking.Age += 120;
        for (int i = 0; i < 300; i++) colony.FoodBlob();
        colony.SetCommand(colony.Crawlers[0], CommandKind.Starving);
        garden.Tracking.Age += 100;
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7);
        Assert.Equal(800, loaded.Colony.FoodBlobs);
        Assert.True(loaded.Colony.Hungry);
        loaded.Tracking.Age += 3600 - 110; // the first 500 are past the hour, the 300 not yet
        Assert.Equal(300, loaded.Colony.FoodBlobs);
        Assert.False(loaded.Colony.Hungry);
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
    public void DanceWeighsMoreAsTheGardenRunsLowAndNotAtAllWhenItIsFull()
    {
        var (garden, a, b) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        var core = garden.Core;
        var grove = Bearing(garden, b, NodeKind.Grove, fill: 0); // its empty fruit: not counted
        Assert.Equal(0, W(CommandKind.Dance, crawler, garden));
        foreach (var n in new[] { core, a, b, grove }) n.Power = n.Store * 0.5f;
        Assert.Equal(5 + 20 * 0.5, W(CommandKind.Dance, crawler, garden), 4);
        foreach (var n in garden.Nodes) n.Power = 0;
        Assert.Equal(25, W(CommandKind.Dance, crawler, garden), 4);
        crawler.Preference = CommandKind.Dance;
        Assert.Equal(75, W(CommandKind.Dance, crawler, garden), 4);
    }

    // It walks to the core and dances on it for 7 s, all the while adding a share of the core's full power gen a second (half),
    // split evenly over every part (not fruit); one that dies mid-dance gave only for the time it danced.
    [Fact]
    public void DanceWalksToTheCoreAndSplitsAShareOfItsGenOverEveryPart()
    {
        var (garden, a, b) = Line();
        var core = garden.Core;
        var grove = Bearing(garden, b, NodeKind.Grove, fruit: 1, fill: 0);
        var fruit = grove.Fruits[0];
        var parts = new[] { core, a, b, grove };
        foreach (var n in parts) n.Power = n.Store * 0.5f;
        var before = parts.Select(n => n.Power).ToArray();
        double second = Garden.FullProductionPerSecond(core) * Tuning.CrawlerDanceGenShare;
        var crawler = Worker(garden, b, CommandKind.Dance);
        Live(garden, 2 / Tuning.CrawlerSpeed + 0.1); // the walk: 2 links
        Assert.Equal(core, crawler.At);
        Live(garden, Tuning.CrawlerDanceSeconds + 0.1);
        Assert.Equal(1, garden.Colony.Danced);
        garden.Colony.Kill(crawler, DeathCause.Executed); // (the garden is still short: it has begun again)
        double danced = garden.Colony.DancePower;
        Assert.InRange(danced, second * 7, second * 7.7); // 7 s, and a moment of the next
        for (int i = 0; i < parts.Length; i++) Assert.Equal(before[i] + danced / 4, parts[i].Power, 2); // the same to each
        Assert.Equal(0, fruit.Power);

        var dying = Worker(garden, core, CommandKind.Dance);
        Live(garden, 3.5);
        garden.Colony.Kill(dying, DeathCause.Executed);
        Live(garden, 5);
        Assert.Equal(1, garden.Colony.Danced);
        Assert.InRange(garden.Colony.DancePower - danced, second * 3, second * 4); // about 3.5 s (to the step)
    }

    // ==== TEND ==== \

    // 60 × the share of the fruit slots without a fruit (×3 loved); 0 with none missing, or with no grove.
    [Fact]
    public void TendWeighsByTheMissingFruitAndNotAtAllWithNoneMissingOrNoGrove()
    {
        var (garden, a, b) = Line();
        var crawler = garden.Colony.Spawn(garden.Core, preference: CommandKind.Wander);
        Assert.Equal(0, W(CommandKind.Tend, crawler, garden)); // no grove (4 leaves missing)
        var grove = Bearing(garden, b, NodeKind.Grove, fruit: 0);
        var bearers = garden.Nodes.Where(n => !n.Spec.IsFruit && n.Spec.Fruit != null).ToList();
        foreach (var n in bearers)
            while (n.Fruits.Count < n.MaxFruits) Add(garden, n, n.Spec.Fruit!.Value).Power = NodeBase.FruitStore;
        Assert.Equal(0, W(CommandKind.Tend, crawler, garden)); // none missing
        int slots = bearers.Sum(n => n.MaxFruits);
        garden.Prune(grove.Fruits[0]);
        Assert.Equal(60.0 / slots, W(CommandKind.Tend, crawler, garden), 9);
        garden.Prune(a.Fruits[0]);
        Assert.Equal(60.0 * 2 / slots, W(CommandKind.Tend, crawler, garden), 9);
        crawler.Preference = CommandKind.Tend;
        Assert.Equal(60.0 * 2 / slots * 3, W(CommandKind.Tend, crawler, garden), 9);
    }

    // It walks to the nearest grove, and for 7 s bobs about it while the grove sends growth blobs twice as fast.
    [Fact]
    public void TendDoublesTheNearestGrovesGrowthFor7Seconds()
    {
        var (garden, a, b) = Line();
        var grove = Bearing(garden, b, NodeKind.Grove, fruit: 0);
        float rate = Garden.FullBlobsPerHour(grove);
        var crawler = Worker(garden, garden.Core, CommandKind.Tend);
        Live(garden, 3 / Tuning.CrawlerSpeed + 0.1); // core, a, b, the grove
        Assert.Equal(grove, crawler.At);
        Assert.Equal(1, garden.Colony.Tended);
        Assert.Equal(2 * rate, Garden.FullBlobsPerHour(grove), 4);
        Live(garden, 2);
        Assert.Equal(PhaseKind.Loop, crawler.Phase!.Kind); // bobbing about it
        Assert.Equal(grove, crawler.At);
        garden.Colony.Kill(crawler, DeathCause.Executed);
        garden.Grow(Tuning.CrawlerTendSeconds + 0.5); // (the tend counts down with the economy)
        Assert.Equal(0, grove.Tending);
        Assert.Equal(rate, Garden.FullBlobsPerHour(grove), 4);
    }

    // A grove already being tended is passed over for one that isn't; with no grove in reach, Frustrated.
    [Fact]
    public void TendPassesOverAGroveBeingTendedAndWithNoGroveIsFrustrated()
    {
        var (garden, a, b) = Line();
        var crawler = Worker(garden, garden.Core, CommandKind.Tend);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Tend, crawler.FrustratedBy);

        var near = Bearing(garden, a, NodeKind.Grove, fruit: 0);
        var far = Bearing(garden, b, NodeKind.Grove, fruit: 0);
        near.Tending = 100;
        garden.Colony.SetCommand(crawler, CommandKind.Tend);
        Live(garden, 3 / Tuning.CrawlerSpeed + 0.1);
        Assert.Equal(far, crawler.At);
        Assert.Equal(Tuning.CrawlerTendSeconds, far.Tending, 4);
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

    // Ponder wanders slowly (Jeremy, playtest 3): one hop to a neighbour that takes CrawlerPonderSeconds, live and in a
    // catch-up's coarse step alike, pondering all the way.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PonderWandersOneSlowHopForItsTime(bool coarse)
    {
        var (garden, a, _) = Line();
        garden.Colony.Coarse = coarse;
        var ponderer = Worker(garden, garden.Core, CommandKind.Ponder);
        double t = 0, step = Tuning.EconomyStepSeconds;
        garden.Colony.Update(step);
        t += step;
        Assert.Equal(PhaseKind.Walk, ponderer.Phase!.Kind);
        double wisdom = garden.Colony.Wisdom;
        while (t + step < Tuning.CrawlerPonderSeconds - 1e-9)
        {
            garden.Colony.Update(step);
            t += step;
            Assert.Equal(CommandKind.Ponder, ponderer.Command); // thinking all the while
        }
        // Its wisdom while it walked: the base and Ponder's bonus, 1.5 a minute.
        Assert.Equal(1.5 * (t - step) / 60, garden.Colony.Wisdom - wisdom, 6);
        garden.Colony.Update(step); // past its time: arrived, and on to something else
        Assert.Equal(a, ponderer.At); // (the core's only neighbour)
        Assert.NotEqual(CommandKind.Ponder, ponderer.Command);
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
        // (Ponder is learned, so it may roll it and earn up to half as much again.)
        Assert.InRange(garden.Colony.Wisdom, before + 1 - 1e-6, before + 1.5 + 1e-6);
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

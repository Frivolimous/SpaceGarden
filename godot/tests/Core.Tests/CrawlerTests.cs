using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7b, the crawler core (DESIGN.md, Crawlers): the model and its health, the brain and the base commands, claiming,
// spawning when a Home is built, pruning kills, and the save. The food gate and the catch-up are in FoodGateTests.
public class CrawlerTests
{
    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - a - b - c, three stems in a line, the Home Node bought, nothing growing alone, full of power. Crawlers'
    // dice seeded.
    static (Garden Garden, PlantNode A, PlantNode B, PlantNode C) Line(int seed = 7)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(8, 1, 1, WildFlowers: 1);
        garden.CoreBought = Tuning.HomeStep + 1;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        var c = Add(garden, b, NodeKind.Stem);
        Fill(garden);
        return (garden, a, b, c);
    }

    static void Fill(Garden garden)
    {
        foreach (var n in garden.Nodes) n.Power = n.Store;
    }

    // A Home on this part with its Berries grown, ripe (full of power) unless told otherwise.
    static PlantNode Home(Garden garden, PlantNode on, int berries = 3, float fill = 1)
    {
        var home = Add(garden, on, NodeKind.Home);
        home.Power = home.Store;
        for (int i = 0; i < berries; i++) Add(garden, home, NodeKind.Berries).Power = 100 * fill;
        return home;
    }

    static void Run(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds; t += Tuning.EconomyStepSeconds) garden.Grow(Tuning.EconomyStepSeconds);
    }

    // ==== SPAWNING ==== \\

    [Fact]
    public void ACrawlerIsBornWhenAHomeIsBuiltWhileThereAreFewerCrawlersThanHomes()
    {
        var (garden, a, b, c) = Line();
        Assert.Empty(garden.Colony.Crawlers);
        var home = Add(garden, c, NodeKind.Home);
        var crawler = Assert.Single(garden.Colony.Crawlers);
        Assert.Equal(home, crawler.At);
        Assert.Equal(CommandKind.Idle, crawler.Command); // a new crawler starts on Idle
        Assert.Equal(1, crawler.Health);
        Assert.Equal(CommandKind.Wander, crawler.Preference); // the pool is Wander only, for now
        Assert.Equal(CrawlerKind.Crawler, crawler.Type.Kind);

        Add(garden, b, NodeKind.Home);
        Assert.Equal(2, garden.Colony.Crawlers.Count);
    }

    [Fact]
    public void ADeadCrawlerIsNotRespawnedUntilAnotherHomeIsBuilt()
    {
        var (garden, a, b, c) = Line();
        Add(garden, c, NodeKind.Home);
        var home2 = Add(garden, b, NodeKind.Home);
        Assert.Equal(2, garden.Colony.Crawlers.Count);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        Run(garden, 60);
        Assert.Single(garden.Colony.Crawlers); // its Home stands empty
        // Pruning the empty Home and regrowing it brings one back (Jeremy, Dec 4).
        var survivor = garden.Colony.Crawlers[0];
        var empty = survivor.At == home2 || survivor.Next == home2 ? null : home2;
        if (empty != null)
        {
            garden.Prune(empty);
            Add(garden, b, NodeKind.Home);
            Assert.Equal(2, garden.Colony.Crawlers.Count);
        }
    }

    [Fact]
    public void AHomeGrownFromABudSpawnsACrawler()
    {
        var (garden, a, b, c) = Line();
        Assert.True(garden.SproutFrom(c, NodeKind.Home));
        for (int i = 0; i < 2000 && garden.Colony.Crawlers.Count == 0; i++)
        {
            Fill(garden);
            garden.Grow(Tuning.EconomyStepSeconds);
        }
        var crawler = Assert.Single(garden.Colony.Crawlers);
        Assert.Equal(NodeKind.Home, crawler.At.Spec.Kind);
    }

    // ==== HEALTH ==== \\

    [Fact]
    public void HealthDrainsAndACrawlerDiesAtZero()
    {
        var (garden, a, b, c) = Line();
        var crawler = garden.Colony.Spawn(c, health: 0.3);
        double drain = Tuning.CrawlerDrainPerSecond;
        Run(garden, 10);
        Assert.Equal(0.3 - 10 * drain, crawler.Health, 0.02);
        // No food anywhere: it dies of starving after about 0.3 ÷ drain seconds.
        Run(garden, 0.3 / drain + 5);
        Assert.True(crawler.Dead);
        Assert.Equal(DeathCause.Starved, crawler.Cause);
        Assert.Empty(garden.Colony.Crawlers);
    }

    [Fact]
    public void TheOldNumbersAreMadePerSecond()
    {
        Assert.Equal(0.6, Tuning.CrawlerSpeed, 1e-9); // 0.01 a tick
        Assert.Equal(0.012, Tuning.OldCrawlerDrainPerSecond, 1e-9); // 0.0002 a tick: 83 s from full to empty
        Assert.Equal(0.65, 100 * Tuning.CrawlerEatRatio, 1e-9); // a full Berry
        Assert.Equal(1.6, Tuning.CrawlerBreedAbove); // (Breed learned; Jeremy, Dec 10, was 1.25)
    }

    // ==== EATING ==== \\

    [Fact]
    public void AHungryCrawlerWalksToTheNearestRipeBerryAndEatsIt()
    {
        var (garden, a, b, c) = Line();
        var near = Home(garden, b);
        var far = Home(garden, c);
        garden.Colony.Kill(garden.Colony.Crawlers[1], DeathCause.Starved); // (the far Home's)
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        var crawler = garden.Colony.Spawn(a, health: 0.4);
        Run(garden, 20);
        Assert.Equal(1, garden.Colony.Eaten);
        Assert.Equal(2, near.Fruits.Count); // the nearest Home's Berry, used up
        Assert.Equal(3, far.Fruits.Count);
        // A full Berry: +0.65, less the drain over the walk and the meal.
        Assert.Equal(0.4 + 0.65 - 20 * Tuning.CrawlerDrainPerSecond, crawler.Health, 0.02);
    }

    [Fact]
    public void EatingTakesTheWalkGrabAndMeal()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, b);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        var crawler = garden.Colony.Spawn(home, health: 0.4);
        garden.Colony.SetCommand(crawler, CommandKind.Eat); // already at a Home: grab and eat, 1.5 s
        Run(garden, 1.1); // (three steps: 1.125 s)
        Assert.Equal(0, garden.Colony.Eaten);
        Assert.NotNull(crawler.Carrying); // off the plant from the grab
        Assert.Equal(2, home.Fruits.Count);
        Run(garden, 0.5);
        Assert.Equal(1, garden.Colony.Eaten);
        Assert.Null(crawler.Carrying);
    }

    [Fact]
    public void AnUnripeBerryIsNotEatenAndTheCrawlerStarves()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c, berries: 3, fill: 0.6f);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        foreach (var f in home.Fruits) f.Power = 60;
        Assert.DoesNotContain(home.Fruits, Colony.Ripe); // 60% isn't more than 60%
        var crawler = garden.Colony.Spawn(a, health: 0.4);
        garden.Colony.SetCommand(crawler, CommandKind.Eat);
        // No ripe Berry: Starving, walking to the nearest Berry-bearer.
        Assert.Equal(CommandKind.Starving, crawler.Command);
        Assert.Equal([b, c, home], crawler.Plan.Peek().Path);
        home.Fruits[0].Power = 61;
        Assert.True(Colony.Ripe(home.Fruits[0]));
    }

    [Fact]
    public void CrawlersEatBerriesOnAnyPartNotOnlyHomes()
    {
        var (garden, a, b, c) = Line();
        var orchard = garden.GrowWild(NodeKind.Orchard, c)!;
        orchard.Power = orchard.Store;
        for (int i = 0; i < 2; i++) Add(garden, orchard, NodeKind.Berries).Power = 100;
        var crawler = garden.Colony.Spawn(a, health: 0.45); // (one Berry takes it past full: it stops there)
        Run(garden, 15);
        Assert.Equal(1, garden.Colony.Eaten);
        Assert.Single(orchard.Fruits);
    }

    // Eat (Jeremy, Dec 10): at the part it reached it eats on, Berry after Berry, until it is past full health or no
    // unclaimed Berry is left there.
    [Fact]
    public void AHungryCrawlerEatsOnUntilPastFullHealth()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c, berries: 3);
        var crawler = garden.Colony.Crawlers[0];
        crawler.Health = 0.1;
        garden.Colony.SetCommand(crawler, CommandKind.Eat);
        Run(garden, 6);
        Assert.Equal(2, garden.Colony.Eaten); // 0.1 + 0.65 is under full, so a second: past it, it stops
        Assert.Single(home.Fruits);
        Assert.True(crawler.Health > 1);
    }

    [Fact]
    public void AHungryCrawlerEatsOnUntilNoBerryIsLeftThere()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c, berries: 1);
        var crawler = garden.Colony.Crawlers[0];
        crawler.Health = 0.05;
        garden.Colony.SetCommand(crawler, CommandKind.Eat);
        Run(garden, 4);
        Assert.Equal(1, garden.Colony.Eaten);
        Assert.Empty(home.Fruits);
        Assert.True(crawler.Health < 1); // under full, but none left here: it stopped
    }

    [Fact]
    public void AClaimedBerryIsLeftForItsClaimer()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c, berries: 1);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        var first = garden.Colony.Spawn(a, health: 0.4);
        var second = garden.Colony.Spawn(a, health: 0.45);
        garden.Colony.SetCommand(first, CommandKind.Eat);
        garden.Colony.SetCommand(second, CommandKind.Eat);
        Assert.Equal(home.Fruits[0], first.Claimed);
        Assert.Equal(first, home.Fruits[0].ClaimedBy);
        Assert.Equal(CommandKind.Starving, second.Command); // the only Berry is claimed: no food for it
        Run(garden, 10);
        Assert.Equal(1, garden.Colony.Eaten);
        Assert.True(first.Health > 0.9);
        Assert.True(second.Health < 0.45);
    }

    // ==== WALKING ==== \\

    [Fact]
    public void AWanderHopsToANeighbourAtHalfSpeed()
    {
        var (garden, a, b, c) = Line();
        var crawler = garden.Colony.Spawn(b);
        garden.Colony.SetCommand(crawler, CommandKind.Wander);
        Assert.Equal(PhaseKind.Walk, crawler.Plan.Peek().Kind);
        double hop = 1 / (Tuning.CrawlerSpeed * Tuning.CrawlerWanderPace); // 3.3 s a link
        Run(garden, hop * 0.9);
        Assert.Equal(b, crawler.At);
        Assert.Contains(crawler.Next, new[] { a, c });
        Assert.InRange(crawler.Progress, 0.75, 0.95);
        Run(garden, hop * 0.2);
        Assert.NotEqual(b, crawler.At);
    }

    [Fact]
    public void PathsGoToTheNearestPartByLinks()
    {
        var (garden, a, b, c) = Line();
        var side = Add(garden, a, NodeKind.Lab);
        Assert.Equal([a, b, c], garden.Colony.FindPath(garden.Core, n => n == c));
        Assert.Equal([a, side], garden.Colony.FindPath(garden.Core, n => n.Spec.Kind == NodeKind.Lab));
        Assert.Empty(garden.Colony.FindPath(c, n => n == c)!);
        Assert.Null(garden.Colony.FindPath(c, n => n.Spec.Kind == NodeKind.Grove));
    }

    [Fact]
    public void AHungryCrawlerAlwaysEatsAndTheRestIsRolledByWeight()
    {
        var (garden, a, b, c) = Line();
        var crawler = garden.Colony.Spawn(a);
        crawler.Preference = CommandKind.Wander;
        crawler.Health = 0.4;
        Assert.Equal(new Dictionary<CommandKind, double> { [CommandKind.Eat] = 1 }, garden.Colony.Chances(crawler));
        crawler.Health = 1;
        foreach (var kind in new[] { CommandKind.Eat, CommandKind.Frustrated, CommandKind.Starving })
            Assert.Equal(0, Command.All[kind].Weight(crawler, garden.Colony));
        Assert.Equal(30, Command.All[CommandKind.Wander].Weight(crawler, garden.Colony)); // loved: ×3
        Assert.Equal(10, Command.All[CommandKind.Idle].Weight(crawler, garden.Colony));
        var chances = garden.Colony.Chances(crawler);
        Assert.Equal(3.0 / 4, chances[CommandKind.Wander], 9);
        Assert.Equal(1.0 / 4, chances[CommandKind.Idle], 9);
    }

    [Fact]
    public void AWellFedCrawlerWandersAndIdlesAndALovedWanderWinsMore()
    {
        var (garden, a, b, c) = Line();
        var crawler = garden.Colony.Spawn(b);
        var seen = new HashSet<CommandKind>();
        for (int i = 0; i < 4000; i++)
        {
            crawler.Health = 1;
            Fill(garden);
            garden.Grow(Tuning.EconomyStepSeconds);
            seen.Add(crawler.Command);
        }
        Assert.Equal([CommandKind.Wander, CommandKind.Idle], seen.Order());
        // Loved, Wander weighs 30 against Idle's 10: three picks in four.
        crawler.Preference = CommandKind.Wander;
        int wanders = 0;
        for (int i = 0; i < 10000; i++)
            if (garden.Colony.Pick(crawler) == CommandKind.Wander) wanders++;
        Assert.InRange(wanders, 7250, 7750);
    }

    // ==== PRUNING ==== \\

    [Fact]
    public void PruningKillsACrawlerOnACutPart()
    {
        var (garden, a, b, c) = Line();
        var crawler = garden.Colony.Spawn(c);
        var other = garden.Colony.Spawn(a);
        garden.Colony.SetCommand(other, CommandKind.Idle);
        garden.Prune(b);
        Assert.True(crawler.Dead);
        Assert.Equal(DeathCause.Pruned, crawler.Cause);
        Assert.False(other.Dead);
        Assert.Single(garden.Colony.Crawlers);
    }

    [Fact]
    public void PruningKillsACrawlerStepppingOntoACutPartAndWhatItCarriesIsLost()
    {
        var (garden, a, b, c) = Line();
        Home(garden, c);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        var crawler = garden.Colony.Spawn(a);
        garden.Colony.SetCommand(crawler, CommandKind.Starving); // walking a - b - c - Home
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.Equal(a, crawler.At);
        Assert.Equal(b, crawler.Next);
        garden.Prune(b); // the part it stands on stays; its next step goes
        Assert.True(crawler.Dead);
        Assert.Equal(DeathCause.Pruned, crawler.Cause);
    }

    [Fact]
    public void ACrawlerCarryingFoodLosesItWhenPruned()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c);
        var crawler = Assert.Single(garden.Colony.Crawlers);
        crawler.Health = 0.4;
        garden.Colony.SetCommand(crawler, CommandKind.Eat);
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.NotNull(crawler.Carrying);
        garden.Prune(c);
        Assert.True(crawler.Dead);
        Assert.Null(crawler.Carrying);
        Assert.Equal(0, garden.Colony.Eaten);
    }

    [Fact]
    public void APathThroughAPartCutLaterFrustrates()
    {
        var (garden, a, b, c) = Line();
        var side = Add(garden, b, NodeKind.Lab);
        var home = Home(garden, c);
        garden.Colony.Kill(garden.Colony.Crawlers[0], DeathCause.Starved);
        var crawler = garden.Colony.Spawn(garden.Core, health: 0.4);
        garden.Colony.SetCommand(crawler, CommandKind.Eat);
        Assert.Equal(a, crawler.Plan.Peek().Path[0]);
        garden.Grow(Tuning.EconomyStepSeconds);
        garden.Prune(c); // further along its path: it walks on to the gap
        Assert.False(crawler.Dead);
        Run(garden, 3.4); // to b, where the next step is gone
        Assert.False(crawler.Dead);
        Assert.Equal(b, crawler.At);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Eat, crawler.FrustratedBy);
        Assert.True(crawler.FrustratedStepping);
    }

    // ==== SAVES ==== \\

    [Fact]
    public void CrawlersSurviveTheSaveAndStartOnIdle()
    {
        var (garden, a, b, c) = Line();
        var home = Home(garden, c);
        var crawler = Assert.Single(garden.Colony.Crawlers);
        crawler.Health = 0.73;
        crawler.Flagged = true;
        garden.Colony.SetCommand(crawler, CommandKind.Wander);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        Assert.Contains("\"Crawlers\":[{\"Type\":\"Crawler\",\"Preference\":\"Wander\"", json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, seed: 7);
        var back = Assert.Single(loaded.Colony.Crawlers);
        Assert.Equal(0.73, back.Health);
        Assert.True(back.Flagged);
        Assert.Equal(CommandKind.Wander, back.Preference);
        Assert.Equal(CommandKind.Idle, back.Command);
        Assert.Equal(NodeKind.Home, back.At.Spec.Kind);
        Assert.Equal(garden.Colony.Born, loaded.Colony.Born); // loading isn't a birth (the total is saved since 7f)
    }

    [Fact]
    public void AGardenWithoutCrawlersSavesNone()
    {
        var (garden, _, _, _) = Line();
        Assert.Null(garden.ToSave().Crawlers);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        Assert.Empty(Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!).Colony.Crawlers);
    }

    // ==== DICE ==== \\

    [Fact]
    public void SeededGardensRaiseTheSameCrawlers()
    {
        string Story(int seed)
        {
            var (garden, a, b, c) = Line(seed);
            Home(garden, c);
            Home(garden, a);
            var log = new List<string>();
            for (int i = 0; i < 2000; i++)
            {
                Fill(garden);
                garden.Grow(Tuning.EconomyStepSeconds);
                log.Add(string.Join(",", garden.Colony.Crawlers.Select(k => $"{k.Command}@{k.At.Id}:{k.Health:F3}")));
            }
            return string.Join("|", log);
        }
        Assert.Equal(Story(3), Story(3));
        Assert.NotEqual(Story(3), Story(4));
    }

    // ==== DRAWING (7c) ==== \

    // The view eases the bodies between the colony's keyframes (Colony.Moved): each comes with its time inside the step
    // just run, in order, and the last of a step is at its end, so a step behind there's always a pose either side.
    [Fact]
    public void PosesAreReportedInOrderWithinEachStep()
    {
        var (garden, a, b, c) = Line();
        Home(garden, c);
        Home(garden, a);
        var colony = garden.Colony;
        var keys = new List<(Crawler Crawler, double T, double Now, PlantNode At, PlantNode? Next, float Progress)>();
        colony.Moved = (k, t) => keys.Add((k, t, colony.Time, k.At, k.Phase?.Kind == PhaseKind.Walk ? k.Next : null, k.Progress));
        for (int i = 0; i < 1200; i++)
        {
            Fill(garden);
            keys.Clear();
            garden.Grow(Tuning.EconomyStepSeconds);
            foreach (var crawler in colony.Crawlers)
            {
                var mine = keys.Where(k => k.Crawler == crawler).ToList();
                Assert.NotEmpty(mine);
                Assert.Equal(colony.Time, mine[^1].T, 9); // the step's last pose is at its end
                for (int j = 0; j < mine.Count; j++)
                {
                    Assert.InRange(mine[j].T, mine[j].Now - Tuning.EconomyStepSeconds - 1e-9, mine[j].Now + 1e-9);
                    if (j == 0) continue;
                    Assert.True(mine[j].T >= mine[j - 1].T - 1e-9);
                    // Along a link: on the same link further on, or arrived at the part it walked to.
                    if (mine[j - 1].Next is { } next && mine[j].At != next)
                    {
                        Assert.Equal(mine[j - 1].At, mine[j].At);
                        if (mine[j].Next == next) Assert.True(mine[j].Progress >= mine[j - 1].Progress);
                    }
                }
            }
        }
    }

    // Watching doesn't change what happens: the same seed raises the same crawlers with or without the view's hook.
    [Fact]
    public void TheDrawingHookChangesNothing()
    {
        string Story(bool watched)
        {
            var (garden, a, b, c) = Line(5);
            Home(garden, c);
            Home(garden, a);
            int seen = 0;
            if (watched) garden.Colony.Moved = (_, _) => seen++;
            var log = new List<string>();
            for (int i = 0; i < 1500; i++)
            {
                Fill(garden);
                garden.Grow(Tuning.EconomyStepSeconds);
                log.Add(string.Join(",", garden.Colony.Crawlers.Select(k => $"{k.Command}@{k.At.Id}:{k.Health:F4}")));
            }
            Assert.True(!watched || seen > 1500);
            return string.Join("|", log);
        }
        Assert.Equal(Story(false), Story(true));
    }

    // The card's and list's words and colours (DESIGN.md, Crawlers: the command table and the old tooltip).
    [Fact]
    public void CommandsShowInTheirColoursAndWords()
    {
        Assert.Equal(0x07E000u, CommandLook.Rgb(CommandKind.Wander)); // green
        Assert.Equal(0x03AA03u, CommandLook.Rgb(CommandKind.Idle)); // dark green
        Assert.Equal(0x0093FCu, CommandLook.Rgb(CommandKind.Eat)); // blue
        Assert.Equal(0xE02323u, CommandLook.Rgb(CommandKind.Frustrated)); // red
        Assert.Equal(0x004296u, CommandLook.Rgb(CommandKind.Starving)); // dark blue
        foreach (var command in Command.All.Values) Assert.Equal(CommandLook.Rgb(command.Kind), command.Rgb);

        var (garden, a, b, c) = Line();
        Home(garden, c);
        var crawler = Assert.Single(garden.Colony.Crawlers);
        Assert.Equal(10, crawler.Move); // the old speed, 0.01 a tick, × 1000
        Assert.Equal("Loves to Wander", CommandLook.Loves(crawler));
        Assert.Equal("Idle", CommandLook.Action(crawler));
        garden.Colony.Frustrate(crawler, CommandKind.Eat);
        Assert.Equal("Frustrated by Eat", CommandLook.Action(crawler));
        garden.Colony.Frustrate(crawler, CommandKind.Wander, stepping: true);
        Assert.Equal("Frustrated by Wander (path cut)", CommandLook.Action(crawler));
        Assert.Equal("Get executed", CommandLook.Name(CommandKind.GetExecuted));
    }
}

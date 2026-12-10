using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7g (DESIGN.md, Crawlers > Decided in the 7g design; Jeremy, Dec 10): the Home's Hub path, its two wild kinds
// (the Shrine and the Wild Home), their family cut to the Home's drain, and the Lumber Grove renamed the Orchard.
public class HomePathTests
{
    static readonly JsonSerializerOptions Json = SaveJson.Options;

    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - a - b - c - d - e, five stems in a line, every cap open, the Home Node bought, nothing growing alone, full.
    static (Garden Garden, PlantNode[] Line) Make(int seed = 7)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited with { Hubs = 1 };
        garden.CoreBought = Tuning.HomeStep + 1;
        var line = new PlantNode[5];
        var at = garden.Core;
        for (int i = 0; i < line.Length; i++) at = line[i] = Add(garden, at, NodeKind.Stem);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return (garden, line);
    }

    // The levels set, then a Hub planted, which works them out (Garden.UpdateBoosts).
    static PlantNode PlantHubWith(Garden garden, PlantNode on, params (NodeKind Kind, int Level)[] levels)
    {
        foreach (var (kind, level) in levels) garden.HubLevels[kind] = level;
        return Add(garden, on, NodeKind.Hub);
    }

    static void Live(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Colony.Update(Tuning.EconomyStepSeconds);
    }

    // ==== THE ORCHARD ==== \\

    [Fact]
    public void TheLumberGroveIsTheOrchardWithTwoBerriesAndQuickerBlobs()
    {
        var orchard = NodeSpecs.All[NodeKind.Orchard];
        Assert.Equal("Orchard", orchard.Name);
        Assert.Equal(NodeKind.Berries, orchard.Fruit);
        Assert.Equal(2, orchard.MaxFruits); // (was 5)
        Assert.Equal(3600 / 2.8f, orchard.BlobsPerHour, 3); // a blob every 2.8 s (was 3.5)
        Assert.Equal(NodeKind.Grove, orchard.Wild!.Base);
        // With every fruit ripe, the same growth as before: 1.2 × 1/2.8 = 1.5 × 1/3.5.
        Assert.Equal((1 + 5 * 0.1) / 3.5, (1 + 2 * 0.1) / 2.8, 9);
        Assert.Contains("2 Berries", orchard.Description);
        Assert.False(Enum.TryParse<NodeKind>("LumberGrove", out _));
        Assert.All(NodeSpecs.All.Values, s => Assert.DoesNotContain("Lumber", s.Description + s.Name));
        Assert.True(Hubs.HasPath(NodeKind.Orchard)); // its path keeps its numbers
        Assert.Equal("+30% growth; groves +10% growth", Hubs.Path(NodeKind.Orchard).PerLevel);
    }

    // A save from before the rename names it LumberGrove: as a part, a Hub level, a discovery and in the journal.
    [Fact]
    public void AnOlderSaveLoadsItsLumberGroveAsTheOrchard()
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Orchard, line[4]);
        PlantHubWith(garden, line[2], (NodeKind.Orchard, 2));
        garden.Tracking.Log(JournalKind.Discovery, "Wildflower discovered: Orchard");
        string json = JsonSerializer.Serialize(garden.ToSave(), Json)
            .Replace("\"Orchard\"", "\"LumberGrove\"").Replace("discovered: Orchard", "discovered: Lumber Grove");
        Assert.Contains("LumberGrove", json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!);
        Assert.Single(loaded.Nodes, n => n.Spec.Kind == NodeKind.Orchard);
        Assert.Equal(2, loaded.HubLevel(NodeKind.Orchard));
        Assert.True(loaded.Tracking.Discovered.ContainsKey(NodeKind.Orchard));
        Assert.Contains(loaded.Tracking.Journal, e => e.Text == "Wildflower discovered: Orchard");
        Assert.DoesNotContain(loaded.Tracking.Journal, e => e.Text.Contains("Lumber"));
        // The export's columns use the new name.
        Assert.Contains("hub_level_orchard", loaded.Tracking.TotalsCsv(loaded));
    }

    // ==== THE HOME'S PATH ==== \\

    [Fact]
    public void TheHomesUpkeepIsTenAndItsPathTakesEightPercentALevel()
    {
        Assert.Equal(-10, NodeSpecs.All[NodeKind.Home].PowerPerSecond);
        var path = Hubs.Path(NodeKind.Home);
        Assert.Equal([1, 1, 2, 1, 3], path.Costs);
        Assert.Equal("−8% drain", path.PerLevel);

        var (garden, line) = Make();
        var home = Add(garden, line[0], NodeKind.Home);
        Assert.Equal(10, Garden.FullUpkeepPerSecond(home), 3);
        Assert.Equal(3, home.MaxFruits);
        PlantHubWith(garden, line[1], (NodeKind.Home, 2));
        Assert.Equal(10 * (1 - 0.16f), Garden.FullUpkeepPerSecond(home), 3);
        Assert.Equal(3, home.MaxFruits);
    }

    // Each level 8% of the base off (6 a second at level 5), and a Berry at each milestone (3, 4, 5).
    [Theory]
    [InlineData(1, 9.2f, 3)]
    [InlineData(3, 7.6f, 4)]
    [InlineData(4, 6.8f, 4)]
    [InlineData(5, 6.0f, 5)]
    public void TheHomePathCutsItsDrainAndAddsBerriesAtItsMilestones(int level, float upkeep, int berries)
    {
        var (garden, line) = Make();
        var home = Add(garden, line[0], NodeKind.Home);
        PlantHubWith(garden, line[1], (NodeKind.Home, level));
        Assert.Equal(upkeep, Garden.FullUpkeepPerSecond(home), 3);
        Assert.Equal(berries, home.MaxFruits);
        Assert.Equal(NodeSpecs.All[NodeKind.Home].Radius, home.Spec.Radius); // no growth, no crawler stats: nothing else
    }

    // The Shrine's and the Wild Home's paths take a further 2.5% of the base off basic Homes a level: with all three
    // maxed, 55% off, 4.5 a second (Jeremy, Dec 10). The variants' own drain isn't cut.
    [Fact]
    public void EveryHomePathMaxedBringsABasicHomeToFourAndAHalf()
    {
        var (garden, line) = Make();
        var home = Add(garden, line[0], NodeKind.Home);
        var shrine = garden.GrowWild(NodeKind.Shrine, line[1])!;
        var wild = garden.GrowWild(NodeKind.WildHome, line[2])!;
        PlantHubWith(garden, line[3], (NodeKind.Shrine, 3), (NodeKind.WildHome, 3));
        Assert.Equal(10 * (1 - 0.15f), Garden.FullUpkeepPerSecond(home), 3);
        garden.HubLevels[NodeKind.Home] = 4;
        garden.HubPoints = 3;
        garden.Tracking.Discovered.TryAdd(NodeKind.Home, 0);
        Assert.True(garden.BuyHubLevel(NodeKind.Home));
        Assert.Equal(4.5f, Garden.FullUpkeepPerSecond(home), 3);
        Assert.Equal(Tuning.ShrineUpkeep, Garden.FullUpkeepPerSecond(shrine), 3);
        Assert.Equal(Tuning.WildHomeUpkeep, Garden.FullUpkeepPerSecond(wild), 3);
    }

    // The three new paths add 16 points: 108 in all (the doc's old 96 was 92).
    [Fact]
    public void TheHomesThreePathsAddSixteenPoints()
    {
        Assert.Equal(8, Hubs.Path(NodeKind.Home).Costs.Sum());
        Assert.Equal(4, Hubs.Path(NodeKind.Shrine).Costs.Sum());
        Assert.Equal(4, Hubs.Path(NodeKind.WildHome).Costs.Sum());
        Assert.Equal(108, Hubs.TotalPoints);
        // The panel's complete lines.
        Assert.Equal(["−40% drain", "+1 Berry", "+1 Berry"], Hubs.Path(NodeKind.Home).CompleteLines());
        Assert.Equal(["+3 Berries", "Homes −7.5% drain", "+1 Berry"], Hubs.Path(NodeKind.WildHome).CompleteLines());
        Assert.Equal(["+30% wisdom near it", "Homes −7.5% drain", "Reach from 3 links to 4"], Hubs.Path(NodeKind.Shrine).CompleteLines());
    }

    // ==== THE WILD HOME ==== \\

    // 5 Berries at upkeep 16; its path +1 a level and +1 more at level 3 (5, 6, 7, 9), the upkeep never rising.
    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 6)]
    [InlineData(2, 7)]
    [InlineData(3, 9)]
    public void TheWildHomeBearsMoreBerriesForMoreDrain(int level, int berries)
    {
        var spec = NodeSpecs.All[NodeKind.WildHome];
        Assert.Equal(NodeKind.Home, spec.Wild!.Base);
        Assert.False(spec.Wild.BaseSlot); // a wildflower slot only
        Assert.Equal(NodeKind.Berries, spec.Fruit);
        Assert.True(spec.IsHome);

        var (garden, line) = Make();
        var wild = garden.GrowWild(NodeKind.WildHome, line[0])!;
        PlantHubWith(garden, line[1], (NodeKind.WildHome, level));
        Assert.Equal(berries, wild.MaxFruits);
        Assert.Equal(16, Garden.FullUpkeepPerSecond(wild), 3);
        for (int i = 0; i < berries; i++) Add(garden, wild, NodeKind.Berries);
        Assert.Null(garden.GrowFruit(wild));
    }

    // ==== THE SHRINE ==== \\

    [Fact]
    public void TheShrineIsAHomeWithOneBerryAndUpkeepEight()
    {
        var spec = NodeSpecs.All[NodeKind.Shrine];
        Assert.Equal(NodeKind.Home, spec.Wild!.Base);
        Assert.True(spec.IsHome);
        Assert.Equal(1, spec.MaxFruits);
        Assert.Equal(NodeKind.Berries, spec.Fruit);
        Assert.Equal(-8, spec.PowerPerSecond);
        var home = NodeSpecs.All[NodeKind.Home];
        Assert.Equal((home.PowerStore, home.PowerTransferPerSecond, home.MaxLinks, home.Radius, home.PowerWeight),
            (spec.PowerStore, spec.PowerTransferPerSecond, spec.MaxLinks, spec.Radius, spec.PowerWeight));
        Assert.Equal(CodexSection.Wildflowers, NodeSpecs.SectionOf(spec));
    }

    // A crawler standing within 3 links of a Shrine earns 50% more wisdom; at 4 links, none more.
    [Theory]
    [InlineData(0, 1.5)] // on the Shrine's stem: 1 link
    [InlineData(2, 1.5)] // 3 links
    [InlineData(3, 1.0)] // 4 links
    public void ACrawlerNearAShrineEarnsHalfAgainTheWisdom(int stand, double times)
    {
        var (garden, line) = Make();
        var shrine = garden.GrowWild(NodeKind.Shrine, line[0])!;
        garden.Colony.Kill(garden.Colony.Crawlers.Single(), DeathCause.Executed); // (the one born with it)
        var crawler = garden.Colony.Spawn(line[stand], health: 1, preference: CommandKind.Idle);
        garden.Colony.DrainPerSecond = 0;
        Assert.Equal(times, garden.Colony.WisdomPerMinute, 9);
        Assert.Equal(times > 1, garden.Colony.InShrineReach(crawler));
        // A step of it, earned where it stands.
        double before = garden.Colony.Wisdom;
        Live(garden, Tuning.EconomyStepSeconds);
        Assert.Equal(times * Tuning.EconomyStepSeconds / 60, garden.Colony.Wisdom - before, 9);
        Assert.Same(shrine, garden.Nodes.Single(n => n.Spec.Kind == NodeKind.Shrine));
    }

    // Two Shrines in reach give the best one's bonus, not the sum; Ponder's bonus is raised as well.
    [Fact]
    public void ShrinesDontStackAndPonderingIsRaisedToo()
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Shrine, line[0]);
        garden.GrowWild(NodeKind.Shrine, line[1]);
        foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed);
        garden.Colony.Learn(CommandKind.Ponder);
        var ponderer = garden.Colony.Spawn(line[0], health: 1, preference: CommandKind.Wander);
        garden.Colony.SetCommand(ponderer, CommandKind.Ponder);
        double basic = garden.Colony.BaseWisdomPerMinute + garden.Colony.PonderWisdomPerMinute;
        Assert.Equal(basic * 1.5, garden.Colony.WisdomPerMinute, 9);
    }

    // Its path: +10 points a level (60%, 70%, 80%), and at level 3 a link more of reach (3 to 4).
    [Theory]
    [InlineData(1, 0.6, 3)]
    [InlineData(2, 0.7, 3)]
    [InlineData(3, 0.8, 4)]
    public void TheShrinePathRaisesItsBonusAndAtLevelThreeItsReach(int level, double bonus, int reach)
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Shrine, line[0]);
        foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed);
        PlantHubWith(garden, garden.Core, (NodeKind.Shrine, level));
        Assert.Equal(bonus, garden.ShrineBonus, 5);
        Assert.Equal(reach, garden.ShrineReach);
        var far = garden.Colony.Spawn(line[3], health: 1); // 4 links from the Shrine
        Assert.Equal(reach >= 4, garden.Colony.InShrineReach(far));
        Assert.Equal(reach >= 4 ? 1 + bonus : 1, garden.Colony.WisdomPerMinute, 5);
    }

    // A pruned or dormant Hub's levels give nothing: the Shrine is back to 50% and 3 links.
    [Fact]
    public void ADormantHubLeavesTheShrineAtItsBase()
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Shrine, line[0]);
        var hub = PlantHubWith(garden, line[2], (NodeKind.Shrine, 3));
        Assert.Equal(0.8, garden.ShrineBonus, 5);
        garden.Prune(hub);
        Assert.Equal(0.5, garden.ShrineBonus, 5);
        Assert.Equal(3, garden.ShrineReach);
    }

    // Wisdom now depends on where a crawler stands: a catch-up's coarse step (a walk resolving whole, the crawler
    // standing where it set off) must earn about what living through it does. Crawlers that never tire wander a line
    // with a Shrine at one end, so they pass in and out of its reach.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACatchUpEarnsAShrinesWisdomAsLivingThroughItDoes(int seed)
    {
        double Earned(bool coarse, bool shrine)
        {
            var (garden, line) = Make(seed);
            var end = Add(garden, line[4], NodeKind.Stem);
            var more = Add(garden, end, NodeKind.Stem);
            if (shrine) garden.GrowWild(NodeKind.Shrine, line[0]);
            foreach (var c in garden.Colony.Crawlers.ToList()) garden.Colony.Kill(c, DeathCause.Executed);
            garden.Colony.DrainPerSecond = 0;
            garden.Colony.Dice = new Random(seed);
            foreach (var at in new[] { line[0], line[2], line[4], more }) garden.Colony.Spawn(at, health: 1, preference: CommandKind.Wander);
            garden.Colony.Coarse = coarse;
            Live(garden, 4 * 3600);
            return garden.Colony.WisdomEarned;
        }
        double plain = Earned(coarse: false, shrine: false), fine = Earned(coarse: false, shrine: true),
            caught = Earned(coarse: true, shrine: true);
        Assert.InRange(fine / plain, 1.05, 1.5); // the Shrine reaches some of the line
        Assert.InRange(caught / fine, 0.95, 1.05);
    }

    // ==== GROWING THEM ==== \\

    // A planted Home bud may grow wild (the planted chance), into a Shrine or a Wild Home, each taking a wildflower
    // slot; with no slot free it's always a Home.
    [Fact]
    public void APlantedHomeBudCanGrowIntoAShrineOrAWildHome()
    {
        var seen = new HashSet<NodeKind>();
        for (int seed = 1; seed <= 60; seed++)
        {
            var (garden, line) = Make(seed);
            garden.Capacity = garden.Capacity with { WildFlowers = 1 };
            Assert.True(garden.SproutFrom(line[0], NodeKind.Home));
            seen.Add(line[0].Forming!.Value);
        }
        Assert.Equal([NodeKind.Home, NodeKind.Shrine, NodeKind.WildHome], seen.Order());

        var (full, l) = Make();
        full.Capacity = full.Capacity with { WildFlowers = 0 };
        for (int i = 0; i < 20; i++) Assert.Equal(NodeKind.Home, full.RollBud(l[0], NodeKind.Home, passive: false));
    }

    // A Shrine or Wild Home counts as a Home: one growing spawns a crawler while crawlers are fewer than Homes.
    [Fact]
    public void AShrineOrAWildHomeCountsAsAHomeForBirths()
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Shrine, line[0]);
        Assert.Single(garden.Colony.Crawlers);
        garden.GrowWild(NodeKind.WildHome, line[1]);
        Assert.Equal(2, garden.Colony.Crawlers.Count);
        Add(garden, line[2], NodeKind.Home);
        Assert.Equal(3, garden.Colony.Crawlers.Count);
        Assert.All(garden.Nodes.Where(n => n.Spec.IsHome), n => Assert.True(Colony.BearsFood(n))); // their Berries feed crawlers
    }

    // Both save and load by name (on version 9), with their Hub levels.
    [Fact]
    public void TheHomesWildKindsAndPathsSurviveTheSave()
    {
        var (garden, line) = Make();
        garden.GrowWild(NodeKind.Shrine, line[0]);
        garden.GrowWild(NodeKind.WildHome, line[1]);
        PlantHubWith(garden, line[3], (NodeKind.Home, 5), (NodeKind.Shrine, 3), (NodeKind.WildHome, 2));
        string json = JsonSerializer.Serialize(garden.ToSave(), Json);
        Assert.Contains("\"Shrine\"", json);
        Assert.Contains("\"WildHome\"", json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!);
        Assert.Equal(0.8, loaded.ShrineBonus, 5);
        Assert.Equal(7, loaded.Nodes.Single(n => n.Spec.Kind == NodeKind.WildHome).MaxFruits);
        Assert.Equal(5, loaded.HubLevel(NodeKind.Home));
        Assert.Equal(garden.Colony.Crawlers.Count, loaded.Colony.Crawlers.Count);
    }
}

using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// The crawlers' skill map (DESIGN.md, Crawlers > Wisdom and the skill map): the 41 nodes, the sketch's edges,
// the cost curve and the buy rule; then the garden's (7d): buying with the colony's wisdom, the journal, the alert, the save.
public class SkillMapTests
{
    [Fact]
    public void ThereAre41NodesAndTheHub()
    {
        Assert.Equal(42, SkillMap.Nodes.Count);
        Assert.Equal(41, SkillMap.Nodes.Count(n => n.Kind != SkillKind.Hub));
        Assert.Equal(Enum.GetValues<Skill>().Length, SkillMap.Nodes.Count);
        // (Indexed by id.)
        foreach (var node in SkillMap.Nodes) Assert.Equal(node, SkillMap.Node(node.Id));
    }

    [Fact]
    public void TheGroupsMatchTheTable()
    {
        var counts = SkillMap.Nodes.Where(n => n.Kind != SkillKind.Hub).GroupBy(n => n.Group).ToDictionary(g => g.Key, g => g.Count());
        var table = new Dictionary<string, int>
        {
            ["Research"] = 3, ["Ponder"] = 3, ["Power"] = 3, ["Dance"] = 3, ["Tend"] = 3, ["Breed"] = 2, ["Shaman"] = 2,
            ["Buff"] = 1, ["Execute"] = 1, ["Extra Shaman"] = 1, ["Elite"] = 3, ["Extra Elite"] = 1, ["Tend Refresh"] = 1,
            ["Idle to Ponder"] = 1, ["Wisdom"] = 1, ["Sturdy"] = 3, ["Speed"] = 3, ["Eating"] = 3, ["Longevity"] = 3,
        };
        Assert.Equal(table.OrderBy(p => p.Key), counts.OrderBy(p => p.Key));
    }

    // The sketch's edges, read off docs/crawler-skill-map.png node by node: each node's neighbours.
    [Fact]
    public void TheEdgesMatchTheSketch()
    {
        var sketch = new Dictionary<Skill, Skill[]>
        {
            [Skill.Crawlers] = [Skill.Research, Skill.Power, Skill.Tend, Skill.Breed],
            [Skill.Research] = [Skill.Crawlers, Skill.Research2, Skill.Ponder, Skill.Wisdom],
            [Skill.Research2] = [Skill.Research, Skill.Research3],
            [Skill.Research3] = [Skill.Research2],
            [Skill.Ponder] = [Skill.Research, Skill.Ponder2, Skill.IdleToPonder, Skill.Sturdy1],
            [Skill.Ponder2] = [Skill.Ponder, Skill.Ponder3],
            [Skill.Ponder3] = [Skill.Ponder2],
            [Skill.IdleToPonder] = [Skill.Ponder],
            [Skill.Sturdy1] = [Skill.Ponder, Skill.Sturdy2, Skill.Dance],
            [Skill.Sturdy2] = [Skill.Sturdy1, Skill.Sturdy3],
            [Skill.Sturdy3] = [Skill.Sturdy2],
            [Skill.Dance] = [Skill.Sturdy1, Skill.Dance2, Skill.Power],
            [Skill.Dance2] = [Skill.Dance, Skill.Dance3],
            [Skill.Dance3] = [Skill.Dance2],
            [Skill.Power] = [Skill.Crawlers, Skill.Dance, Skill.Power2, Skill.Elite],
            [Skill.Power2] = [Skill.Power, Skill.Power3],
            [Skill.Power3] = [Skill.Power2],
            [Skill.Elite] = [Skill.Power, Skill.EliteSpeed, Skill.EliteHealth, Skill.Speed1],
            [Skill.EliteSpeed] = [Skill.Elite, Skill.ExtraElite],
            [Skill.EliteHealth] = [Skill.Elite, Skill.ExtraElite],
            [Skill.ExtraElite] = [Skill.EliteSpeed, Skill.EliteHealth],
            [Skill.Speed1] = [Skill.Elite, Skill.Speed2, Skill.Tend],
            [Skill.Speed2] = [Skill.Speed1, Skill.Speed3],
            [Skill.Speed3] = [Skill.Speed2],
            [Skill.Tend] = [Skill.Crawlers, Skill.Speed1, Skill.Tend2, Skill.TendRefresh, Skill.Eating1],
            [Skill.Tend2] = [Skill.Tend, Skill.Tend3],
            [Skill.Tend3] = [Skill.Tend2],
            [Skill.TendRefresh] = [Skill.Tend],
            [Skill.Breed] = [Skill.Crawlers, Skill.Breed2, Skill.Eating1, Skill.Longevity1],
            [Skill.Breed2] = [Skill.Breed],
            [Skill.Eating1] = [Skill.Tend, Skill.Breed, Skill.Eating2],
            [Skill.Eating2] = [Skill.Eating1, Skill.Eating3],
            [Skill.Eating3] = [Skill.Eating2],
            [Skill.Longevity1] = [Skill.Breed, Skill.Longevity2, Skill.Shaman],
            [Skill.Longevity2] = [Skill.Longevity1, Skill.Longevity3],
            [Skill.Longevity3] = [Skill.Longevity2],
            [Skill.Wisdom] = [Skill.Research, Skill.Shaman],
            [Skill.Shaman] = [Skill.Longevity1, Skill.Wisdom, Skill.Buff, Skill.Execute, Skill.Bless2],
            [Skill.Buff] = [Skill.Shaman],
            [Skill.Execute] = [Skill.Shaman],
            [Skill.Bless2] = [Skill.Shaman, Skill.ExtraShaman],
            [Skill.ExtraShaman] = [Skill.Bless2],
        };
        Assert.Equal(42, sketch.Count);
        foreach (var (id, expected) in sketch)
            Assert.Equal(expected.Order(), SkillMap.Neighbours(id).Order());
        Assert.Equal(46, SkillMap.Edges.Count);
        // No edge twice, none to itself.
        Assert.Equal(46, SkillMap.Edges.Select(e => e.A < e.B ? e : (e.B, e.A)).Distinct().Count());
        Assert.DoesNotContain(SkillMap.Edges, e => e.A == e.B);
    }

    [Fact]
    public void TheHubTouchesTheFourFirstJobs() =>
        Assert.Equal(new[] { Skill.Research, Skill.Power, Skill.Tend, Skill.Breed }.Order(), SkillMap.Neighbours(Skill.Crawlers).Order());

    [Fact]
    public void EveryNodeIsReachableFromTheHub()
    {
        var seen = new HashSet<Skill> { Skill.Crawlers };
        var queue = new Queue<Skill>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var next in SkillMap.Neighbours(at))
                if (seen.Add(next)) queue.Enqueue(next);
        Assert.Equal(42, seen.Count);
    }

    // DESIGN.md: for 41 nodes the whole map costs about 800 × c, and the last node about 47 × c.
    [Fact]
    public void FortyOnePurchasesCostAbout800TimesTheBase()
    {
        double total = Enumerable.Range(1, 41).Sum(n => SkillMap.Cost(n, 1));
        Assert.Equal(799.57, total, 0.01);
        Assert.Equal(47, SkillMap.Cost(41, 1), 0.5);
        Assert.Equal(1, SkillMap.Cost(1, 1), 1e-9);
        Assert.Equal(120, Tuning.SkillBaseCost); // the draft: 2 crawler-hours
    }

    // Jeremy, Dec 12 (playtest 3): the first node costs 5 and the first few ramp fast, doubling, until the curve.
    [Fact]
    public void TheFirstNodesRampFromFiveUntilTheyMeetTheCurve()
    {
        double[] early = [5, 10, 20, 40, 80, 160, 320, 640];
        for (int n = 1; n <= early.Length; n++) Assert.Equal(early[n - 1], SkillMap.Cost(n), 1e-9);
        for (int n = 9; n <= 41; n++) Assert.Equal(SkillMap.Cost(n, Tuning.SkillBaseCost), SkillMap.Cost(n), 1e-9);
    }

    [Fact]
    public void ANodeCanBeBoughtOnlyNextToOneOwned()
    {
        var state = new SkillState();
        double wisdom = 1_000_000;
        Assert.True(state.Owns(Skill.Crawlers));
        Assert.Equal(0, state.Bought);
        // The first purchase is one of the hub's four jobs.
        var first = SkillMap.Nodes.Where(n => state.CanBuy(n.Id, wisdom)).Select(n => n.Id).Order();
        Assert.Equal(new[] { Skill.Research, Skill.Power, Skill.Tend, Skill.Breed }.Order(), first);
        Assert.Null(state.Buy(Skill.Ponder, wisdom)); // not next to anything owned
        Assert.Null(state.Buy(Skill.Crawlers, wisdom)); // owned already
        Assert.Equal(wisdom - SkillMap.Cost(1), state.Buy(Skill.Research, wisdom)!.Value, 1e-6);
        Assert.Null(state.Buy(Skill.Research, wisdom)); // no buying twice
        Assert.True(state.CanBuy(Skill.Ponder, wisdom));
        Assert.True(state.CanBuy(Skill.Wisdom, wisdom));
        Assert.False(state.CanBuy(Skill.Shaman, wisdom)); // needs Wisdom+ or Longevity I
        Assert.NotNull(state.Buy(Skill.Wisdom, wisdom));
        Assert.True(state.CanBuy(Skill.Shaman, wisdom));
        Assert.Equal(2, state.Bought);
        Assert.Equal([Skill.Research, Skill.Wisdom], state.Order);
        Assert.Equal(SkillMap.Cost(3), state.NextCost, 1e-9);
        Assert.Equal(SkillMap.Cost(1) + SkillMap.Cost(2), state.Spent, 1e-9);
    }

    [Fact]
    public void ANodeNeedsTheWisdom()
    {
        var state = new SkillState();
        Assert.True(state.CanReach(Skill.Breed));
        Assert.False(state.CanBuy(Skill.Breed, 4));
        Assert.False(state.AnyAffordable(4));
        Assert.Null(state.Buy(Skill.Breed, 4));
        Assert.True(state.AnyAffordable(5));
        Assert.Equal(0, state.Buy(Skill.Breed, 5)!.Value, 1e-9);
    }

    // Buying the whole map in any order that the rule allows spends the same; then nothing is left to buy.
    [Fact]
    public void TheWholeMapCanBeBought()
    {
        var state = new SkillState();
        double wisdom = 1e9;
        var rng = new Random(7);
        while (state.Bought < 41)
        {
            var open = SkillMap.Nodes.Where(n => state.CanBuy(n.Id, wisdom)).ToList();
            Assert.NotEmpty(open);
            wisdom = state.Buy(open[rng.Next(open.Count)].Id, wisdom)!.Value;
        }
        double spent = 1e9 - wisdom;
        Assert.Equal(Enumerable.Range(1, 41).Sum(n => SkillMap.Cost(n)), spent, 1e-3);
        Assert.Equal(spent, state.Spent, 1e-3);
        Assert.False(state.AnyAffordable(1e12));
    }

    // ==== IN THE GARDEN (7d) ==== \

    // A garden whose colony has this much wisdom.
    static Garden WithWisdom(double wisdom)
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.Colony.Wisdom = wisdom;
        garden.Colony.WisdomEarned = wisdom;
        return garden;
    }

    // The garden buys a node with the colony's wisdom, next to one owned, and the journal says so.
    [Fact]
    public void TheGardenBuysANodeWithTheColonysWisdom()
    {
        var garden = WithWisdom(12);
        var colony = garden.Colony;
        Assert.True(colony.Owns(Skill.Crawlers));
        Assert.False(colony.Owns(Skill.Research));
        Assert.False(garden.BuySkill(Skill.Ponder)); // not next to one owned
        Assert.True(garden.BuySkill(Skill.Research));
        Assert.True(colony.Owns(Skill.Research));
        Assert.Equal(12 - SkillMap.Cost(1), colony.Wisdom, 1e-9);
        Assert.Equal(12, colony.WisdomEarned); // earned is a lifetime total: spending leaves it
        var line = garden.Tracking.Journal.Last();
        Assert.Equal(JournalKind.Learned, line.Kind);
        Assert.Equal("Skill learned: Research", line.Text);
        int lines = garden.Tracking.Journal.Count;
        Assert.False(garden.BuySkill(Skill.Ponder)); // 7 left: short of the second node's cost
        Assert.False(colony.Owns(Skill.Ponder));
        Assert.Equal(lines, garden.Tracking.Journal.Count);
    }

    // The alert: the wisdom covers some node next to one owned.
    [Fact]
    public void TheAlertWaitsOnEnoughWisdom()
    {
        var garden = WithWisdom(4);
        Assert.False(garden.Colony.SkillAffordable);
        garden.Colony.Wisdom = 5;
        Assert.True(garden.Colony.SkillAffordable);
        Assert.True(garden.BuySkill(Skill.Breed));
        Assert.False(garden.Colony.SkillAffordable); // the next costs more
        garden.Colony.Wisdom = 1e9;
        foreach (var node in SkillMap.Nodes) garden.Colony.Skills.Grant(node.Id);
        Assert.False(garden.Colony.SkillAffordable); // the map complete: nothing to buy
    }

    // The nodes bought are saved in order (none: no field), and a loaded colony owns them and pays the next price.
    [Fact]
    public void TheSkillsAreSaved()
    {
        var garden = WithWisdom(1000);
        Assert.Null(garden.ToSave().Skills);
        Assert.True(garden.BuySkill(Skill.Breed));
        Assert.True(garden.BuySkill(Skill.Longevity1));
        Assert.True(garden.BuySkill(Skill.Research));
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        Assert.Contains("\"Longevity1\"", json); // by name
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7);
        Assert.Equal([Skill.Breed, Skill.Longevity1, Skill.Research], loaded.Colony.Skills.Order);
        Assert.True(loaded.Colony.Owns(Skill.Longevity1));
        Assert.False(loaded.Colony.Owns(Skill.Power));
        Assert.Equal(SkillMap.Cost(4), loaded.Colony.Skills.NextCost, 1e-9);
        Assert.Equal(garden.Colony.Wisdom, loaded.Colony.Wisdom, 9);
    }
}

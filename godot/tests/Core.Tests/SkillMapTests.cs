using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// The crawlers' skill map (DESIGN.md, Crawlers > Wisdom and the skill map): the 49 nodes, the ring's edges,
// the cost curve and the buy rule; then the garden's (7d): buying with the colony's wisdom, the journal, the alert, the save.
public class SkillMapTests
{
    [Fact]
    public void ThereAre49NodesAndTheHub()
    {
        Assert.Equal(50, SkillMap.Nodes.Count);
        Assert.Equal(49, SkillMap.Nodes.Count(n => n.Kind != SkillKind.Hub));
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
            ["Research"] = 4, ["Ponder"] = 3, ["Charge"] = 3, ["Dance"] = 4, ["Tend"] = 3, ["Breed"] = 2, ["Shaman"] = 2,
            ["Buff"] = 1, ["Execute"] = 2, ["Extra Shaman"] = 1, ["Elite"] = 3, ["Extra Elite"] = 1, ["Tend Refresh"] = 1,
            ["Idle to Ponder"] = 1, ["Wisdom"] = 1, ["Sturdy"] = 3, ["Speed"] = 3, ["Eating"] = 3, ["Longevity"] = 3,
            ["Strong backs"] = 2, ["Greenstep"] = 2, ["Devotion"] = 1,
        };
        Assert.Equal(table.OrderBy(p => p.Key), counts.OrderBy(p => p.Key));
    }

    // The ring's edges (Jeremy, Dec 16), node by node: each node's neighbours.
    [Fact]
    public void TheEdgesMakeTheRing()
    {
        var ring = new Dictionary<Skill, Skill[]>
        {
            [Skill.Crawlers] = [Skill.Research, Skill.Power, Skill.Dance, Skill.Breed],
            // The main jobs: the hub, their chain, their second job, the passives either side.
            [Skill.Research] = [Skill.Crawlers, Skill.Research2, Skill.Ponder, Skill.Wisdom, Skill.Greenstep1],
            [Skill.Research2] = [Skill.Research, Skill.Research3, Skill.Learning],
            [Skill.Research3] = [Skill.Research2],
            [Skill.Learning] = [Skill.Research2],
            [Skill.Power] = [Skill.Crawlers, Skill.Power2, Skill.Tend, Skill.StrongBacks1, Skill.Speed1],
            [Skill.Power2] = [Skill.Power, Skill.Power3],
            [Skill.Power3] = [Skill.Power2],
            [Skill.Dance] = [Skill.Crawlers, Skill.Dance2, Skill.Shaman, Skill.Devotion, Skill.Sturdy1],
            [Skill.Dance2] = [Skill.Dance, Skill.Dance3, Skill.Chorus],
            [Skill.Dance3] = [Skill.Dance2],
            [Skill.Chorus] = [Skill.Dance2],
            [Skill.Breed] = [Skill.Crawlers, Skill.Breed2, Skill.Elite, Skill.Longevity1, Skill.Eating1],
            [Skill.Breed2] = [Skill.Breed],
            // The second jobs: their parent, the two passives either side, their group.
            [Skill.Ponder] = [Skill.Research, Skill.Wisdom, Skill.Eating1, Skill.Ponder2, Skill.IdleToPonder],
            [Skill.Ponder2] = [Skill.Ponder, Skill.Ponder3],
            [Skill.Ponder3] = [Skill.Ponder2],
            [Skill.IdleToPonder] = [Skill.Ponder],
            [Skill.Tend] = [Skill.Power, Skill.StrongBacks1, Skill.Greenstep1, Skill.Tend2, Skill.TendRefresh],
            [Skill.Tend2] = [Skill.Tend, Skill.Tend3],
            [Skill.Tend3] = [Skill.Tend2],
            [Skill.TendRefresh] = [Skill.Tend],
            [Skill.Shaman] = [Skill.Dance, Skill.Devotion, Skill.Speed1, Skill.Buff, Skill.Execute, Skill.Bless2],
            [Skill.Buff] = [Skill.Shaman],
            [Skill.Execute] = [Skill.Shaman, Skill.LastRites],
            [Skill.LastRites] = [Skill.Execute],
            [Skill.Bless2] = [Skill.Shaman, Skill.ExtraShaman],
            [Skill.ExtraShaman] = [Skill.Bless2],
            [Skill.Elite] = [Skill.Breed, Skill.Longevity1, Skill.Sturdy1, Skill.EliteSpeed, Skill.EliteHealth],
            [Skill.EliteSpeed] = [Skill.Elite, Skill.ExtraElite],
            [Skill.EliteHealth] = [Skill.Elite, Skill.ExtraElite],
            [Skill.ExtraElite] = [Skill.EliteSpeed, Skill.EliteHealth],
            // The crossroads: a main job to the second job beyond it.
            [Skill.Greenstep1] = [Skill.Research, Skill.Tend, Skill.Greenstep2],
            [Skill.Greenstep2] = [Skill.Greenstep1],
            [Skill.Speed1] = [Skill.Power, Skill.Shaman, Skill.Speed2],
            [Skill.Speed2] = [Skill.Speed1, Skill.Speed3],
            [Skill.Speed3] = [Skill.Speed2],
            [Skill.Sturdy1] = [Skill.Dance, Skill.Elite, Skill.Sturdy2],
            [Skill.Sturdy2] = [Skill.Sturdy1, Skill.Sturdy3],
            [Skill.Sturdy3] = [Skill.Sturdy2],
            [Skill.Eating1] = [Skill.Breed, Skill.Ponder, Skill.Eating2],
            [Skill.Eating2] = [Skill.Eating1, Skill.Eating3],
            [Skill.Eating3] = [Skill.Eating2],
            // The triangles: a second job and its parent.
            [Skill.StrongBacks1] = [Skill.Tend, Skill.Power, Skill.StrongBacks2],
            [Skill.StrongBacks2] = [Skill.StrongBacks1],
            [Skill.Devotion] = [Skill.Shaman, Skill.Dance],
            [Skill.Longevity1] = [Skill.Elite, Skill.Breed, Skill.Longevity2],
            [Skill.Longevity2] = [Skill.Longevity1, Skill.Longevity3],
            [Skill.Longevity3] = [Skill.Longevity2],
            [Skill.Wisdom] = [Skill.Ponder, Skill.Research],
        };
        Assert.Equal(50, ring.Count);
        foreach (var (id, expected) in ring)
            Assert.Equal(expected.Order(), SkillMap.Neighbours(id).Order());
        Assert.Equal(58, SkillMap.Edges.Count);
        // No edge twice, none to itself.
        Assert.Equal(58, SkillMap.Edges.Select(e => e.A < e.B ? e : (e.B, e.A)).Distinct().Count());
        Assert.DoesNotContain(SkillMap.Edges, e => e.A == e.B);
    }

    // Every second job is two purchases from the hub: its parent, then itself.
    [Fact]
    public void ASecondJobHangsOffItsParent()
    {
        foreach (var (parent, second) in new[] { (Skill.Research, Skill.Ponder), (Skill.Power, Skill.Tend), (Skill.Dance, Skill.Shaman), (Skill.Breed, Skill.Elite) })
        {
            var state = new SkillState();
            Assert.False(state.CanReach(second));
            state.Grant(parent);
            Assert.True(state.CanReach(second));
        }
    }

    [Fact]
    public void TheHubTouchesTheFourFirstJobs() =>
        Assert.Equal(new[] { Skill.Research, Skill.Power, Skill.Dance, Skill.Breed }.Order(), SkillMap.Neighbours(Skill.Crawlers).Order());

    [Fact]
    public void EveryNodeIsReachableFromTheHub()
    {
        var seen = new HashSet<Skill> { Skill.Crawlers };
        var queue = new Queue<Skill>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var next in SkillMap.Neighbours(at))
                if (seen.Add(next)) queue.Enqueue(next);
        Assert.Equal(50, seen.Count);
    }

    // The nth purchase costs 2 × n³, at least 5 (Jeremy, playtest 3, Dec 15): about 6 h for the 17th and a day for
    // the 27th at ~1,600 wisdom an hour; the whole map, 49 purchases, 2 × (49 × 50 / 2)² wisdom (+3, the first's minimum).
    [Fact]
    public void ThePurchasesCostTwiceTheirNumberCubed()
    {
        Assert.Equal(5, SkillMap.Cost(1), 1e-9);
        Assert.Equal(16, SkillMap.Cost(2), 1e-9);
        Assert.Equal(9_826, SkillMap.Cost(17), 1e-9);
        Assert.Equal(39_366, SkillMap.Cost(27), 1e-9);
        Assert.Equal(3_001_253, Enumerable.Range(1, 49).Sum(SkillMap.Cost), 1e-6);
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
        Assert.Equal(new[] { Skill.Research, Skill.Power, Skill.Dance, Skill.Breed }.Order(), first);
        Assert.Null(state.Buy(Skill.Ponder, wisdom)); // not next to anything owned
        Assert.Null(state.Buy(Skill.Crawlers, wisdom)); // owned already
        Assert.Equal(wisdom - SkillMap.Cost(1), state.Buy(Skill.Research, wisdom)!.Value, 1e-6);
        Assert.Null(state.Buy(Skill.Research, wisdom)); // no buying twice
        Assert.True(state.CanBuy(Skill.Ponder, wisdom));
        Assert.True(state.CanBuy(Skill.Wisdom, wisdom));
        Assert.False(state.CanBuy(Skill.Tend, wisdom)); // needs Charge, Strong backs I or Greenstep I
        Assert.NotNull(state.Buy(Skill.Greenstep1, wisdom));
        Assert.True(state.CanBuy(Skill.Tend, wisdom));
        Assert.Equal(2, state.Bought);
        Assert.Equal([Skill.Research, Skill.Greenstep1], state.Order);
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
        while (state.Bought < 49)
        {
            var open = SkillMap.Nodes.Where(n => state.CanBuy(n.Id, wisdom)).ToList();
            Assert.NotEmpty(open);
            wisdom = state.Buy(open[rng.Next(open.Count)].Id, wisdom)!.Value;
        }
        double spent = 1e9 - wisdom;
        Assert.Equal(3_001_253, spent, 1e-3);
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
        var garden = WithWisdom(20);
        var colony = garden.Colony;
        Assert.True(colony.Owns(Skill.Crawlers));
        Assert.False(colony.Owns(Skill.Research));
        Assert.False(garden.BuySkill(Skill.Ponder)); // not next to one owned
        Assert.True(garden.BuySkill(Skill.Research));
        Assert.True(colony.Owns(Skill.Research));
        Assert.Equal(20 - SkillMap.Cost(1), colony.Wisdom, 1e-9);
        Assert.Equal(20, colony.WisdomEarned); // earned is a lifetime total: spending leaves it
        var line = garden.Tracking.Journal.Last();
        Assert.Equal(JournalKind.Learned, line.Kind);
        Assert.Equal("Skill learned: Research", line.Text);
        int lines = garden.Tracking.Journal.Count;
        Assert.False(garden.BuySkill(Skill.Ponder)); // 15 left: short of the second node's 16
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

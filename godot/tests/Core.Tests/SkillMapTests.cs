namespace SpaceGarden.Core.Tests;

// The crawlers' skill map prototype (DESIGN.md, Crawlers > Wisdom and the skill map): the 41 nodes, the sketch's edges,
// the cost curve and the buy rule.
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
            ["Buff"] = 1, ["Execute"] = 1, ["Extra Shaman"] = 1, ["Chieftain"] = 3, ["Extra Chief"] = 1, ["Tend Refresh"] = 1,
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
            [Skill.Power] = [Skill.Crawlers, Skill.Dance, Skill.Power2, Skill.Chieftain],
            [Skill.Power2] = [Skill.Power, Skill.Power3],
            [Skill.Power3] = [Skill.Power2],
            [Skill.Chieftain] = [Skill.Power, Skill.ChiefSpeed, Skill.ChiefHealth, Skill.Speed1],
            [Skill.ChiefSpeed] = [Skill.Chieftain, Skill.ExtraChief],
            [Skill.ChiefHealth] = [Skill.Chieftain, Skill.ExtraChief],
            [Skill.ExtraChief] = [Skill.ChiefSpeed, Skill.ChiefHealth],
            [Skill.Speed1] = [Skill.Chieftain, Skill.Speed2, Skill.Tend],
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
        Assert.Equal(120, SkillMap.Cost(1), 1e-9);
    }

    [Fact]
    public void ANodeCanBeBoughtOnlyNextToOneOwned()
    {
        var state = new SkillState { Wisdom = 1_000_000 };
        Assert.True(state.Owns(Skill.Crawlers));
        Assert.Equal(0, state.Bought);
        // The first purchase is one of the hub's four jobs.
        var first = SkillMap.Nodes.Where(n => state.CanBuy(n.Id)).Select(n => n.Id).Order();
        Assert.Equal(new[] { Skill.Research, Skill.Power, Skill.Tend, Skill.Breed }.Order(), first);
        Assert.False(state.Buy(Skill.Ponder)); // not next to anything owned
        Assert.False(state.Buy(Skill.Crawlers)); // owned already
        double before = state.Wisdom;
        Assert.True(state.Buy(Skill.Research));
        Assert.Equal(before - SkillMap.Cost(1), state.Wisdom, 1e-6);
        Assert.False(state.Buy(Skill.Research)); // no buying twice
        Assert.True(state.CanBuy(Skill.Ponder));
        Assert.True(state.CanBuy(Skill.Wisdom));
        Assert.False(state.CanBuy(Skill.Shaman)); // needs Wisdom+ or Longevity I
        Assert.True(state.Buy(Skill.Wisdom));
        Assert.True(state.CanBuy(Skill.Shaman));
        Assert.Equal(2, state.Bought);
        Assert.Equal(SkillMap.Cost(3), state.NextCost, 1e-9);
    }

    [Fact]
    public void ANodeNeedsTheWisdom()
    {
        var state = new SkillState { Wisdom = 119 };
        Assert.True(state.CanReach(Skill.Breed));
        Assert.False(state.CanBuy(Skill.Breed));
        Assert.False(state.Buy(Skill.Breed));
        state.Wisdom = 120;
        Assert.True(state.Buy(Skill.Breed));
        Assert.Equal(0, state.Wisdom, 1e-9);
    }

    // Buying the whole map in any order that the rule allows spends the same.
    [Fact]
    public void TheWholeMapCanBeBought()
    {
        var state = new SkillState { Wisdom = 1e9 };
        var rng = new Random(7);
        while (state.Bought < 41)
        {
            var open = SkillMap.Nodes.Where(n => state.CanBuy(n.Id)).ToList();
            Assert.NotEmpty(open);
            Assert.True(state.Buy(open[rng.Next(open.Count)].Id));
        }
        double spent = 1e9 - state.Wisdom;
        Assert.Equal(799.57 * Tuning.SkillBaseCost, spent, 1.5);
    }
}

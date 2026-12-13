namespace SpaceGarden.Core.Tests;

// The caps on what is held to spend (Jeremy, playtest 3, Dec 12): genes up to the next upgrade of all three tracks
// together, Hub points up to 3 (the Hub's pool stops filling at once), wisdom up to the next three skill nodes' costs.
// A balance already over its cap is kept until spent. The away note says when a cap filled.
public class CapTests
{
    static Garden New()
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.PassiveGrowth = false;
        return garden;
    }

    [Fact]
    public void TheGeneCapIsTheThreeTracksNextUpgradesTogether()
    {
        var garden = New();
        double cap = Enum.GetValues<Track>().Sum(t => garden.Next(t)!.Cost);
        Assert.Equal(cap, garden.GeneCap);
        garden.Deliver(cap + 5_000);
        Assert.Equal(cap, garden.GeneBalance);
        Assert.Equal(cap + 5_000, garden.Genes); // the lifetime total counts every gene that arrived
        Assert.True(garden.Buy(Track.Stems)); // a dearer next stem: the cap moves with it
        Assert.Equal(Enum.GetValues<Track>().Sum(t => garden.Next(t)!.Cost), garden.GeneCap);
    }

    [Fact]
    public void GenesOverTheCapAreKeptButGrowNoMore()
    {
        var garden = New();
        garden.GeneBalance = garden.GeneCap * 2;
        double held = garden.GeneBalance;
        garden.Deliver(100);
        Assert.Equal(held, garden.GeneBalance);
    }

    [Fact]
    public void HubPointsStopAtTheCapAndThePoolStopsWithThem()
    {
        var garden = New();
        for (int i = 0; i < 5_000; i++) garden.CatchAtHub(10); // blob by blob: 50,000 genes, past the cap's points
        Assert.Equal(Tuning.HubPointCap, garden.HubPoints);
        Assert.Equal(Tuning.HubPointCap, garden.HubPointsEarned);
        double pool = garden.HubPool;
        Assert.True(pool < garden.NextPointCost); // what was left as the cap was reached
        garden.CatchAtHub(1_000);
        Assert.Equal(pool, garden.HubPool); // stopped at once
        Assert.Equal(51_000, garden.HubGenes, 6); // the genes it caught are still counted
        garden.HubPoints--; // a point spent: the pool fills again
        garden.CatchAtHub(1_000);
        Assert.Equal(pool + 1_000, garden.HubPool, 6);
    }

    [Fact]
    public void HubPointsOverTheCapAreKept()
    {
        var garden = New();
        garden.HubPoints = 7; // a reset's refund
        garden.CatchAtHub(1e6);
        Assert.Equal(7, garden.HubPoints);
        Assert.Equal(0, garden.HubPool);
    }

    [Fact]
    public void TheWisdomCapIsTheNextThreeNodesCosts()
    {
        var garden = New();
        var colony = garden.Colony;
        Assert.Equal(SkillMap.Cost(1) + SkillMap.Cost(2) + SkillMap.Cost(3), colony.WisdomCap, 9);
        colony.Skills.Grant(Skill.Research);
        Assert.Equal(SkillMap.Cost(2) + SkillMap.Cost(3) + SkillMap.Cost(4), colony.WisdomCap, 9);
        foreach (var node in SkillMap.Nodes) colony.Skills.Grant(node.Id);
        Assert.Equal(0, colony.WisdomCap); // the map complete
    }

    [Fact]
    public void WisdomStopsAtItsCap()
    {
        var garden = New();
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        var colony = garden.Colony;
        colony.Spawn(garden.Core, health: 1);
        colony.Wisdom = colony.WisdomCap - 0.01;
        for (int i = 0; i < 40; i++) colony.Update(Tuning.EconomyStepSeconds); // 15 s: a quarter of a wisdom
        Assert.Equal(colony.WisdomCap, colony.Wisdom, 9);
        Assert.True(colony.WisdomEarned > 0.2); // the lifetime total counts all of it
        colony.Wisdom = colony.WisdomCap + 50; // over the cap: kept
        colony.Update(Tuning.EconomyStepSeconds);
        Assert.Equal(colony.WisdomCap + 50, colony.Wisdom, 9);
    }

    [Fact]
    public void TheAwayNoteSaysWhenACapFilled()
    {
        var garden = New();
        var mark = AwayNote.MarkNow(garden);
        garden.Tracking.Age += 2 * 3600 + 600; // 2h 10m later ...
        garden.Deliver(garden.GeneCap); // ... the genes fill
        garden.CatchAtHub(1e9);
        var lines = AwayNote.Since(garden, mark).Lines;
        Assert.Contains("Genes reached their limit after 2h 10m.", lines);
        Assert.Contains("Hub points reached their limit after 2h 10m.", lines);

        // Full as the player left: nothing new to say.
        var again = AwayNote.MarkNow(garden);
        garden.Deliver(10);
        Assert.DoesNotContain(AwayNote.Since(garden, again).Lines, l => l.Contains("limit"));
    }
}

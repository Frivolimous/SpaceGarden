namespace SpaceGarden.Core.Tests;

// The ring's new nodes and rules (Jeremy, Dec 16; DESIGN.md, Built in 7d (the ring)): carrying slows a crawler and
// Strong backs makes up for it; Greenstep, Learning, Chorus, Devotion and Last rites.
public class RingSkillsTests
{
    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - a - b, two stems, the Home Node bought, nothing growing alone, full of power.
    static (Garden Garden, PlantNode A, PlantNode B) Line()
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return (garden, a, b);
    }

    static void Run(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Grow(Tuning.EconomyStepSeconds);
    }

    // A crawler carrying a fruit walks at 70%; Strong backs I and II add 15 points each (85%, 100%), for crawlers alive
    // and born later. Empty-handed it walks as ever.
    [Fact]
    public void CarryingSlowsACrawlerAndStrongBacksMakesUpForIt()
    {
        var (garden, _, _) = Line();
        var colony = garden.Colony;
        var lab = Add(garden, garden.Core, NodeKind.Lab);
        var note = Add(garden, lab, NodeKind.Research);
        var crawler = colony.Spawn(garden.Core);
        Assert.Equal(Tuning.CrawlerSpeed, crawler.Speed, 9);
        crawler.Carrying = note;
        Assert.Equal(Tuning.CrawlerSpeed * 0.7, crawler.Speed, 9);
        colony.Grant(Skill.StrongBacks1);
        Assert.Equal(Tuning.CrawlerSpeed * 0.85, crawler.Speed, 9);
        colony.Grant(Skill.StrongBacks2);
        Assert.Equal(Tuning.CrawlerSpeed, crawler.Speed, 9);
        var born = colony.Spawn(garden.Core);
        born.Carrying = note;
        Assert.Equal(Tuning.CrawlerSpeed, born.Speed, 9);
        crawler.Carrying = null;
        Assert.Equal(Tuning.CrawlerSpeed, crawler.Speed, 9);
    }

    // Walks these parts now (whatever it was doing), then stands there.
    static void Walk(Colony colony, Crawler crawler, params PlantNode[] path)
    {
        crawler.Plan.Clear();
        crawler.Phase = null;
        colony.Walk(crawler, [.. path], 1, () => colony.Stand(crawler, 100, null));
    }

    // Greenstep: a part a crawler walks onto sends power 15% faster (30% with Greenstep II) for 10 s; none without it.
    [Fact]
    public void GreenstepSpeedsUpThePartsWalkedOn()
    {
        var (garden, a, b) = Line();
        var colony = garden.Colony;
        float before = Garden.TransferPerSecond(a);
        var crawler = colony.Spawn(garden.Core, health: 1);
        Walk(colony, crawler, a, b);
        Run(garden, 4);
        Assert.Equal(b, crawler.At);
        Assert.Equal(0, a.Trodden); // (not owned yet)

        colony.Grant(Skill.Greenstep1);
        Walk(colony, crawler, a);
        Run(garden, 2);
        Assert.Equal(a, crawler.At);
        Assert.True(a.Trodden > 0);
        Assert.Equal(before * 1.15f, Garden.TransferPerSecond(a), 3);
        Assert.Equal(0, garden.Core.Trodden); // (not walked onto)
        colony.Grant(Skill.Greenstep2);
        Walk(colony, crawler, b, a);
        Run(garden, 4);
        Assert.Equal(before * 1.3f, Garden.TransferPerSecond(a), 3);
        // It wears off 10 s after the last step onto it.
        Run(garden, Tuning.SkillGreenstepSeconds + 0.5);
        Assert.Equal(0, a.Trodden);
        Assert.Equal(before, Garden.TransferPerSecond(a), 3);
    }

    // Learning: a Note delivered also gives 0.5 wisdom.
    [Fact]
    public void LearningGivesWisdomForANoteDelivered()
    {
        double Delivered(bool learning)
        {
            var (garden, _, b) = Line();
            var colony = garden.Colony;
            var lab = Add(garden, b, NodeKind.Lab);
            for (int i = 0; i < 3; i++) Add(garden, lab, NodeKind.Research).Power = 100;
            lab.Power = lab.Store;
            if (learning) colony.Grant(Skill.Learning);
            colony.Learn(CommandKind.Research);
            var crawler = colony.Spawn(lab, health: 1);
            colony.SetCommand(crawler, CommandKind.Research);
            double earned = colony.WisdomEarned;
            Run(garden, 12);
            Assert.Equal(1, colony.Researched);
            return colony.WisdomEarned - earned;
        }
        Assert.Equal(Tuning.SkillLearningWisdom, Delivered(true) - Delivered(false), 6);
    }

    // Chorus: +10% to a dance's spread for each other crawler dancing on the core at that moment, up to +40%.
    [Fact]
    public void ChorusRaisesADanceForEachOtherDancer()
    {
        var (garden, a, _) = Line();
        var colony = garden.Colony;
        var dancers = Enumerable.Range(0, 7).Select(_ => colony.Spawn(garden.Core, health: 1)).ToList();
        foreach (var c in dancers)
        {
            colony.SetCommand(c, CommandKind.Dance);
            c.Plan.Clear();
            c.Phase = new Phase { Kind = PhaseKind.Stand, Seconds = 10, Left = 10 };
        }
        Assert.Equal(1, colony.ChorusScale(dancers[0])); // (not owned)
        colony.Grant(Skill.Chorus);
        Assert.Equal(1.4, colony.ChorusScale(dancers[0]), 9); // 6 others: capped at +40%
        for (int i = 3; i < 7; i++) dancers[i].Phase = new Phase { Kind = PhaseKind.Walk, Path = [a] }; // on their way
        Assert.Equal(1.2, colony.ChorusScale(dancers[0]), 9);
        dancers[2].At = a; // not on the core
        Assert.Equal(1.1, colony.ChorusScale(dancers[0]), 9);
    }

    // Devotion: a loved job weighs ×5, not ×3.
    [Fact]
    public void DevotionRaisesALovedJobsWeight()
    {
        var (garden, _, _) = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core, preference: CommandKind.Wander);
        var wander = Command.All[CommandKind.Wander];
        Assert.Equal(colony.WanderWeight * 3, wander.Weight(crawler, colony), 9);
        colony.Grant(Skill.Devotion);
        Assert.Equal(colony.WanderWeight * 5, wander.Weight(crawler, colony), 9);
        Assert.Equal(colony.IdleWeight, Command.All[CommandKind.Idle].Weight(crawler, colony), 9); // (not loved)
    }

    // Last rites: an executed crawler leaves a ripe Berry on the nearest Home with room, and 30 minutes of its base
    // wisdom; a starved one leaves nothing.
    [Fact]
    public void LastRitesLeavesABerryAndWisdom()
    {
        var (garden, a, b) = Line();
        var colony = garden.Colony;
        var home = Add(garden, b, NodeKind.Home);
        foreach (var c in colony.Crawlers.ToList()) colony.Kill(c, DeathCause.Starved); // (the Home's own)
        int berries = home.Fruits.Count;
        colony.Grant(Skill.LastRites);
        var starved = colony.Spawn(a, health: 1);
        double earned = colony.WisdomEarned;
        colony.Kill(starved, DeathCause.Starved);
        Assert.Equal(berries, home.Fruits.Count);
        Assert.Equal(earned, colony.WisdomEarned, 9);

        var victim = colony.Spawn(a, health: 1);
        colony.Kill(victim, DeathCause.Executed);
        Assert.Equal(berries + 1, home.Fruits.Count);
        var berry = home.Fruits[^1];
        Assert.Equal(NodeKind.Berries, berry.Spec.Kind);
        Assert.True(Colony.Ripe(berry));
        Assert.Equal(colony.BaseWisdomPerMinute * 30, colony.WisdomEarned - earned, 6);
    }
}

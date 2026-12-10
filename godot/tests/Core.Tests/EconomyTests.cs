namespace SpaceGarden.Core.Tests;

public class EconomyTests
{
    const float Tolerance = 1e-4f;
    static readonly Capacity Roomy = new(100, 100, 2);

    static Garden NewGarden(Capacity? capacity = null)
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        if (capacity != null) garden.Capacity = capacity;
        return garden;
    }

    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - stem - stem, which forks into two stems each carrying two labs: 24 a second of labs and 12 of stems
    // against the core's 24. Every link is taken, and the caps (4 stems, no generators) leave no room to grow.
    static (Garden Garden, PlantNode Fork, PlantNode Hungry) Overloaded()
    {
        var garden = NewGarden(new Capacity(4, 0, 1));
        var trunk = Add(garden, garden.Core, NodeKind.Stem);
        var fork = Add(garden, trunk, NodeKind.Stem);
        var left = Add(garden, fork, NodeKind.Stem);
        var right = Add(garden, fork, NodeKind.Stem);
        foreach (var side in new[] { left, right })
            for (int i = 0; i < 2; i++) Add(garden, side, NodeKind.Lab);
        foreach (var node in garden.Nodes) node.Power = node.Store;
        return (garden, fork, right);
    }

    static int MainNodes(Garden garden) => garden.Nodes.Count(n => !n.Spec.IsFruit);

    // ==== POWER ==== \\

    [Fact]
    public void RatesFollowTheSpecs()
    {
        // Per second when full (NodeSpecs).
        var garden = NewGarden(Roomy);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var generator = Add(garden, stem, NodeKind.Generator);
        var fork = Add(garden, stem, NodeKind.Stem);
        var lab = Add(garden, fork, NodeKind.Lab);
        var grove = Add(garden, fork, NodeKind.Grove);
        Assert.Equal(24, Garden.FullProductionPerSecond(garden.Core), Tolerance);
        Assert.Equal(12, Garden.FullProductionPerSecond(generator), Tolerance);
        Assert.Equal(3, Garden.FullUpkeepPerSecond(stem), Tolerance);
        Assert.Equal(6, Garden.FullUpkeepPerSecond(lab), Tolerance);
        Assert.Equal(4, Garden.FullUpkeepPerSecond(grove), Tolerance);
        Assert.Equal((800f, 150f, 200f), (garden.Core.Store, stem.Store, lab.Store));
        // What each can send on a second (in a clump each economy step).
        Assert.Equal((24 * 1.8f, 30f, 12 * 2.15f, 15f, 15f), (garden.Core.Spec.PowerTransferPerSecond, stem.Spec.PowerTransferPerSecond,
            generator.Spec.PowerTransferPerSecond, lab.Spec.PowerTransferPerSecond, grove.Spec.PowerTransferPerSecond));
        var (production, upkeep) = garden.FullPowerBalance();
        Assert.Equal(36, production, Tolerance);
        Assert.Equal(16, upkeep, Tolerance);
    }

    [Fact]
    public void EverythingFollowsItsFill()
    {
        // Sources make, and drains cost, their rate times their fill: the core too. A full source makes nothing.
        var garden = NewGarden(Roomy);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var generator = Add(garden, stem, NodeKind.Generator);
        foreach (var node in new[] { garden.Core, stem, generator })
        {
            node.Power = 0;
            Assert.Equal(0, Garden.ProductionPerSecond(node) + Garden.UpkeepPerSecond(node));
        }
        garden.Core.Power = garden.Core.Store / 2;
        generator.Power = generator.Store / 4;
        stem.Power = stem.Store / 2;
        Assert.Equal(12, Garden.ProductionPerSecond(garden.Core), Tolerance);
        Assert.Equal(3, Garden.ProductionPerSecond(generator), Tolerance);
        Assert.Equal(1.5f, Garden.UpkeepPerSecond(stem), Tolerance);
        garden.Core.Power = garden.Core.Store;
        Assert.Equal(0, Garden.ProductionPerSecond(garden.Core));
    }

    [Fact]
    public void LeavesCutAStemsUpkeep()
    {
        var garden = NewGarden(Roomy);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        Add(garden, stem, NodeKind.Leaf);
        Assert.Equal(2.25f, Garden.FullUpkeepPerSecond(stem), Tolerance); // a quarter off each
        Add(garden, stem, NodeKind.Leaf);
        Assert.Equal(1.5f, Garden.FullUpkeepPerSecond(stem), Tolerance);
    }

    [Fact]
    public void GeneratorFruitAddsUpToAFifth()
    {
        var garden = NewGarden(Roomy);
        var generator = Add(garden, Add(garden, garden.Core, NodeKind.Stem), NodeKind.Generator);
        for (int i = 0; i < 2; i++) Add(garden, generator, NodeKind.Burr); // a tenth each
        generator.Power = generator.Store / 2;
        Assert.Equal(12 * 1.2f, Garden.FullProductionPerSecond(generator), Tolerance);
        Assert.Equal(12 * 1.2f / 2, Garden.ProductionPerSecond(generator), Tolerance);
    }

    [Fact]
    public void NewPartsStartEmpty()
    {
        var garden = NewGarden(Roomy);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        Assert.Equal(0, stem.Power);
        Assert.Equal(garden.Core.Store, garden.Core.Power); // a new garden's core starts full
    }

    [Fact]
    public void PowerIsMadeAndSpentButNeverLostInTransfer()
    {
        // Over a step the garden gains exactly what it makes less what it costs, at the fills it started with: the
        // clumps sent move power without losing any.
        var garden = NewGarden(new Capacity(2, 0, 1));
        garden.PassiveGrowth = false;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        garden.Core.Power = 200;
        a.Power = 60;
        b.Power = 10;
        float dt = (float)Tuning.EconomyStepSeconds;
        for (int step = 0; step < 20; step++)
        {
            var (production, upkeep) = garden.PowerBalance();
            float expected = garden.TotalPower() + (production - upkeep) * dt;
            garden.Grow(Tuning.EconomyStepSeconds);
            Assert.Equal(expected, garden.TotalPower(), 1e-3f);
        }
    }

    [Fact]
    public void PowerGoesOutInClumpsToTheEmptiestNeighbour()
    {
        // core - trunk, the trunk forking into an empty-ish stem and a lab: the core sends the trunk its clump, and
        // the trunk sends its own to the stem, which counts as emptier for its weight, not to the lab.
        var garden = NewGarden(new Capacity(2, 0, 1));
        garden.PassiveGrowth = false;
        var trunk = Add(garden, garden.Core, NodeKind.Stem);
        var stem = Add(garden, trunk, NodeKind.Stem);
        var lab = Add(garden, trunk, NodeKind.Lab);
        trunk.Power = 50;
        stem.Power = 20; // 0.2, over its weight 0.18
        lab.Power = 38;  // 0.19
        var before = garden.Nodes.ToDictionary(n => n, n => n.Power);
        var production = garden.Nodes.ToDictionary(n => n, Garden.ProductionPerSecond);
        var upkeep = garden.Nodes.ToDictionary(n => n, Garden.UpkeepPerSecond);
        // A clump is a share of the rate by fill (Nov 3), the fill after the step's making and upkeep.
        var clump = garden.Nodes.ToDictionary(n => n, n =>
        {
            float held = n.Power;
            n.Power += (production[n] - upkeep[n]) * (float)Tuning.EconomyStepSeconds;
            float c = Garden.Clump(n);
            n.Power = held;
            return c;
        });
        garden.Grow(Tuning.EconomyStepSeconds);
        float Moved(PlantNode n) =>
            n.Power - before[n] - (production[n] - upkeep[n]) * (float)Tuning.EconomyStepSeconds;
        Assert.Equal(-clump[garden.Core], Moved(garden.Core), 1e-3f);
        Assert.Equal(clump[garden.Core] - clump[trunk], Moved(trunk), 1e-3f);
        Assert.Equal(clump[trunk], Moved(stem), 1e-3f);
        Assert.Equal(0, Moved(lab), 1e-3f);
    }

    [Fact]
    public void AHeavyPartHoldsOnToItsPowerAsItRunsLow()
    {
        // Jeremy, Nov 4 (Garden.Feeds): a part feeds a neighbour less full than 1 - (1 - its fill) * its weight / the
        // neighbour's. The core (1.5) at 24% feeds no empty stem (1.1): 1 - 0.76 * 1.5 / 1.1 is below 0. A stem at 24%
        // still feeds an emptier stem (equal weights: any less full than itself; no floor at a quarter any more).
        var garden = NewGarden(new Capacity(2, 0, 1));
        garden.PassiveGrowth = false;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        garden.Core.Power = 0.24f * garden.Core.Store;
        a.Power = 0.24f * a.Store;
        float core = garden.Core.Power;
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.True(b.Power > 0); // a, at 24%, fed the empty stem beyond it
        Assert.True(garden.Core.Power >= core); // and the core, at 24%, sent a nothing
    }

    [Fact]
    public void PowerFlowsOutFromTheSources()
    {
        var garden = NewGarden(new Capacity(3, 0, 1));
        garden.PassiveGrowth = false;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        var c = Add(garden, b, NodeKind.Stem);
        garden.Grow(3);
        // The stems pass power on faster than the core sends it, so they run neck and neck; the far end is last.
        Assert.True(garden.Core.Fill > Math.Max(a.Fill, b.Fill) && Math.Min(a.Fill, b.Fill) >= c.Fill,
            string.Join(" ", garden.Nodes.Select(n => n.Fill)));
        garden.Grow(60);
        Assert.All(garden.Nodes, n => Assert.True(n.Fill > 0.5f, $"{n.Spec.Kind} at {n.Fill}")); // full in a minute
    }

    [Fact]
    public void FillsKeepMovingOnceSettled()
    {
        // The clumps keep the fills rocking around their balance rather than settling on it.
        var (garden, _, hungry) = Overloaded();
        garden.Grow(600);
        var fills = new List<float>();
        for (int step = 0; step < 100; step++)
        {
            garden.Grow(Tuning.EconomyStepSeconds);
            fills.Add(hungry.Fill);
        }
        Assert.True(fills.Max() - fills.Min() > 0.05f, $"{fills.Min()} to {fills.Max()}");
    }

    [Fact]
    public void EachTransferFlashesItsLinkOnce()
    {
        // core - stem - stem, the far stem empty: power goes out along both links. Each clump sent flashes its link
        // once, within the step, as bright as the part it reached is full.
        var garden = NewGarden(new Capacity(2, 0, 1));
        garden.PassiveGrowth = false;
        var near = Add(garden, garden.Core, NodeKind.Stem);
        Add(garden, near, NodeKind.Stem);
        near.Power = 50;
        garden.Grow(Tuning.EconomyStepSeconds);
        int[] flashes = new int[garden.Links.Count];
        for (int tick = 0; tick < Tuning.EconomyStepSeconds * Tuning.TicksPerSecond + 1; tick++)
        {
            var before = garden.Links.Select(l => l.Flash).ToList();
            garden.Step();
            for (int i = 0; i < garden.Links.Count; i++)
            {
                var link = garden.Links[i];
                if (link.Flash <= before[i]) continue;
                flashes[i]++;
                Assert.True(link.FlowsToTarget);
                Assert.Equal(Tuning.FlashPeak * link.Target.Fill, link.Flash, Tolerance);
            }
        }
        Assert.Equal([1, 1], flashes);
    }

    [Fact]
    public void PartsShowTheirFill()
    {
        var garden = NewGarden(new Capacity(1, 0, 1));
        garden.PassiveGrowth = false;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var leaf = Add(garden, stem, NodeKind.Leaf);
        garden.SettleLooks();
        Assert.Equal(0, stem.FillLook);

        // The shown fill eases after the real one as power arrives; a fruit shows its own.
        garden.Grow(5);
        for (int tick = 0; tick < 2 * Tuning.TicksPerSecond; tick++) garden.Step();
        Assert.Equal(stem.Fill, stem.FillLook, 0.05f);
        Assert.Equal(leaf.Fill, leaf.FillLook, 0.05f);

        // Past full shows past full (the view swells it only a little).
        stem.Power = 1.5f * stem.Store;
        garden.SettleLooks();
        Assert.Equal(1.5f, stem.FillLook, Tolerance);
    }

    [Fact]
    public void LevelReadsAcrossTheRange()
    {
        // A fifth empty, whole when full, rising all the way and never jumping.
        Assert.Equal(Tuning.FillLookFloor, PlantNode.LevelOf(0), Tolerance);
        Assert.Equal(1, PlantNode.LevelOf(1), Tolerance);
        for (float fill = 0; fill < 1.5f; fill += 0.01f)
        {
            float step = PlantNode.LevelOf(fill + 0.01f) - PlantNode.LevelOf(fill);
            Assert.InRange(step, 0, 0.03f);
        }
        // Flat near empty, steep near full: where a tended garden lives (70-105%), a part at 75% and one at 95% look
        // well apart, further than their fills.
        Assert.True(PlantNode.LevelOf(0.1f) - PlantNode.LevelOf(0) < 0.01f);
        Assert.True(PlantNode.LevelOf(0.95f) - PlantNode.LevelOf(0.75f) > 1.3f * 0.2f);
        // Past full it still swells as clumps arrive (a stem's clump is about 8% of its store), up to FillLookMax.
        Assert.True(PlantNode.LevelOf(1.08f) - PlantNode.LevelOf(1) > 0.03f);
        Assert.Equal(Tuning.FillLookMax, PlantNode.LevelOf(10), Tolerance);
    }

    // ==== FRUIT ==== \

    // core - stem carrying a leaf, both empty, no passive buds.
    static (Garden Garden, PlantNode Stem, PlantNode Leaf) StemWithALeaf()
    {
        var garden = NewGarden(new Capacity(1, 0, 1));
        garden.PassiveGrowth = false;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        return (garden, stem, Add(garden, stem, NodeKind.Leaf));
    }

    [Fact]
    public void FruitStartsEmptyAndIsFedOnceItsPartIsFullEnough()
    {
        var (garden, stem, leaf) = StemWithALeaf();
        Assert.Equal(0, leaf.Power);
        garden.Core.Power = 0; // nothing reaches the stem: only what it feeds its leaf moves
        stem.Power = (Tuning.FeedFruitFill - 0.05f) * stem.Store;
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.Equal(0, leaf.Power); // below FeedFruitFill: nothing
        stem.Power = 0.8f * stem.Store;
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.Equal(Garden.FruitClump(stem), leaf.Power, Tolerance);
    }

    [Fact]
    public void FruitFillsUpAndStaysFull()
    {
        // Fruit costs nothing, so once full it draws no more: the stem settles as if it had none.
        var (garden, _, leaf) = StemWithALeaf();
        garden.Grow(120);
        Assert.InRange(leaf.Fill, 0.9f, 1.05f);
        float held = leaf.Power;
        garden.Grow(60);
        Assert.InRange(leaf.Power, held - 1e-3f, leaf.Store * 1.05f);
    }

    [Fact]
    public void APartFeedsItsEmptiestFruit()
    {
        var garden = NewGarden(new Capacity(1, 0, 1));
        garden.PassiveGrowth = false;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var full = Add(garden, stem, NodeKind.Leaf);
        var empty = Add(garden, stem, NodeKind.Leaf);
        garden.Core.Power = 0;
        full.Power = 0.5f * full.Store;
        stem.Power = 0.9f * stem.Store;
        garden.Grow(Tuning.EconomyStepSeconds);
        Assert.Equal(0.5f * full.Store, full.Power, Tolerance);
        Assert.Equal(Garden.FruitClump(stem), empty.Power, Tolerance);
    }

    // ==== OVERLOAD ==== \\

    // The average fill of each part over an hour, a few seconds at a time.
    static Dictionary<PlantNode, float> AverageFills(Garden garden)
    {
        var sums = garden.Nodes.Where(n => !n.Spec.IsFruit).ToDictionary(n => n, _ => 0f);
        const int samples = 720;
        for (int i = 0; i < samples; i++)
        {
            garden.Grow(5);
            foreach (var n in sums.Keys) sums[n] += n.Fill / samples;
        }
        return sums;
    }

    [Fact]
    public void AnOverloadSettlesLowButNeverDestroys()
    {
        var (garden, _, _) = Overloaded();
        var parts = garden.Nodes.ToList();
        Assert.True(GardenStats.Of(garden).Overloaded);
        garden.Grow(12 * 3600);
        Assert.All(parts, n => Assert.Contains(n, garden.Nodes));
        Assert.All(garden.Nodes, n => Assert.True(n.Power >= 0));
        // The core holds on to its power by its weight (see Garden.Feeds): it never runs dry.
        Assert.True(garden.Core.Fill > 0.1f, $"{garden.Core.Fill:0%}");
        var fills = AverageFills(garden);
        Assert.True(fills.Values.Average() < 0.75f, $"{fills.Values.Average()}");
    }

    [Fact]
    public void FarTipsRunLowest()
    {
        var (garden, fork, _) = Overloaded();
        garden.Grow(600);
        var fills = AverageFills(garden);
        var labs = fills.Where(f => f.Key.Spec.Kind == NodeKind.Lab).Select(f => f.Value).ToList();
        Assert.True(fills[fork.Parent!] > labs.Max(), $"trunk {fills[fork.Parent!]}, labs {string.Join(" ", labs)}");
    }

    [Fact]
    public void PruningTheOverloadRaisesTheRest()
    {
        var (garden, _, hungry) = Overloaded();
        garden.Grow(600);
        var before = AverageFills(garden);
        var kept = garden.Nodes.Where(n => n.Spec.Kind == NodeKind.Lab && n.Parent != hungry).ToList();
        garden.Prune(hungry);
        garden.ForgetPrune();
        Assert.False(GardenStats.Of(garden).Overloaded); // 3 stems and 2 labs: 21 a second against the core's 24
        var after = AverageFills(garden);
        Assert.All(kept, lab => Assert.True(after[lab] > before[lab] + 0.1f, $"{before[lab]} -> {after[lab]}"));
    }

    [Fact]
    public void AnEmptyPartFillsByItself()
    {
        var garden = NewGarden(new Capacity(1, 0, 1));
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        garden.Core.Power = 0.3f * garden.Core.Store;
        garden.Grow(60);
        Assert.True(stem.Fill > 0.5f && garden.Core.Fill > 0.5f, $"core {garden.Core.Fill}, stem {stem.Fill}");
    }

    // ==== CAPACITY ==== \\

    [Fact]
    public void CoreStartsWithOneLink()
    {
        var garden = NewGarden();
        Assert.Equal(1, garden.Core.MaxLinks);
        Assert.NotNull(garden.GrowBranch(garden.Core, NodeKind.Stem));
        Assert.Null(garden.GrowBranch(garden.Core, NodeKind.Stem));
    }

    [Fact]
    public void RaisingCoreLinksMakesRoom()
    {
        var garden = NewGarden();
        Add(garden, garden.Core, NodeKind.Stem);
        garden.Capacity = garden.Capacity with { CoreLinks = 2 };
        Assert.NotNull(garden.GrowBranch(garden.Core, NodeKind.Stem));
        Assert.Null(garden.GrowBranch(garden.Core, NodeKind.Stem));
    }

    [Fact]
    public void StemsAndGeneratorsAreCapped()
    {
        var garden = NewGarden(); // start: 4 stems, 1 generator
        var tip = garden.Core;
        for (int i = 0; i < 4; i++) tip = Add(garden, tip, NodeKind.Stem);
        Assert.Null(garden.GrowBranch(tip, NodeKind.Stem));
        Add(garden, tip, NodeKind.Generator);
        Assert.Null(garden.GrowBranch(tip, NodeKind.Generator));
        Assert.NotNull(garden.GrowBranch(tip.Parent!, NodeKind.Lab)); // labs: only links and power limit them
    }

    [Fact]
    public void LinksAndFruitHaveLocalLimits()
    {
        var garden = NewGarden(Roomy);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        Add(garden, stem, NodeKind.Stem);
        Add(garden, stem, NodeKind.Stem);
        Assert.Null(garden.GrowBranch(stem, NodeKind.Stem)); // 3 links, counting the parent
        Add(garden, stem, NodeKind.Leaf);
        Add(garden, stem, NodeKind.Leaf);
        Assert.Null(garden.GrowBranch(stem, NodeKind.Leaf));
        Assert.Null(garden.GrowBranch(stem, NodeKind.Burr)); // not a stem's fruit
    }

    [Fact]
    public void PassiveGrowthKeepsWithinCapacity()
    {
        var garden = Grown();
        garden.Grow(Tuning.CatchUpCapSeconds);
        Assert.True(MainNodes(garden) > 4);
        Assert.True(garden.Nodes.Count(n => n.Spec.Kind == NodeKind.Stem) <= 4);
        Assert.True(garden.Nodes.Count(n => n.Spec.Kind == NodeKind.Generator) <= 1);
        Assert.Equal(1, garden.Core.Links);
    }

    [Fact]
    public void PassiveGrowthDoesntWaitForPower()
    {
        // The plant is stupid: a low garden's grove still sends what blobs it can, and they grow buds that only add
        // to the load, past what the garden can keep full. Pruning is the player's job.
        var garden = NewGarden(new Capacity(30, 0, 1));
        var stem = Add(garden, Add(garden, garden.Core, NodeKind.Stem), NodeKind.Stem);
        Add(garden, stem, NodeKind.Grove);
        for (int i = 0; i < 4; i++) stem = Add(garden, stem, NodeKind.Stem);
        for (int i = 0; i < 2; i++) Add(garden, stem, NodeKind.Lab);
        garden.Grow(3 * 24 * 3600);
        Assert.True(MainNodes(garden) > 12);
        Assert.True(GardenStats.Of(garden).Overloaded);
    }

    // ==== CATCH-UP ==== \\

    // The core, a stem, and a grove the player planted on it.
    static Garden Grown()
    {
        var garden = NewGarden();
        garden.Sprout();
        Add(garden, garden.Nodes[1], NodeKind.Grove);
        return garden;
    }

    static void AssertSame(Garden expected, Garden actual)
    {
        Assert.Equal(expected.Nodes.Count, actual.Nodes.Count);
        for (int i = 0; i < expected.Nodes.Count; i++)
        {
            var (e, a) = (expected.Nodes[i], actual.Nodes[i]);
            Assert.Equal(e.Spec.Kind, a.Spec.Kind);
            Assert.Equal(e.Parent?.Id, a.Parent?.Id);
            Assert.Equal(e.Power, a.Power, Tolerance);
            Assert.Equal(e.Forming, a.Forming);
            Assert.Equal(e.Growth, a.Growth, Tolerance);
        }
    }

    [Fact]
    public void OneLongStepMatchesManySmallOnes()
    {
        const double day = 24 * 3600;
        var once = Grown();
        var bySecond = Grown();
        var byFrame = Grown();
        once.Grow(day);
        for (int i = 0; i < day; i++) bySecond.Grow(1);
        for (int i = 0; i < day * 64; i++) byFrame.Grow(1 / 64.0); // about a 1x frame at a time (exact in binary)
        AssertSame(once, bySecond);
        AssertSame(once, byFrame);
    }

    [Fact]
    public void CatchUpMatchesLivingThroughAnOverload()
    {
        var (once, _, _) = Overloaded();
        var (live, _, _) = Overloaded();
        once.CatchUp(10 * 3600);
        for (int i = 0; i < (int)(10 * 3600 / 7); i++) live.Grow(7); // uneven chunks
        live.Grow(10 * 3600 % 7);
        Assert.Equal(once.TotalPower(), live.TotalPower(), 1e-3f);
    }

    [Fact]
    public void CatchUpIsCapped()
    {
        Assert.Equal(12 * 3600, Tuning.CatchUpCapSeconds); // (Jeremy, Dec 10; was 72 h)
        var capped = Grown();
        var exact = Grown();
        capped.CatchUp(30 * 24 * 3600);
        exact.CatchUp(Tuning.CatchUpCapSeconds);
        AssertSame(exact, capped);
    }

    // The game spreads a catch-up over frames (Main.StartCatchUp): a slice at a time grows just as all at once,
    // and only once it ends does the garden settle and take its blobs back.
    [Fact]
    public void ACatchUpInSlicesGrowsAsOneAtOnce()
    {
        var (once, _, _) = Overloaded();
        var (sliced, _, _) = Overloaded();
        once.CatchUp(10 * 3600);
        sliced.BeginCatchUp(10 * 3600);
        Assert.True(sliced.CatchingUp);
        Assert.False(sliced.ShowBlobs);
        int slices = 0;
        while (!sliced.ContinueCatchUp(0)) slices++; // the least budget: one slice a call
        Assert.True(slices > 100);
        Assert.Equal(1, sliced.CatchUpProgress, 1e-9);
        sliced.EndCatchUp();
        Assert.False(sliced.CatchingUp);
        Assert.True(sliced.ShowBlobs);
        Assert.Equal(once.TotalPower(), sliced.TotalPower(), 1e-3f);
        Assert.Equal(once.Tracking.Age, sliced.Tracking.Age, 1e-6);
    }

    // A second spell away while one is still being caught up joins it, the two together still capped.
    [Fact]
    public void SpellsJoinedInACatchUpStayCapped()
    {
        var garden = Grown();
        garden.BeginCatchUp(8 * 3600);
        garden.ContinueCatchUp(0);
        double left = garden.CatchUpLeft;
        garden.BeginCatchUp(30 * 24 * 3600);
        Assert.Equal(Tuning.CatchUpCapSeconds, garden.CatchUpLeft, 1e-6);
        Assert.Equal(8 * 3600 + (Tuning.CatchUpCapSeconds - left), garden.CatchUpTotal, 1e-6);
        Assert.InRange(garden.CatchUpProgress, 0, 0.01);
        garden.EndCatchUp();
        Assert.Equal(0, garden.CatchUpLeft);
    }

    // ==== SAVES ==== \\

    [Fact]
    public void SavesKeepTheEconomy()
    {
        var (garden, _, _) = Overloaded();
        garden.Capacity = garden.Capacity with { CoreLinks = 2 };
        garden.Grow(5 * 3600 + 3);
        var loaded = Garden.FromSave(garden.ToSave(), seed: 7);
        Assert.Equal(garden.Capacity, loaded.Capacity);
        Assert.Equal(2, loaded.Core.MaxLinks);
        Assert.Equal(garden.EconomyClock, loaded.EconomyClock);
        AssertSame(garden, loaded);
    }
}

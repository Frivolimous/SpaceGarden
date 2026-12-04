namespace SpaceGarden.Core.Tests;

// The beta's readouts (Jeremy, Dec 3-4): the motes made, reaching and amplified, for the Mote paths card (MotePaths),
// and the live countdown under a minute (Countdown).
public class ReadoutTests
{
    static Garden NewGarden(Capacity capacity)
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.Capacity = capacity;
        return garden;
    }

    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        garden.GrowBranch(parent, kind) ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    static void Fill(Garden garden)
    {
        foreach (var n in garden.Nodes) n.Power = n.Store;
    }

    // ==== GENES ==== \\

    // Made is every lab's genes as they leave; reaching, those that find the core: a lab on the core loses none.
    [Fact]
    public void ALabOnTheCoreReachesWithAllItMakes()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        var lab = Add(garden, garden.Core, NodeKind.Lab);
        Fill(garden);
        var genes = MotePaths.Of(garden).Genes;
        Assert.True(genes.Made > 0);
        Assert.Equal(Garden.BlobsPerHour(lab) * Tuning.BlobGenes, genes.Made, 9);
        Assert.Equal(genes.Made, genes.Reaching, 9);
        Assert.Equal(1, genes.Share!.Value, 9);
        Assert.Equal(0, genes.Amplified, 9);
    }

    // Far labs lose some on the way; what reaches is the gene rate (no Hub, no Amplifier).
    [Fact]
    public void FarLabsReachWithLessThanTheyMake()
    {
        var garden = NewGarden(new Capacity(6, 1, 1));
        var trunk = Add(garden, garden.Core, NodeKind.Stem);
        var fork = Add(garden, trunk, NodeKind.Stem);
        var left = Add(garden, fork, NodeKind.Stem);
        var right = Add(garden, fork, NodeKind.Stem);
        Add(garden, right, NodeKind.Stem);
        var lab = Add(garden, left, NodeKind.Lab);
        var other = Add(garden, left, NodeKind.Lab);
        Fill(garden);
        var genes = MotePaths.Of(garden).Genes;
        Assert.Equal((Garden.BlobsPerHour(lab) + Garden.BlobsPerHour(other)) * Tuning.BlobGenes, genes.Made, 6);
        Assert.Equal(GardenStats.Of(garden).GenesPerHour, genes.Reaching, 9);
        Assert.InRange(genes.Share!.Value, 0.1, 0.99);
    }

    // An Amplifier on the way: what it adds is counted apart, and reaching and amplified add up to the gene rate.
    [Fact]
    public void AnAmplifiersGenesAreCountedApart()
    {
        var garden = NewGarden(new Capacity(6, 1, 1, WildFlowers: 1));
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var amplifier = Add(garden, stem, NodeKind.Amplifier);
        var beyond = Add(garden, amplifier, NodeKind.Stem);
        Add(garden, stem, NodeKind.Lab);
        Add(garden, beyond, NodeKind.Lab);
        Fill(garden);
        var genes = MotePaths.Of(garden).Genes;
        Assert.True(genes.Amplified > 0);
        Assert.True(genes.Reaching < genes.Made);
        Assert.Equal(GardenStats.Of(garden).GenesPerHour, genes.Reaching + genes.Amplified, 9);
    }

    // No labs, no genes either way, and no share.
    [Fact]
    public void NoLabsNoGenes()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        Add(garden, garden.Core, NodeKind.Stem);
        var genes = MotePaths.Of(garden).Genes;
        Assert.Equal(0, genes.Made);
        Assert.Equal(0, genes.Reaching);
        Assert.Null(genes.Share);
    }

    // ==== GROWTH ==== \\

    // core - stem - grove, the stem's only other link: with a bud forming in the stem, every growth mote is taken there.
    [Fact]
    public void ABudFormingNextToTheGroveTakesAllItsGrowth()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var grove = Add(garden, stem, NodeKind.Grove);
        stem.Forming = NodeKind.Lab;
        Fill(garden);
        Assert.Equal(1, MotePaths.GrowthTaken(garden, grove), 9);
        var growth = MotePaths.Of(garden).Growth;
        Assert.Equal(Garden.BlobsPerHour(grove), growth.Made, 6);
        Assert.Equal(growth.Made, growth.Reaching, 6);
    }

    // Nowhere to put growth (no passive buds, every part's fruit full, nothing forming): it all fades.
    [Fact]
    public void AGardenWithNoRoomTakesNoGrowth()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        garden.PassiveGrowth = false;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var grove = Add(garden, stem, NodeKind.Grove);
        foreach (var part in garden.Nodes.ToList())
            while (part.CanFruit && garden.GrowFruit(part) != null) { }
        Fill(garden);
        Assert.Equal(0, MotePaths.GrowthTaken(garden, grove), 12);
        var growth = MotePaths.Of(garden).Growth;
        Assert.True(growth.Made > 0);
        Assert.Equal(0, growth.Reaching, 12);
        Assert.Equal(0, growth.Share!.Value, 12);
    }

    // The odds agree with the growth motes' real walk, where parts take one at AbsorbChance.
    [Fact]
    public void GrowthTakenMatchesTheWalk()
    {
        var garden = NewGarden(new Capacity(6, 1, 1));
        var trunk = Add(garden, garden.Core, NodeKind.Stem);
        var fork = Add(garden, trunk, NodeKind.Stem);
        var left = Add(garden, fork, NodeKind.Stem);
        var right = Add(garden, fork, NodeKind.Stem);
        var grove = Add(garden, left, NodeKind.Grove);
        var far = Add(garden, right, NodeKind.Stem);
        Add(garden, far, NodeKind.Lab);
        // No room anywhere but the bud forming far out on the right.
        garden.PassiveGrowth = false;
        foreach (var part in garden.Nodes.ToList())
            while (part.CanFruit && garden.GrowFruit(part) != null) { }
        far.Forming = NodeKind.Stem;
        Fill(garden);
        double taken = MotePaths.GrowthTaken(garden, grove);
        Assert.InRange(taken, 0.2, 0.999);
        const int walks = 40_000;
        int found = 0;
        for (int i = 0; i < walks; i++)
            if (garden.WalkGrowth(grove)) found++;
        Assert.Equal(taken, found / (double)walks, 0.012);
        // (No Amplifier: what's taken is all reaching.)
        var growth = MotePaths.Of(garden).Growth;
        Assert.Equal(growth.Made * taken, growth.Reaching, 6);
        Assert.Equal(0, growth.Amplified, 9);
    }

    // ==== BUFFS ==== \\

    // core - stem - Buffer: every buff mote finds the core, which takes buffs; once the core is buffed, none is used.
    [Fact]
    public void ABuffIsUsedByThePartThatTakesIt()
    {
        var garden = NewGarden(new Capacity(6, 1, 1, WildFlowers: 1));
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var buffer = Add(garden, stem, NodeKind.Buffer);
        Fill(garden);
        var buffs = MotePaths.Of(garden).Buffs;
        Assert.True(buffs.Made > 0);
        Assert.Equal(Garden.BlobsPerHour(buffer), buffs.Made, 6);
        Assert.Equal(buffs.Made, buffs.Reaching, 9);
        Assert.Equal(0, buffs.Amplified);

        garden.Core.Buff = 100;
        Assert.Equal(0, MotePaths.Of(garden).Buffs.Reaching, 12);
    }

    // ==== COUNTDOWN ==== \\

    // Above a minute the estimate shows as it comes.
    [Fact]
    public void AboveAMinuteTheEstimateShowsAsItComes()
    {
        var countdown = new Countdown();
        Assert.Equal(600, countdown.Track(600, 0));
        Assert.Equal(300, countdown.Track(300, 1));
        Assert.Null(countdown.Track(null, 2));
    }

    // Genes land in lumps: the estimate stalls, then drops. The count runs on the clock regardless, a second a second.
    [Fact]
    public void ItCountsDownSteadilyThroughALumpyEstimate()
    {
        var countdown = new Countdown();
        double? last = null;
        for (int tick = 0; tick <= 80; tick++) // half-second refreshes, 40 s
        {
            double now = tick * 0.5;
            double estimate = 50 - Math.Floor(now / 3) * 3; // a 3 s lump of genes lands every 3 s
            var shown = countdown.Track(estimate, now)!.Value;
            if (last is { } before) Assert.Equal(before - 0.5, shown, 9);
            last = shown;
        }
    }

    // A real change of rate (a lab planted): it takes the new estimate at once, up or down.
    [Fact]
    public void ARealChangeOfRateJumpsOnce()
    {
        var countdown = new Countdown();
        countdown.Track(50, 0);
        Assert.Equal(49, countdown.Track(48, 1)!.Value, 9); // within slack: it keeps counting
        Assert.Equal(20, countdown.Track(20, 2)!.Value, 9); // far off: it jumps
        Assert.Equal(19, countdown.Track(20, 3)!.Value, 9);
        Assert.Equal(45, countdown.Track(45, 4)!.Value, 9); // slower now: back up
    }

    // It holds at a second while the genes are still to come; ready, it shows 0 (the readout then says so).
    [Fact]
    public void ItHoldsAtOneSecondUntilReady()
    {
        var countdown = new Countdown();
        countdown.Track(3, 0);
        Assert.Equal(1, countdown.Track(3, 5)!.Value, 9);
        Assert.Equal(1, countdown.Track(2, 6)!.Value, 9);
        Assert.Equal(0, countdown.Track(0, 7)!.Value, 9);
    }
}

namespace SpaceGarden.Core.Tests;

// The beta's readouts (Jeremy, Dec 3): the garden's genes and growth made against used (GardenStats), and the live
// countdown under a minute (Countdown).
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

    // The readout shows the waste (Dec 4): the share of what's made that never gets used, never under nothing.
    [Theory]
    [InlineData(100, 75, 0.25)]
    [InlineData(100, 100, 0.0)]
    [InlineData(100, 130, 0.0)]
    [InlineData(100, 0, 1.0)]
    public void TheShareLostIsWhatIsMadeButNotUsed(double made, double used, double lost) =>
        Assert.Equal(lost, GardenStats.LostShare(made, used)!.Value, 6);

    [Fact]
    public void NothingMadeLosesNoShare() => Assert.Null(GardenStats.LostShare(0, 0));

    // ==== GENES MADE AND USED ==== \\

    // Made is every lab's genes as they leave; used, those that find the core: a lab on the core loses none.
    [Fact]
    public void ALabOnTheCoreUsesAllTheGenesItMakes()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        var lab = Add(garden, garden.Core, NodeKind.Lab);
        Fill(garden);
        var stats = GardenStats.Of(garden);
        Assert.Equal(Garden.BlobsPerHour(lab) * Tuning.BlobGenes, stats.GenesMadePerHour, 9);
        Assert.True(stats.GenesMadePerHour > 0);
        Assert.Equal(stats.GenesMadePerHour, stats.GenesUsedPerHour, 9);
    }

    // Far labs lose some on the way: used is the rate reaching the core (the gene ETA's), below made.
    [Fact]
    public void FarLabsUseLessThanTheyMake()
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
        var stats = GardenStats.Of(garden);
        Assert.Equal((Garden.BlobsPerHour(lab) + Garden.BlobsPerHour(other)) * Tuning.BlobGenes, stats.GenesMadePerHour, 6);
        Assert.Equal(stats.GenesPerHour, stats.GenesUsedPerHour, 9); // (no Hub)
        Assert.InRange(stats.GenesUsedPerHour, 0.1 * stats.GenesMadePerHour, 0.99 * stats.GenesMadePerHour);
    }

    // No labs, no genes either way.
    [Fact]
    public void NoLabsNoGenes()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        Add(garden, garden.Core, NodeKind.Stem);
        var stats = GardenStats.Of(garden);
        Assert.Equal(0, stats.GenesMadePerHour);
        Assert.Equal(0, stats.GenesUsedPerHour);
    }

    // ==== GROWTH MADE AND USED ==== \\

    // core - stem - grove, the stem's only other link: with a bud forming in the stem, every growth blob is taken there.
    [Fact]
    public void ABudFormingNextToTheGroveTakesAllItsGrowth()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var grove = Add(garden, stem, NodeKind.Grove);
        stem.Forming = NodeKind.Lab;
        Fill(garden);
        Assert.Equal(1, GardenStats.GrowthTaken(garden, grove), 9);
        var stats = GardenStats.Of(garden);
        Assert.Equal(Garden.BlobsPerHour(grove), stats.GrowthMadePerHour, 6);
        Assert.Equal(stats.GrowthMadePerHour, stats.GrowthUsedPerHour, 6);
    }

    // Nowhere to put growth (no passive buds, every part's fruit full, nothing forming): it all fades.
    [Fact]
    public void AGardenWithNoRoomUsesNoGrowth()
    {
        var garden = NewGarden(new Capacity(4, 1, 1));
        garden.PassiveGrowth = false;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var grove = Add(garden, stem, NodeKind.Grove);
        foreach (var part in garden.Nodes.ToList())
            while (part.CanFruit && garden.GrowFruit(part) != null) { }
        Fill(garden);
        Assert.Equal(0, GardenStats.GrowthTaken(garden, grove), 12);
        var stats = GardenStats.Of(garden);
        Assert.True(stats.GrowthMadePerHour > 0);
        Assert.Equal(0, stats.GrowthUsedPerHour, 12);
    }

    // The odds agree with the growth blobs' real walk, where parts take one at AbsorbChance.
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
        double taken = GardenStats.GrowthTaken(garden, grove);
        Assert.InRange(taken, 0.2, 0.999);
        const int walks = 40_000;
        int found = 0;
        for (int i = 0; i < walks; i++)
            if (garden.WalkGrowth(grove)) found++;
        Assert.Equal(taken, found / (double)walks, 0.012);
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

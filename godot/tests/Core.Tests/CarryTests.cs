using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7d, the carrying jobs (DESIGN.md, Crawlers > Carrying, and the command table): the jobs learned and saved,
// Research (a Note to the core, as genes) and Power (a Watts to the nearest part not charged, charging it), their scores, the
// fruit used up on delivery and lost with a death or a cut path. The catch-up's agreement is in FoodGateTests.
public class CarryTests
{
    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - a - b, two stems in a line, every cap open, nothing growing alone, full of power, no crawlers yet.
    static (Garden Garden, PlantNode A, PlantNode B) Line(int seed = 7)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        var a = Add(garden, garden.Core, NodeKind.Stem);
        var b = Add(garden, a, NodeKind.Stem);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return (garden, a, b);
    }

    // A flower on this part with its fruit grown, each this full.
    static PlantNode Bearing(Garden garden, PlantNode on, NodeKind kind, int fruit = 3, float fill = 1)
    {
        var flower = Add(garden, on, kind);
        flower.Power = flower.Store;
        for (int i = 0; i < fruit; i++) Add(garden, flower, NodeSpecs.All[kind].Fruit!.Value).Power = NodeBase.FruitStore * fill;
        return flower;
    }

    static void Run(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds; t += Tuning.EconomyStepSeconds) garden.Grow(Tuning.EconomyStepSeconds);
    }

    // A full crawler at this part, starting this job now.
    static Crawler Worker(Garden garden, PlantNode at, CommandKind job)
    {
        garden.Colony.Learn(job);
        var crawler = garden.Colony.Spawn(at, health: 1);
        garden.Colony.SetCommand(crawler, job);
        return crawler;
    }

    // ==== LEARNING ==== \\

    [Fact]
    public void LearningAJobAddsItsCommandAndJoinsThePreferencePool()
    {
        var (garden, _, _) = Line();
        var colony = garden.Colony;
        var type = CrawlerTypes.Crawler;
        Assert.DoesNotContain(CommandKind.Research, colony.CommandsOf(type));
        Assert.Equal([CommandKind.Wander], colony.PreferencesOf(type));
        Assert.True(colony.Learn(CommandKind.Research));
        Assert.False(colony.Learn(CommandKind.Research)); // once
        Assert.True(colony.Learn(CommandKind.Power));
        Assert.False(colony.Learn(CommandKind.Bless)); // the Shaman's, not a job
        Assert.False(colony.Learn(CommandKind.Execute)); // the Shaman's too
        Assert.False(colony.Learn(CommandKind.Eat));
        Assert.Equal([CommandKind.Research, CommandKind.Power], colony.Learned);
        Assert.Equal([.. type.Commands, CommandKind.Research, CommandKind.Power], colony.CommandsOf(type));
        Assert.Equal([CommandKind.Wander, CommandKind.Research, CommandKind.Power], colony.PreferencesOf(type));
        // Newborns roll from the whole pool: all three show up.
        var rolled = Enumerable.Range(0, 60).Select(_ => colony.Spawn(garden.Core).Preference).ToHashSet();
        Assert.Equal(3, rolled.Count);
    }

    [Fact]
    public void ACrawlerAliveWhenAJobIsLearnedTakesItUp()
    {
        var (garden, a, b) = Line();
        Bearing(garden, b, NodeKind.Lab);
        var crawler = garden.Colony.Spawn(garden.Core, health: 1);
        Run(garden, 20);
        Assert.Equal(0, garden.Colony.Researched);
        garden.Colony.Learn(CommandKind.Research); // 3 of 3 Notes ripe: 0.65, under Wander and Idle's 1 to 1.15
        Run(garden, 40);
        Assert.True(garden.Colony.Researched > 0);
        Assert.Equal(CommandKind.Wander, crawler.Preference); // it keeps the love it was born with
    }

    [Fact]
    public void TheJobsLearnedSurviveTheSave()
    {
        var (garden, _, _) = Line();
        Assert.Null(garden.ToSave().Jobs);
        garden.Colony.Learn(CommandKind.Power);
        garden.Colony.Learn(CommandKind.Research);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        Assert.Contains("\"Jobs\":[\"Power\",\"Research\"]", json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, seed: 7);
        Assert.Equal([CommandKind.Power, CommandKind.Research], loaded.Colony.Learned);
        // A save from before 7d (no Jobs) loads with none.
        var old = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json.Replace("\"Jobs\":[\"Power\",\"Research\"]", "\"Jobs\":null"), SaveJson.Options)!);
        Assert.Empty(old.Colony.Learned);
    }

    // ==== WEIGHTS ==== \

    [Fact]
    public void ResearchWeighsByTheShareOfNotesRipe()
    {
        var (garden, a, b) = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core);
        crawler.Preference = CommandKind.Wander;
        var research = Command.All[CommandKind.Research];
        Assert.Equal(0, research.Weight(crawler, colony)); // no lab
        var lab = Bearing(garden, b, NodeKind.Lab, fill: 0.5f); // unripe (60% is the line)
        Assert.Equal(0, research.Weight(crawler, colony));
        lab.Fruits[0].Power = 100;
        Assert.Equal(20.0 / 3, research.Weight(crawler, colony), 9); // 1 of the 3 a lab holds
        foreach (var note in lab.Fruits) note.Power = 100;
        Assert.Equal(20, research.Weight(crawler, colony), 9);
        Bearing(garden, a, NodeKind.Lab, fruit: 0); // a second lab, empty: 3 of 6
        Assert.Equal(10, research.Weight(crawler, colony), 9);
        crawler.Preference = CommandKind.Research;
        Assert.Equal(30, research.Weight(crawler, colony), 9); // loved: ×3
        lab.Fruits[0].ClaimedBy = colony.Spawn(garden.Core); // a claimed Note isn't ripe for another
        Assert.Equal(20 * 2.0 / 6 * 3, research.Weight(crawler, colony), 9);
    }

    [Fact]
    public void PowerWeighsByTheShareOfPartsNotCharged()
    {
        // (Jeremy, Dec 6: Wattkeepers charge any part a Buffer could buff, or a Buffer.)
        var (garden, a, b) = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core);
        crawler.Preference = CommandKind.Wander;
        var power = Command.All[CommandKind.Power];
        var lab = Add(garden, b, NodeKind.Lab);
        Assert.Equal(0, power.Weight(crawler, colony)); // no Watts
        var grove = Bearing(garden, a, NodeKind.Grove);
        // The core, the lab and the grove may be charged (the stems may not): none is yet.
        Assert.Equal(Tuning.CrawlerPowerPull, power.Weight(crawler, colony), 9);
        lab.Charge = 10;
        Assert.Equal(Tuning.CrawlerPowerPull * 2 / 3, power.Weight(crawler, colony), 9);
        crawler.Preference = CommandKind.Power;
        Assert.Equal(Tuning.CrawlerPowerPull * 2 / 3 * 3, power.Weight(crawler, colony), 9); // loved: ×3
        Assert.Equal(garden.Core, PowerCommand.Target(garden.Core, colony)); // the nearest not charged: where it stands
        garden.Core.Charge = 10;
        Assert.Equal(grove, PowerCommand.Target(garden.Core, colony)); // core - a - grove, not a stem, and the lab is charged
        grove.Charge = 10;
        Assert.Equal(0, power.Weight(crawler, colony)); // all charged
        Assert.Null(PowerCommand.Target(garden.Core, colony));
    }

    [Fact]
    public void AChargedPartHoldsAndWorksUpToAQuarterMore()
    {
        var (garden, _, b) = Line();
        var lab = Add(garden, b, NodeKind.Lab);
        lab.Power = lab.Store * 1.4f;
        Assert.Equal(1, Garden.Output(lab));
        Assert.Equal(lab.Store, Garden.PowerCap(lab));
        lab.Charge = Tuning.CrawlerChargeSeconds;
        Assert.Equal(1 + Tuning.CrawlerChargeBonus, Garden.Output(lab), 6); // 130%, not 140%
        Assert.Equal(lab.Store * (1 + Tuning.CrawlerChargeBonus), Garden.PowerCap(lab), 3); // a lab of 200: 250
        Run(garden, Tuning.CrawlerChargeSeconds + 1); // and it wears off
        Assert.Equal(0, lab.Charge);
        Assert.True(Garden.Output(lab) <= 1);
    }


    // ==== RESEARCH ==== \\

    [Fact]
    public void ResearchCarriesANoteToTheCoreAsGenes()
    {
        var (garden, a, b) = Line();
        var lab = Bearing(garden, b, NodeKind.Lab);
        var crawler = Worker(garden, lab, CommandKind.Research);
        double balance = garden.GeneBalance, genes = garden.Genes;
        // Grab (1 s), carry lab - b - a - core (3 links at 0.42 a second, carrying: 7.1 s), hand over (0.5 s).
        Run(garden, 1.2);
        Assert.Equal(CommandKind.Research, crawler.Command);
        var note = crawler.Carrying;
        Assert.NotNull(note);
        Assert.Equal(NodeKind.Research, note!.Spec.Kind);
        Assert.Equal(2, lab.Fruits.Count); // off the plant: its +10% goes with it
        Assert.DoesNotContain(note, garden.Nodes);
        Run(garden, 6);
        Assert.Equal(0, garden.Colony.Researched);
        Assert.Equal(note, crawler.Carrying);
        Run(garden, 2);
        Assert.Equal(1, garden.Colony.Researched);
        Assert.Equal(garden.Core, crawler.At);
        Assert.Null(crawler.Carrying); // used up
        Assert.Equal(100 * Tuning.CrawlerResearchRatio, garden.Colony.GenesCarried, 6); // 10 genes
        // Counted as genes reaching the core are: the balance, the lifetime total and the tracking.
        Assert.True(garden.GeneBalance - balance >= 100 * Tuning.CrawlerResearchRatio);
        Assert.True(garden.Genes - genes >= 100 * Tuning.CrawlerResearchRatio);
        var history = garden.Tracking.History.ToSave();
        Assert.True(history.Minutes.Sum(m => m.Genes) + history.Open.Genes >= 100 * Tuning.CrawlerResearchRatio);
        Assert.Equal(0, garden.HubGenes);
    }

    [Fact]
    public void AResearcherBesideTheCoreDeliversTheNoteAsItWas()
    {
        var (garden, _, _) = Line();
        var lab = Bearing(garden, garden.Core, NodeKind.Lab, fill: 0.8f);
        var crawler = Worker(garden, lab, CommandKind.Research);
        Run(garden, 1.2 + 1 / (Tuning.CrawlerSpeed * (1 - Tuning.CrawlerCarrySlow)) + 0.6); // (carrying: 70% speed)
        Assert.Equal(1, garden.Colony.Researched);
        Assert.Equal(80 * Tuning.CrawlerResearchRatio, garden.Colony.GenesCarried, 3); // a fruit's power as it was
    }

    [Fact]
    public void NoRipeNoteFrustratesResearch()
    {
        var (garden, _, b) = Line();
        Bearing(garden, b, NodeKind.Lab, fill: 0.5f);
        var crawler = Worker(garden, garden.Core, CommandKind.Research);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Research, crawler.FrustratedBy);
    }

    // ==== POWER ==== \\

    [Fact]
    public void PowerCarriesWattsToTheNearestUnchargedPartAndChargesIt()
    {
        var (garden, a, b) = Line();
        var grove = Bearing(garden, garden.Core, NodeKind.Grove);
        var lab = Add(garden, b, NodeKind.Lab);
        lab.Power = lab.Store; // full: a charge lets it hold a quarter more
        garden.Core.Charge = grove.Charge = 1000; // (so the lab is the nearest not charged)
        var crawler = Worker(garden, grove, CommandKind.Power);
        Run(garden, 1.2);
        Assert.Equal(NodeKind.Watts, crawler.Carrying?.Spec.Kind);
        Assert.Equal(2, grove.Fruits.Count);
        // grove - core - a - b - lab: 4 links (6.7 s), then the hand-over.
        for (double t = 0; t < 10 && garden.Colony.Powered == 0; t += Tuning.EconomyStepSeconds)
            garden.Grow(Tuning.EconomyStepSeconds);
        Assert.Equal(1, garden.Colony.Powered);
        Assert.Equal(lab, crawler.At);
        Assert.Null(crawler.Carrying);
        Assert.Equal(100 * Tuning.CrawlerPowerRatio, garden.Colony.PowerCarried, 6); // a full Watts: 100
        Assert.True(lab.Charge > Tuning.CrawlerChargeSeconds - 1);
        Assert.True(lab.Fill > 1.2, $"the lab is {lab.Fill:0%} full"); // past full, as charged (less what it burns)
    }


    [Fact]
    public void WithNowhereToTakeItPowerHandsItOverWhereItStands()
    {
        // (The old cancelPath's intent: with no part to take it to, it delivers where it is.)
        var (garden, _, _) = Line();
        var grove = Bearing(garden, garden.Core, NodeKind.Grove);
        garden.Core.Charge = grove.Charge = 1000; // every part it may charge is charged
        var crawler = Worker(garden, grove, CommandKind.Power);
        Run(garden, 2);
        Assert.Equal(1, garden.Colony.Powered);
        Assert.Equal(grove, crawler.At);
    }

    // ==== LOSING IT ==== \\

    [Fact]
    public void ACarriedFruitIsLostWhenItsCrawlerDies()
    {
        var (garden, a, b) = Line();
        var lab = Bearing(garden, b, NodeKind.Lab);
        var crawler = Worker(garden, lab, CommandKind.Research);
        Run(garden, 1.2);
        Assert.NotNull(crawler.Carrying);
        crawler.Health = 0.01; // dies on the way (about 1.4 s)
        Run(garden, 8);
        Assert.True(crawler.Dead);
        Assert.Equal(DeathCause.Starved, crawler.Cause);
        Assert.Null(crawler.Carrying);
        Assert.Equal(0, garden.Colony.Researched);
        Assert.Equal(0, garden.Colony.GenesCarried);
        Assert.Equal(2, lab.Fruits.Count); // not put back
    }

    [Fact]
    public void ACarriedFruitIsLostWhenItsPathIsCut()
    {
        var (garden, a, b) = Line();
        var side = Add(garden, a, NodeKind.Lab);
        side.Power = 10;
        // A Wattkeeper on the tip, carrying to the side lab past a; the lab it's heading to is cut.
        var grove = Bearing(garden, b, NodeKind.Grove);
        garden.Core.Charge = grove.Charge = 1000; // (so the side lab is the nearest not charged)
        var crawler = Worker(garden, grove, CommandKind.Power);
        Run(garden, 1.2);
        Assert.NotNull(crawler.Carrying);
        garden.Prune(side);
        for (double t = 0; t < 10 && crawler.Command != CommandKind.Frustrated; t += Tuning.EconomyStepSeconds)
            garden.Grow(Tuning.EconomyStepSeconds);
        Assert.False(crawler.Dead);
        Assert.Equal(CommandKind.Frustrated, crawler.Command);
        Assert.Equal(CommandKind.Power, crawler.FrustratedBy);
        Assert.True(crawler.FrustratedStepping);
        Assert.Equal(a, crawler.At);
        Assert.Null(crawler.Carrying);
        Assert.Equal(0, garden.Colony.Powered);
        Assert.Equal(2, grove.Fruits.Count); // not put back
    }

    [Fact]
    public void ACarriedFruitIsLostWhenItsCarrierIsPruned()
    {
        var (garden, a, b) = Line();
        var lab = Bearing(garden, b, NodeKind.Lab);
        var crawler = Worker(garden, lab, CommandKind.Research);
        Run(garden, 2.5); // carrying, on its way from the lab to b
        Assert.NotNull(crawler.Carrying);
        garden.Prune(b);
        Assert.True(crawler.Dead);
        Assert.Null(crawler.Carrying);
        Run(garden, 8);
        Assert.Equal(0, garden.Colony.GenesCarried);
    }

    // ==== LOOKS ==== \\

    [Fact]
    public void TheCarryingJobsShowInTheirColours()
    {
        Assert.Equal(0x9370E0u, CommandLook.Rgb(CommandKind.Research)); // purple
        Assert.Equal(0xE5E570u, CommandLook.Rgb(CommandKind.Power)); // yellow
        Assert.Equal("Loves to Research", CommandLook.Loves(new Crawler(0, CrawlerTypes.Crawler, null!, 1, CommandKind.Research)));
    }
}

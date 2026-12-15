using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceGarden.Core.Tests;

// Bloomlings and evolutions (DESIGN.md, Bloomlings and evolutions; step 5c): the fill and the choice, the target, the
// bloom, an unlock, repeats and the save. Minimal, as step 5 asks.
public class BloomlingTests
{
    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        garden.GrowBranch(parent, kind) ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // The widget's own save options (SaveFile.Options).
    static readonly JsonSerializerOptions Json = SaveJson.Options;

    // A Bloomling's store before its choice: full, it offers its evolutions.
    static float Choice => NodeSpecs.All[NodeKind.Bloomling].PowerStore;

    // core - stem - Bloomling, the core with room for a second branch, nothing growing on its own.
    static (Garden Garden, PlantNode Stem, PlantNode Bloomling) Make(int seed = 3)
    {
        var garden = Garden.New(Layout.Radial, seed);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(10, 4, 2, Bloomlings: 1); // a slot bought (a new garden has none)
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var bloomling = Add(garden, stem, NodeKind.Bloomling);
        return (garden, stem, bloomling);
    }

    // Keeps every part but the Bloomlings full while time passes, so they're fed as fast as their neighbours can send.
    static void GrowFull(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds; t += 1)
        {
            foreach (var n in garden.Nodes)
                if (!n.IsBloomling) n.Power = n.Store;
            garden.Grow(1);
        }
    }

    [Fact]
    public void ABloomlingTakesASlotFillsToTheChoiceAndWaits()
    {
        var (garden, stem, bloomling) = Make();
        Assert.Equal(1, garden.BloomlingsUsed);
        Assert.False(garden.CanSproutFrom(stem, NodeKind.Bloomling)); // its one slot is taken
        Assert.Equal(0, Garden.FullUpkeepPerSecond(bloomling)); // it costs nothing
        Assert.Equal(0, Garden.TransferPerSecond(bloomling)); // and sends nothing on

        GrowFull(garden, 2);
        Assert.True(bloomling.Power > 0);
        Assert.False(bloomling.Choosing);
        GrowFull(garden, 120);
        Assert.True(bloomling.Power >= Choice - 1e-3f);
        Assert.True(bloomling.Choosing);
        Assert.Equal(Tuning.ChoiceCount, bloomling.Offers!.Distinct().Count());
        var offers = bloomling.Offers.ToList();
        GrowFull(garden, 60);
        Assert.Equal(offers, bloomling.Offers); // rolled once
        Assert.True(bloomling.Power <= Choice + Garden.Clump(stem)); // full, it takes no more
    }

    [Fact]
    public void ChoosingRaisesTheStoreToTheTarget()
    {
        var (garden, _, bloomling) = Make();
        garden.FillBloomling(bloomling, Choice);
        var kind = bloomling.Offers![0];
        Assert.False(garden.Choose(bloomling, Enum.GetValues<EvolutionKind>().First(k => !bloomling.Offers.Contains(k))));
        Assert.True(garden.Choose(bloomling, kind));
        Assert.Equal(Tuning.FirstBloom, bloomling.Evolution!.Target);
        Assert.Equal((float)Tuning.FirstBloom, bloomling.Store);
        Assert.Equal(Choice, bloomling.Power); // so it's a fifth full
        Assert.Equal(0, garden.Blooms); // its mark comes at the bloom
        Assert.Equal(garden.Tracking.Age, bloomling.Evolution.ChosenAt);
        Assert.Equal(1, garden.BloomlingsUsed); // still its slot
        // Each later evolution's target five times the last.
        Assert.Equal(Tuning.FirstBloom * Tuning.BloomGrowth, garden.NextTarget);
        garden.EvolveNow(EvolutionKind.WildBloom);
        Assert.Equal(Tuning.FirstBloom * Tuning.BloomGrowth * Tuning.BloomGrowth, garden.NextTarget);
    }

    [Fact]
    public void ABloomBecomesItsWildFlowerAndRaisesTheLimits()
    {
        var (garden, stem, bloomling) = Make();
        garden.FillBloomling(bloomling, Choice);
        bloomling.Offers = [EvolutionKind.BuildYourCore];
        Assert.True(garden.Choose(bloomling, EvolutionKind.BuildYourCore));
        var before = garden.Capacity;
        float coreGen = Garden.FullProductionPerSecond(garden.Core);

        garden.FillBloomling(bloomling, (float)Tuning.FirstBloom);
        Assert.DoesNotContain(bloomling, garden.Nodes);
        var ember = Assert.Single(stem.Branches);
        Assert.Equal(NodeKind.Ember, ember.Spec.Kind);
        Assert.Equal(ember.Store, ember.Power); // full, from what the Bloomling held
        Assert.Contains(ember, garden.JustBloomed); // for the view's burst
        Assert.Equal(before.WildFlowers + 1, garden.Capacity.WildFlowers);
        Assert.Equal(before.Generators + 1, garden.Capacity.Generators); // an Ember takes a generator slot: it costs nothing
        Assert.Equal(1, garden.WildCount);
        Assert.Equal(0, garden.FreeWildSlots);
        Assert.Equal(coreGen * 2f, Garden.FullProductionPerSecond(garden.Core), 3);
        Assert.Equal(1, garden.BloomlingsUsed); // the slot stays used
        Assert.Contains(garden.Tracking.Journal, e => e.Kind == JournalKind.Bloomed);

        // Pruning the flower takes only the flower.
        garden.Prune(ember);
        Assert.Equal(coreGen * 2f, Garden.FullProductionPerSecond(garden.Core), 3);
        Assert.Empty(garden.Core.Fruits); // the record is data, nothing on the core
        Assert.Equal(1, garden.Blooms);
        Assert.Equal(1, garden.BloomlingsUsed);
    }

    [Fact]
    public void AFlowerEvolutionBoostsItsBase()
    {
        var (garden, stem, _) = Make();
        var generator = Add(garden, stem, NodeKind.Generator);
        float gen = Garden.FullProductionPerSecond(generator);
        garden.EvolveNow(EvolutionKind.PulsarPower);
        Assert.True(Garden.FullProductionPerSecond(generator) > gen);
    }

    [Fact]
    public void RepeatsWaitForFiveEvolutionsAndAddUp()
    {
        var garden = Garden.New(Layout.Radial, seed: 3);
        float coreGen = Garden.FullProductionPerSecond(garden.Core);
        Assert.DoesNotContain(EvolutionKind.LongStemmed, garden.Offerable()); // held back until repeats come
        garden.EvolveNow(EvolutionKind.SmartParticles);
        Assert.Equal(0.5f, garden.SmartChance);
        garden.EvolveNow(EvolutionKind.BuildYourCore);
        Assert.DoesNotContain(EvolutionKind.BuildYourCore, garden.Offerable());
        garden.EvolveNow(EvolutionKind.WildBloom);
        garden.EvolveNow(EvolutionKind.MorePower);
        garden.EvolveNow(EvolutionKind.PulsarPower);
        Assert.Equal(5, garden.Evolved.Count);
        Assert.Contains(EvolutionKind.BuildYourCore, garden.Offerable());
        Assert.Contains(EvolutionKind.LongStemmed, garden.Offerable());

        // Each level adds level I's effect again: core power ×2, then ×3 (Nov 3).
        Assert.Equal(coreGen * 2f, Garden.FullProductionPerSecond(garden.Core), 3);
        var repeat = garden.EvolveNow(EvolutionKind.BuildYourCore)!;
        Assert.Equal("Core Growth II", repeat.Name);
        Assert.Equal(coreGen * 3f, Garden.FullProductionPerSecond(garden.Core), 3);
        // Smart Particles II: always; then at its limit.
        garden.EvolveNow(EvolutionKind.SmartParticles);
        Assert.Equal(1f, garden.SmartChance);
        Assert.DoesNotContain(EvolutionKind.SmartParticles, garden.Offerable());
    }

    [Fact]
    public void LabAndGeneratorEvolutionsReachTheirWildFlowers()
    {
        // Nov 3: Rapid Evolution raises every lab kind's blob size (not their rate; ×1.5 since Nov 4); Pulsar Power doubles every
        // generator kind's power; More Power doubles the transfer of all but the Pulsar; Wild Bloom adds a quarter.
        var (garden, stem, _) = Make();
        garden.Capacity = garden.Capacity with { WildFlowers = 3 };
        var lichen = Add(garden, stem, NodeKind.Lichen);
        var branch = Add(garden, garden.Core, NodeKind.Stem);
        var pulsar = Add(garden, branch, NodeKind.Pulsar);
        var ember = Add(garden, branch, NodeKind.Ember);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        float blobs = Garden.FullBlobsPerHour(lichen), power = Garden.FullProductionPerSecond(pulsar);
        float emberTransfer = Garden.TransferPerSecond(ember), pulsarTransfer = Garden.TransferPerSecond(pulsar);
        garden.EvolveNow(EvolutionKind.RapidEvolution);
        garden.EvolveNow(EvolutionKind.PulsarPower);
        garden.EvolveNow(EvolutionKind.MorePower);
        Assert.Equal(blobs, Garden.FullBlobsPerHour(lichen), 3);
        Assert.Equal(1.5f * NodeSpecs.All[NodeKind.Lichen].BlobValue, Garden.ValueOf(lichen), 3);
        Assert.Equal(power * 2, Garden.FullProductionPerSecond(pulsar), 3);
        Assert.Equal(emberTransfer * 2, Garden.TransferPerSecond(ember), 3);
        Assert.Equal(pulsarTransfer, Garden.TransferPerSecond(pulsar), 3);
        garden.EvolveNow(EvolutionKind.WildBloom);
        Assert.Equal(power * 2 * 1.25f, Garden.FullProductionPerSecond(pulsar), 3);
        Assert.Equal(blobs * 1.25f, Garden.FullBlobsPerHour(lichen), 3);
    }

    [Fact]
    public void TheRetiredEvolutionsAreNeverOfferedAndResonantFrequencyStrengthensBuffs()
    {
        var garden = Garden.New(Layout.Radial, seed: 3);
        for (int i = 0; i < 6; i++) garden.EvolveNow(EvolutionKind.SmartParticles + (i % 2));
        Assert.DoesNotContain(EvolutionKind.TwinStars, garden.Offerable());
        Assert.DoesNotContain(EvolutionKind.BigStem, garden.Offerable());
        Assert.Contains(EvolutionKind.ResonantFrequency, garden.Offerable());
        garden.EvolveNow(EvolutionKind.ResonantFrequency);
        garden.EvolveNow(EvolutionKind.ResonantFrequency);
        Assert.Equal(1f, garden.ResonantBonus, 3); // 250% of the output: +0.5, +0.5 more on the base +0.5
        // A buff on a part that uses it: 150% + 50 + 50 points = 250% of its output (they add up, Nov 3).
        var core = garden.Core;
        garden.BuffForTest(core);
        Assert.Equal(Tuning.BuffBonus + 1f, core.BuffBonus, 3);
    }

    [Fact]
    public void APrunedBloomlingLeavesItsEvolutionForTheNext()
    {
        var (garden, stem, bloomling) = Make();
        garden.FillBloomling(bloomling, Choice);
        var kind = bloomling.Offers![0];
        garden.Choose(bloomling, kind);
        garden.FillBloomling(bloomling, 600);
        garden.Prune(bloomling);
        garden.ForgetPrune();
        Assert.Single(garden.Waiting);
        Assert.Equal(0, garden.BloomlingsUsed);
        var next = Add(garden, stem, NodeKind.Bloomling);
        Assert.Equal(kind, next.Evolution!.Kind);
        Assert.Equal(0, next.Power); // a new part starts empty
        Assert.Equal((float)Tuning.FirstBloom, next.Store);
        Assert.Equal(1, garden.BloomlingsUsed);
    }

    [Fact]
    public void BloomlingsAndEvolutionsSurviveASave()
    {
        var (garden, stem, bloomling) = Make();
        garden.EvolveNow(EvolutionKind.BigStem);
        garden.Capacity = garden.Capacity with { Bloomlings = 3 };
        garden.FillBloomling(bloomling, Choice);
        var offers = bloomling.Offers!.ToList();
        var other = Add(garden, garden.Core, NodeKind.Bloomling); // (the Big Stem took the stem's last link)
        garden.FillBloomling(other, Choice);
        garden.Choose(other, other.Offers![1]);
        garden.FillBloomling(other, 700);

        var json = JsonSerializer.Serialize(garden.ToSave(), Json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!, seed: 7);
        Assert.Equal(garden.Evolved.Count, loaded.Evolved.Count);
        var bloomlings = loaded.Nodes.Where(n => n.IsBloomling).ToList();
        Assert.Equal(offers, bloomlings[0].Offers);
        Assert.True(bloomlings[0].Choosing);
        Assert.Equal(other.Evolution!.Kind, bloomlings[1].Evolution!.Kind);
        Assert.Equal(700, bloomlings[1].Power);
        Assert.Equal(other.Store, bloomlings[1].Store);
        Assert.Same(loaded.Evolved[1], bloomlings[1].Evolution);
        Assert.Equal(garden.BloomlingsUsed, loaded.BloomlingsUsed);
        Assert.Equal(1, loaded.Blooms); // Big Stem (the other hasn't bloomed)
        Assert.Equal(garden.Evolved[1].ChosenAt, loaded.Evolved[1].ChosenAt);
        // Big Stem's boost is worked out again: a stem holds a third leaf.
        Assert.Equal(3, loaded.Nodes.First(n => n.Spec.Kind == NodeKind.Stem).MaxFruits);
    }

    // A save from before the Bloomling rename (Dec 15) says "Seedling" for the part, its checklist items, its playtest
    // log events and its first, and "Seedlings" for its slots and its watches: it loads as the Bloomling, and its
    // journal reads the new name.
    [Fact]
    public void ASaveFromBeforeTheRenameLoadsItsSeedlingsAsBloomlings()
    {
        var (garden, _, bloomling) = Make();
        garden.Capacity = garden.Capacity with { Bloomlings = 3 };
        garden.Grow(1); // (the checklist and the journal catch up)
        garden.FillBloomling(bloomling, Choice);
        garden.Choose(bloomling, bloomling.Offers![0]);
        garden.FillBloomling(bloomling, 700);

        var json = JsonSerializer.Serialize(garden.ToSave(), Json);
        Assert.Contains("First Bloomling emerged", json);
        // As the save was written before: the journal's line in lower case, every other "Bloomling" a "Seedling".
        var old = json.Replace("First Bloomling emerged", "First seedling emerged").Replace("Bloomling", "Seedling");
        Assert.DoesNotContain("Bloomling", old);
        Assert.Contains("\"Seedlings\":3", old);
        Assert.Contains("\"Kind\":\"Seedling\"", old);

        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(old, Json)!, seed: 7);
        Assert.Equal(3, loaded.Capacity.Bloomlings);
        var growing = Assert.Single(loaded.Nodes, n => n.IsBloomling);
        Assert.Equal(bloomling.Evolution!.Kind, growing.Evolution!.Kind);
        Assert.Equal(700, growing.Power);
        Assert.Equal(garden.BloomlingsUsed, loaded.BloomlingsUsed);
        // (Its checklist's items by their old names.)
        var checklist = JsonSerializer.Deserialize<ChecklistSave>(
            """{"Ticked":["CoreLink","Seedlings","Seedling"],"Acted":[],"Popups":["Evolution"]}""", Json)!;
        Assert.Equal([ChecklistItem.CoreLink, ChecklistItem.Bloomlings, ChecklistItem.Bloomling], checklist.Ticked);
        Assert.Contains("grew:Bloomling", loaded.Tracking.Firsts);
        Assert.Contains(loaded.Tracking.Journal, e => e.Text == "First Bloomling emerged");
        Assert.DoesNotContain(loaded.Tracking.Journal, e => e.Text.Contains("seedling", StringComparison.OrdinalIgnoreCase));
        Assert.True(loaded.Tracking.Bloomlings.ContainsKey(growing.Id));
        Assert.Contains(loaded.Tracking.Events, e => e.Kind == "Bloomling");
        // Saved again, it's written under the new names only.
        Assert.DoesNotContain("Seedling", JsonSerializer.Serialize(loaded.ToSave(), Json));
    }

    // Respec (Nov 3): a bloomed evolution taken back loses its effect and caps (the garden may stay over them), frees
    // its Bloomling slot, and lowers the next bloom's target; its flower stays.
    [Fact]
    public void ARespecTakesBackAnEvolutionAndFreesItsSlot()
    {
        var garden = Garden.New(Layout.Radial, 3);
        garden.PassiveGrowth = false;
        var before = garden.Capacity;
        double target = garden.NextTarget;
        var second = garden.EvolveNow(EvolutionKind.SecondPath)!;
        Assert.Equal(before.CoreLinks + 1, garden.Capacity.CoreLinks);
        int nodes = garden.Nodes.Count;
        int free = garden.FreeBloomlingSlots;

        Assert.True(garden.Respec(second));
        Assert.Equal(before.CoreLinks, garden.Capacity.CoreLinks);
        Assert.Equal(before.WildFlowers, garden.Capacity.WildFlowers);
        Assert.DoesNotContain(second, garden.Evolved);
        Assert.Equal(free + 1, garden.FreeBloomlingSlots);
        Assert.Equal(target, garden.NextTarget);
        Assert.Equal(nodes, garden.Nodes.Count); // its flower stays
        Assert.False(garden.Respec(second)); // once
    }

    [Fact]
    public void ARespecStepsLaterLevelsDown()
    {
        var garden = Garden.New(Layout.Radial, 3);
        var first = garden.EvolveNow(EvolutionKind.BuildYourCore)!;
        var second = garden.EvolveNow(EvolutionKind.BuildYourCore)!;
        Assert.Equal(2, second.Level);
        garden.Respec(first);
        Assert.Equal(1, second.Level);
        Assert.Equal(1, garden.Taken(EvolutionKind.BuildYourCore));
    }

    [Fact]
    public void ABloomlingDrainsTheGardenButItsMakersHoldOn()
    {
        // Jeremy, Nov 4: a Bloomling still drains the garden (the puzzle), but the core and generators hold on to their
        // power by their weight (see Garden.Feeds): the core feeds an empty Bloomling to its last (1 - 1.5 / 1.5 = 0%), a
        // generator an empty stem at 1 - 1.1 / 1.3, about 15%, so they keep making power and the garden recovers. Here
        // the Bloomling hangs off the core, which sends faster than it makes; the generator feeds the core through its stem.
        var garden = Garden.New(Layout.Radial, 3);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(10, 4, 2, Bloomlings: 1);
        var generator = Add(garden, Add(garden, garden.Core, NodeKind.Stem), NodeKind.Generator);
        var bloomling = Add(garden, garden.Core, NodeKind.Bloomling);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        garden.FillBloomling(bloomling, Choice);
        bloomling.Offers = [EvolutionKind.BuildYourCore];
        Assert.True(garden.Choose(bloomling, EvolutionKind.BuildYourCore));
        bloomling.Power = 0;
        float lowestCore = 1, lowestGenerator = 1;
        for (int t = 0; t < 1200; t++)
        {
            garden.Grow(1);
            (lowestCore, lowestGenerator) = (Math.Min(lowestCore, garden.Core.Fill), Math.Min(lowestGenerator, generator.Fill));
        }
        Assert.True(bloomling.Power > 0);
        static float HoldsAt(NodeKind kind, NodeKind feeding) =>
            1 - NodeSpecs.All[feeding].PowerWeight / NodeSpecs.All[kind].PowerWeight;
        Assert.True(lowestCore >= HoldsAt(NodeKind.Core, NodeKind.Bloomling) - 0.02f, $"core fell to {lowestCore:0%}");
        Assert.True(lowestGenerator >= HoldsAt(NodeKind.Generator, NodeKind.Stem) - 0.02f, $"generator fell to {lowestGenerator:0%}");
    }
}

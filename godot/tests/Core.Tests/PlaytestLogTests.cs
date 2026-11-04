using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceGarden.Core.Tests;

// The playtest log (Tracking, Playtest log; Jeremy, Nov 4): purchases, prunes, a seedling from emerging to bloom, the
// garden starving and recovering, the hourly snapshots, and all of it through a save.
public class PlaytestLogTests
{
    const double Hour = History.Hour;

    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // The widget's own save options (SaveFile.Options).
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    // core - stem - lab, and a stem with a grove, all full; nothing grows on its own.
    static (Garden Garden, PlantNode Stem, PlantNode Lab) Growing()
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(6, 1, 2, Seedlings: 1);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var lab = Add(garden, stem, NodeKind.Lab);
        Add(garden, Add(garden, garden.Core, NodeKind.Stem), NodeKind.Grove);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return (garden, stem, lab);
    }

    static List<string> Texts(Garden garden, string kind) =>
        garden.Tracking.Events.Where(e => e.Kind == kind).Select(e => e.Text).ToList();

    [Fact]
    public void EveryPurchaseIsLoggedWithItsCostAndTheBalanceLeft()
    {
        var (garden, _, _) = Growing();
        garden.Deliver(Tuning.StemCosts[0] + 50);
        Assert.True(garden.Buy(Track.Stems));
        Assert.Equal([$"Stem cap (Stems track, #1) for {Tuning.StemCosts[0]:#,0} genes, 50 left"], Texts(garden, "Purchase"));
        // (Not in the journal: it shows in the Almanac.)
        Assert.DoesNotContain(garden.Tracking.Journal, e => e.Kind == JournalKind.Purchase);
    }

    [Fact]
    public void ThePlayersBudsAreLoggedPlantedAndCancelled()
    {
        var (garden, stem, _) = Growing();
        Assert.True(garden.SproutFrom(stem, NodeKind.Generator));
        Assert.True(garden.CancelBud(stem));
        var log = Texts(garden, "Bud");
        Assert.Equal(2, log.Count);
        Assert.StartsWith("Planted a generator on a stem (depth 2)", log[0]);
        Assert.StartsWith("Cancelled ", log[1]);
    }

    [Fact]
    public void APruneNamesWhatWasCutAndAnUndoIsLogged()
    {
        var (garden, stem, lab) = Growing();
        Add(garden, lab, NodeKind.Research);
        garden.Prune(stem);
        garden.UndoPrune();
        Assert.Equal(["a stem, with a lab and 1 fruit", "Undone"], Texts(garden, "Prune"));
    }

    [Fact]
    public void ASeedlingIsFollowedFromEmergingToBloomAndItsFlowerKnownWhenPruned()
    {
        var (garden, stem, _) = Growing();
        var seedling = Add(garden, stem, NodeKind.Seedling);
        garden.Grow(10); // feeding it draws the garden down
        garden.FillSeedling(seedling, NodeSpecs.All[NodeKind.Seedling].PowerStore);
        Assert.True(garden.Choose(seedling, seedling.Offers![0]));
        garden.Grow(10);
        garden.FillSeedling(seedling, (float)Tuning.FirstBloom);
        Assert.Equal(1, garden.Blooms);
        var log = Texts(garden, "Seedling");
        Assert.StartsWith("Emerged at depth 2, 0 generators and 1 labs within 3 links; stored power ", log[0]);
        Assert.StartsWith("Offers: ", log[1]);
        Assert.StartsWith($"Chose {garden.Evolved[0].Name}", log[2]);
        Assert.Contains("bloomed into", log[3]);
        Assert.Contains("stored power fell to", log[3]);
        Assert.Contains("/s on average", log[3]);
        Assert.Contains("genes in the last hour", log[2]);

        var flower = garden.Nodes.Single(n => garden.Tracking.BloomedIds.Contains(n.Id));
        garden.Prune(flower);
        Assert.EndsWith("(bloomed)", Texts(garden, "Prune")[0].Split(',')[0]);
    }

    [Fact]
    public void StarvingRecoveringAndHourlySnapshotsAreLoggedAndSaved()
    {
        var (garden, _, lab) = Growing();
        garden.Grow(2 * Hour + 60);
        Assert.Equal(2, garden.Tracking.Snapshots.Count);
        Assert.Equal(1, garden.Tracking.Snapshots[0].Labs);
        Assert.Empty(Texts(garden, "Starving"));

        lab.Power = 0;
        garden.Grow(1);
        Assert.Single(Texts(garden, "Starving"));
        lab.Power = lab.Store;
        garden.Grow(1);
        Assert.Single(Texts(garden, "Recovered"));

        var json = JsonSerializer.Serialize(garden.ToSave(), Json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!, seed: 7);
        Assert.Equal(garden.Tracking.Events, loaded.Tracking.Events);
        Assert.Equal(garden.Tracking.Snapshots, loaded.Tracking.Snapshots);
        Assert.Contains("lab_fill", loaded.Tracking.SnapshotsCsv());
    }
}

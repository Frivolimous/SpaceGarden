using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7a, the crawlers' groundwork (DESIGN.md, Crawlers > Homes): the fruit renames (the grove's berry is Watts, wood
// is the Berries), the Home flower kind, the core track's Home Node that unlocks it, and their saves.
public class HomeTests
{
    static readonly JsonSerializerOptions Json = SaveJson.Options;

    static PlantNode Add(Garden garden, PlantNode parent, NodeKind kind) =>
        (NodeSpecs.All[kind].IsFruit ? garden.GrowFruit(parent) : garden.GrowBranch(parent, kind))
            ?? throw new InvalidOperationException($"no room for a {kind} on {parent.Spec.Kind}");

    // core - stem, nothing growing alone; the Home Node bought or not.
    static (Garden Garden, PlantNode Stem) Make(bool unlocked, Capacity? capacity = null)
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.PassiveGrowth = false;
        garden.Capacity = capacity ?? new Capacity(4, 1, 1);
        if (unlocked) garden.CoreBought = Tuning.HomeStep + 1;
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        return (garden, stem);
    }

    // ==== RENAMES ==== \\

    [Fact]
    public void TheGrovesFruitIsWattsAndWoodIsTheBerries()
    {
        Assert.Equal(NodeKind.Watts, NodeSpecs.All[NodeKind.Grove].Fruit);
        Assert.Equal(NodeKind.Watts, NodeSpecs.All[NodeKind.TwinStar].Fruit);
        Assert.Equal(NodeKind.Watts, NodeSpecs.All[NodeKind.SeedPod].Fruit);
        Assert.Equal(NodeKind.Berries, NodeSpecs.All[NodeKind.Orchard].Fruit);
        Assert.Equal("Watts", NodeSpecs.All[NodeKind.Watts].Name);
        Assert.Equal("Berry", NodeSpecs.All[NodeKind.Berries].Name);
        Assert.Equal(0xE07000u, NodeSpecs.All[NodeKind.Berries].Rgb); // orange
        Assert.Equal(0.1f, NodeSpecs.All[NodeKind.Berries].FlowerBonus); // wood's tenth, kept
        Assert.False(Enum.TryParse<NodeKind>("Wood", out _));
        Assert.False(Enum.TryParse<NodeKind>("Berry", out _));
        // No description names wood any more (the fruit lines themselves: StatsTests).
        Assert.All(NodeSpecs.All.Values, spec => Assert.DoesNotContain("Wood", spec.Description));
    }

    // The Almanac's shared card names every fruit that adds a tenth (Almanac.cs: the specs with FruitText, by name).
    [Fact]
    public void TheSharedFruitCardNamesTheRenamedFruit()
    {
        var same = NodeSpecs.All.Values.Where(s => s.Description == NodeBase.FruitText).OrderBy(s => s.Name).Select(s => s.Name);
        Assert.Equal("Berry, Burr, Note, Watts", string.Join(", ", same));
        Assert.Contains("Berries", NodeBase.FruitText);
    }

    // ==== THE HOME ==== \\

    [Fact]
    public void AHomeIsABlueCircleWithOneLinkAndThreeBerries()
    {
        var home = NodeSpecs.All[NodeKind.Home];
        Assert.Equal(Shape.Circle, home.Shape);
        Assert.Equal(0x0093FCu, home.Rgb); // the old game's blue: the Creatures role
        Assert.Equal(1, home.MaxLinks);
        Assert.Equal(NodeKind.Berries, home.Fruit);
        Assert.Equal(3, home.MaxFruits);
        Assert.True(home.PowerPerSecond < 0); // it has upkeep
        Assert.False(home.IsWild);
        Assert.Equal(CodexSection.Flowers, NodeSpecs.SectionOf(home));
        Assert.Equal([NodeKind.Shrine, NodeKind.WildHome], NodeSpecs.Wild.Where(s => s.Wild!.Base == NodeKind.Home).Select(s => s.Kind)); // its wild kinds (7g)
    }

    [Fact]
    public void AHomeBearsBerriesAndAnOrchardToo()
    {
        var (garden, stem) = Make(unlocked: true, new Capacity(4, 1, 1, WildFlowers: 1));
        var home = Add(garden, stem, NodeKind.Home);
        for (int i = 0; i < 3; i++) Assert.Equal(NodeKind.Berries, Add(garden, home, NodeKind.Berries).Spec.Kind);
        Assert.Null(garden.GrowFruit(home)); // 3 at most

        var orchard = Add(garden, stem, NodeKind.Orchard);
        foreach (var n in garden.Nodes) n.Power = n.Store;
        float bare = Garden.BlobsPerHour(orchard);
        Assert.Equal(NodeKind.Berries, Add(garden, orchard, NodeKind.Berries).Spec.Kind);
        Assert.Equal(bare * 1.1f, Garden.BlobsPerHour(orchard), 0.01f); // still a tenth more growth
    }

    [Fact]
    public void HomesHaveNoCapOfTheirOwn()
    {
        var (garden, stem) = Make(unlocked: true, new Capacity(2, 0, 1));
        var stem2 = Add(garden, stem, NodeKind.Stem);
        Add(garden, stem, NodeKind.Home);
        Add(garden, stem2, NodeKind.Home);
        Add(garden, stem2, NodeKind.Home);
        Assert.Equal(3, garden.Nodes.Count(n => n.Spec.Kind == NodeKind.Home));
    }

    // A planted Home forms as a Home, or since 7g as one of its own wild kinds (a Shrine, a Wild Home), never another
    // kind's wildflower; with no wild slot free, always a Home.
    [Fact]
    public void APlantedHomeGrowsWildOnlyIntoItsOwnKinds()
    {
        var (garden, stem) = Make(unlocked: true, new Capacity(4, 1, 1, WildFlowers: 5));
        for (int i = 0; i < 300; i++)
        {
            Assert.True(garden.SproutFrom(stem, NodeKind.Home));
            Assert.True(NodeSpecs.All[stem.Forming!.Value].IsHome);
            Assert.True(garden.CancelBud(stem));
        }
        var (none, on) = Make(unlocked: true, new Capacity(4, 1, 1, WildFlowers: 0));
        for (int i = 0; i < 100; i++)
        {
            Assert.True(none.SproutFrom(on, NodeKind.Home));
            Assert.Equal(NodeKind.Home, on.Forming);
            Assert.True(none.CancelBud(on));
        }
    }

    // ==== THE HOME NODE ==== \\

    [Fact]
    public void TheHomeNodeComesRightAfterThe250000WildflowerSlot()
    {
        Assert.Equal((UpgradeKind.WildFlower, 250_000.0), Tuning.CoreCosts[Tuning.HomeStep - 1]);
        Assert.Equal(UpgradeKind.Home, Tuning.CoreCosts[Tuning.HomeStep].Kind);
        Assert.Single(Tuning.CoreCosts, c => c.Kind == UpgradeKind.Home);
        var upgrade = new Upgrade(Track.Core, UpgradeKind.Home, Tuning.CoreCosts[Tuning.HomeStep].Cost);
        Assert.Equal("Home Node", upgrade.Name);
        Assert.Contains("Homes", upgrade.Does);
    }

    [Fact]
    public void NoHomeGrowsUntilTheHomeNodeIsBought()
    {
        var (garden, stem) = Make(unlocked: false);
        Assert.False(garden.HomeUnlocked);
        Assert.False(garden.CanSproutFrom(stem, NodeKind.Home));
        Assert.False(garden.SproutFrom(stem, NodeKind.Home));

        garden.CoreBought = Tuning.HomeStep;
        Assert.Equal(UpgradeKind.Home, garden.Next(Track.Core)!.Kind);
        garden.Deliver(garden.Next(Track.Core)!.Cost);
        var capacity = garden.Capacity;
        Assert.True(garden.Buy(Track.Core));
        Assert.True(garden.HomeUnlocked);
        Assert.Equal(capacity, garden.Capacity); // no cap rises
        Assert.True(garden.CanSproutFrom(stem, NodeKind.Home));
        Assert.Contains(garden.Tracking.Journal, e => e.Kind == JournalKind.Purchase && e.Text == "Home Node bought");
        Assert.Equal(UpgradeKind.Bloomling, garden.Next(Track.Core)!.Kind); // the track carries on
    }

    // ==== SAVES ==== \\

    static Garden RoundTrip(Garden garden, Func<string, string>? edit = null)
    {
        var json = JsonSerializer.Serialize(garden.ToSave(), Json);
        if (edit != null) json = edit(json);
        return Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!, seed: 7);
    }

    static List<NodeKind> Kinds(Garden garden) => garden.Nodes.Select(n => n.Spec.Kind).ToList();

    [Fact]
    public void HomesAndTheirBerriesSurviveTheSave()
    {
        var (garden, stem) = Make(unlocked: true);
        var home = Add(garden, stem, NodeKind.Home);
        Add(garden, home, NodeKind.Berries);
        var grove = Add(garden, stem, NodeKind.Grove);
        Add(garden, grove, NodeKind.Watts);
        var loaded = RoundTrip(garden);
        Assert.Equal(Kinds(garden), Kinds(loaded));
        Assert.True(loaded.HomeUnlocked);
        Assert.Equal(garden.CoreBought, loaded.CoreBought);
    }

    // A save from before 7a names Watts "Berry" and the Berries "Wood", and has no HomeStep: it loads as the new kinds.
    [Fact]
    public void ASaveFromBeforeTheRenamesLoads()
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(4, 1, 1, WildFlowers: 1);
        var stem = Add(garden, garden.Core, NodeKind.Stem);
        var grove = Add(garden, stem, NodeKind.Grove);
        Add(garden, grove, NodeKind.Watts);
        var orchard = Add(garden, stem, NodeKind.Orchard);
        Add(garden, orchard, NodeKind.Berries);
        var loaded = RoundTrip(garden, json =>
        {
            Assert.Contains("\"Watts\"", json);
            Assert.Contains("\"Berries\"", json);
            var old = json.Replace("\"Berries\"", "\"Wood\"").Replace("\"Watts\"", "\"Berry\"").Replace(",\"HomeStep\":true", "");
            Assert.DoesNotContain("HomeStep", old);
            return old;
        });
        Assert.Equal(Kinds(garden), Kinds(loaded));
        Assert.False(loaded.HomeUnlocked);
    }

    // An old save's core count is on the track without the Home Node: one short of it reads the same, and the Home is
    // its next upgrade; one past it moves up one (its next upgrade the one it was), the Home coming with it.
    [Theory]
    [InlineData(5, 5, false)]
    [InlineData(11, 11, false)] // exactly at it: the Home Node is next
    [InlineData(13, 14, true)]
    public void AnOldSavesCoreTrackCarriesOnWhereItWas(int oldCore, int nowCore, bool unlocked)
    {
        Assert.Equal(11, Tuning.HomeStep); // (the cases are worked out for it)
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.CoreBought = oldCore;
        var save = garden.ToSave() with { Research = new ResearchSave(0, 0, oldCore) };
        var json = JsonSerializer.Serialize(save, Json).Replace(",\"HomeStep\":false", "");
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, Json)!, seed: 7);
        Assert.Equal(nowCore, loaded.CoreBought);
        Assert.Equal(unlocked, loaded.HomeUnlocked);
        if (oldCore == 11) Assert.Equal(UpgradeKind.Home, loaded.Next(Track.Core)!.Kind);
        if (oldCore == 13) Assert.Equal(Tuning.CoreCosts[14], (loaded.Next(Track.Core)!.Kind, loaded.Next(Track.Core)!.Cost));
    }
}

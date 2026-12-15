namespace SpaceGarden.Core;

// The basic kinds, then the wild flowers (DESIGN.md, Wild flowers), in the table's order.
public enum NodeKind
{
    Core, Stem, Leaf, Generator, Burr, Lab, Research, Grove, Watts,
    Amplifier, Resistor, Tendril, BigStem, Pulsar, TwinStar, Ember, Orchard, SeedPod, WildLab, Lichen,
    Buffer, CometBloom, Moonflower, NebulaBloom,
    Berries, Glow, // more fruit: Berries (once wood, Dec 4; the Orchard's and the Home's), and the wild flowers' glow
    Bloomling, // planted by hand, it blooms into its evolution's wild flower (step 5c)
    Hub, // planted by hand once bought, one at a time: catches genes for points of its own (see Hubs.cs)
    Home, // step 7a: a basic flower once the core track's Home Node is bought; it bears Berries, the crawlers' food
    Shrine, WildHome, // the 7g design (Jeremy, Dec 10): the Home's wild kinds, after it so older saves keep their numbers
}

// The basic shapes, then the wild flowers' more complex ones, each radially symmetric (drawn from one atlas: see
// GardenView's Textures.Atlas).
public enum Shape
{
    Circle, Triangle, Square, Pentagon, Hexagon,
    Plus, Minus, Trefoil, Quatrefoil, Star5, Star10, Flame, Star8, Oval, Star6, Lobes6, Burst8, Gear, Rose, Swirl,
    Sprout, // the Bloomling's (step 5c)
    Wheel, // the Hub's
    Sparkle, Cluster, // the Shrine's and the Wild Home's (7g)
    Bishop, Rook, // the Shaman's and the Elite's bodies (playtest 3, Dec 15)
}

// What blobs a flower sends: growth blobs (groves), gene blobs (labs), buff blobs (a Buffer, a glow fruit), or gene
// and growth blobs mixed (a Comet Bloom's burst).
public enum BlobKind { None, Growth, Genes, Buff, All }

// The Almanac Codex's sections, in the page's order (see NodeSpecs.SectionOf).
public enum CodexSection { Structure, Flowers, Wildflowers, Fruit }

// When a wild flower kind can start to grow wild: from the first wild flower slot, or once its evolution is taken.
// (Evolution: once its evolution blooms. Unused since Nov 3, every kind is Start; kept for a later kind.)
public enum WildUnlock { Start, Evolution }

// What makes a kind a wild flower (DESIGN.md, Wild flowers): the basic kind whose bud it can replace (null: passive
// only, any passive bud), when it unlocks, its quirk (the line on its card saying what it trades), and whether it takes
// its base kind's slot as well as a wild flower slot (BaseSlot: the stem and generator kinds, but the Amplifier and
// the Resistor; groves and labs are uncapped).
public sealed record WildSpec(NodeKind? Base, WildUnlock Unlock, string Quirk, bool BaseSlot = false)
{
    public bool PassiveOnly => Base == null;
}

// One kind of plant part, all its numbers in one place, as the TS game's Nodes config. MaxLinks counts the link to
// the parent too (as in the TS game), so a stem with 3 has two branches; fruits have none and hang from their parent
// outside that count. Name heads the part's card (DESIGN.md, Information display); Description, a line on what it
// does, is off the card since step 3d and kept for the Almanac's Codex.
public sealed record NodeSpec(NodeKind Kind)
{
    public required string Name { get; init; }
    public required string Description { get; init; }

    // Physics and looks.
    public required float Radius { get; init; }
    public required float Mass { get; init; }
    public required float Force { get; init; }
    public required int MaxLinks { get; init; }
    public required Shape Shape { get; init; }
    public required uint Rgb { get; init; }
    public NodeKind? Fruit { get; init; }
    public int MaxFruits { get; init; }
    // Its links (to its parent and its branches) are this many times the usual length, and pull this hard when
    // stretched (1: as usual).
    public float LinkScale { get; init; } = 1;
    public float Spring { get; init; } = 1;

    // Set on a wild flower (null on the basic kinds).
    public WildSpec? Wild { get; init; }
    public bool IsWild => Wild != null;
    // Its name in a sentence: lower case ("a lab"), but a wild flower's, the Hub's and the Bloomling's as they are.
    public string ProseName => IsWild || Kind is NodeKind.Hub or NodeKind.Bloomling ? Name : Name.ToLowerInvariant();
    // A Home or one of its wild kinds (the Shrine, the Wild Home: 7g): each counts as a Home for crawlers being born.
    public bool IsHome => Kind == NodeKind.Home || Wild?.Base == NodeKind.Home;

    // Power (DESIGN.md, Economy), as the original's powerMax, powerGen, powerWeight and powerClump: how much it holds;
    // what it makes (above 0) or costs (below 0) a second when full; how much emptier than it is it counts as when
    // its neighbours choose where to send power; and how fast it can send power on (a second: each economy step it
    // sends that times the step's length, see Garden.Clump). Fruit holds power but costs and sends none.
    public float PowerStore { get; init; }
    public float PowerPerSecond { get; init; }
    public float PowerWeight { get; init; } = 1;
    public float PowerTransferPerSecond { get; init; }
    // How fast it can feed its fruit (the original's fruitClump; see Garden.FruitToFeed).
    public float PowerToFruitPerSecond { get; init; }

    // Blobs it makes an hour when full, and which: growth blobs from a grove, gene blobs from a lab. They leave once
    // BlobBurst have built up (1: each as it's made).
    public float BlobsPerHour { get; init; }
    public BlobKind Sends { get; init; }
    public int BlobBurst { get; init; } = 1;

    // A fruit's effect on the part it hangs from (its flower): its full upkeep is multiplied by 1 plus the sum of
    // its fruits' FlowerPowerFactor (a leaf's -0.25: one leaf, three quarters; two, half), and its output (power, or
    // blobs) by 1 plus the sum of their FlowerBonus, times the flower's FruitBonusScale.
    public float FlowerPowerFactor { get; init; }
    public float FlowerBonus { get; init; }
    public float FruitBonusScale { get; init; } = 1;

    // Wild flowers' quirks (see Garden, Wild flowers). BurstShare: it sends nothing until it holds BurstFill of its
    // store (making power until then, past full), then that share of its power at once (0: clumps as usual). LifeSeconds: it ends itself after so long (0: never); if Dims, the power
    // it can hold falls with it to nothing (its store, and so its look and rate, stay: see Garden.PowerCap). DoublesBlobs: a blob passing through may become two
    // (AmplifyChance, once a blob); BlocksBlobs: no blob steps onto it. EmergeBurst: blobs it sends at once as it
    // appears. WildBoost: buds near it are this much likelier to grow wild, and wild flowers near it Moonlit.
    public float BurstShare { get; init; }
    // Whether a buff blob passing it buffs it (Jeremy, Nov 3: only the parts that make power or blobs use a buff: the
    // core, generators, labs and groves, and their wild kinds, which take it from their base's spec). Others let it
    // pass untouched.
    public bool TakesBuffs { get; init; }
    // A blob it sends is worth this many basic ones (a growth blob's BlobGrowth, a gene blob's BlobGenes): an
    // Orchard's 0.2 growth, a Wild Lab's 2 genes (Jeremy, Nov 3).
    public float BlobValue { get; init; } = 1;
    // How many times a step it sends power, a share of its clump each, picking where afresh each time (a Tendril's 2:
    // a steadier flow).
    public int TransferSplits { get; init; } = 1;
    // A wild flower active for this long after it appears (a Comet Bloom), then dormant, fading out over the rest of its
    // life (0: none).
    public float ActiveSeconds { get; init; }
    // A kind that no longer grows (the Nebula Bloom, Nov 3); one already in a garden keeps working.
    public bool Retired { get; init; }
    public float BurstFill { get; init; } = 1;
    public float LifeSeconds { get; init; }
    public bool Dims { get; init; }
    public bool DoublesBlobs { get; init; }
    public bool BlocksBlobs { get; init; }
    public int EmergeBurst { get; init; }
    public float WildBoost { get; init; }
    // BloomlingBoost: power reaching a Bloomling within Tuning.NebulaReach links of it counts this many times (a Nebula
    // Bloom's; not stacking).
    public float BloomlingBoost { get; init; }

    public bool IsFruit => MaxLinks == 0;
    public float InverseMass => 1 / Mass;
}

// The values the kinds share, as the original's NodeBase: its per-tick numbers times 60, to make them per second.
public static class NodeBase
{
    public const float PowerStore = 200f;
    public const float FruitStore = 100f;
    public const float PowerDrain = -4f;
    public const float StemDrain = -3f;
    public const float CoreGen = 24f;
    public const float SmallGen = 12f;
    public const float PowerTransfer = 30f;
    public const float PowerTransferSub = 15f;
    public const float PowerToFruit = 15f;

    // The Codex's one card for the fruits that all add a tenth to their flower's output (burr, note, Watts, Berries):
    // each of their specs carries it (Jeremy, Dec 2).
    public const string FruitText =
        "Fruit grow only from growth motes, produced by Groves. Each adds 10% to the flower's output (power, genes or growth). Berries are also food for crawlers.";
}

// Ported from the TS game's data/NodeData.ts and data/Colors.ts (radius, mass, force, links, shape, colour) and its
// Nodes config (power). The core's links are the garden's Capacity.CoreLinks (1 at the start, raised by upgrades), not
// its spec's. The grove is the TS game's Fruit Grove (an orange square); its fruit, the TS "gen", is Watts here (a berry until Dec 4).
// Every kind has a name and description (StatsTests checks).
public static class NodeSpecs
{
    public static readonly IReadOnlyDictionary<NodeKind, NodeSpec> All = Build();

    // The wild flower kinds that can grow, in the table's order (not the retired Nebula Bloom).
    public static readonly IReadOnlyList<NodeSpec> Wild = All.Values.Where(s => s.IsWild && !s.Retired).OrderBy(s => s.Kind).ToList();

    // Where the Almanac's Codex lists a kind (Jeremy, Dec 1): the plant's frame (the core, stems, Bloomlings and the Hub),
    // the basic flowers (groves, labs, generators, Homes), the wildflowers, then fruit.
    public static CodexSection SectionOf(NodeSpec spec) =>
        spec.IsFruit ? CodexSection.Fruit
        : spec.IsWild ? CodexSection.Wildflowers
        : spec.Kind is NodeKind.Grove or NodeKind.Lab or NodeKind.Generator or NodeKind.Home ? CodexSection.Flowers
        : CodexSection.Structure;

    static Dictionary<NodeKind, NodeSpec> Build()
    {
        var all = new Dictionary<NodeKind, NodeSpec>
        {
            [NodeKind.Core] = new(NodeKind.Core)
            {
                Name = "Core", Description = "The heart of the garden. Generates power and sends it along its links, absorbs gene motes to be spent in Expansions.",
                Radius = 30, Mass = 30, Force = 30, MaxLinks = Tuning.StartCoreLinks, Shape = Shape.Circle, Rgb = 0xE5E570,
                PowerStore = NodeBase.PowerStore * 4, PowerPerSecond = NodeBase.CoreGen, PowerWeight = 1.5f,
                PowerTransferPerSecond = NodeBase.CoreGen * 1.8f, TakesBuffs = true,
            },
            [NodeKind.Stem] = new(NodeKind.Stem)
            {
                Name = "Stem", Description = "Gives the plant more room to grow by allowing 2 links for new parts. Carries power and motes between parts.\nFruit: 2 Leaves, that reduce its power drain.",
                Radius = 10, Mass = 1, Force = 1, MaxLinks = 3, Shape = Shape.Circle, Rgb = 0x07E000,
                Fruit = NodeKind.Leaf, MaxFruits = 2, PowerToFruitPerSecond = NodeBase.PowerToFruit,
                PowerStore = NodeBase.PowerStore * 3/4, PowerPerSecond = NodeBase.StemDrain, PowerWeight = 1.1f,
                PowerTransferPerSecond = NodeBase.PowerTransfer,
            },
            [NodeKind.Generator] = new(NodeKind.Generator)
            {
                Name = "Generator", Description = "Generates power to keep other flowers healthy. Place it close to withering parts to maintain them.\nFruit: 2 Burrs, that increase its power generation.",
                Radius = 15, Mass = 3, Force = 3, MaxLinks = 1, Shape = Shape.Pentagon, Rgb = 0xE5E570,
                Fruit = NodeKind.Burr, MaxFruits = 2, PowerToFruitPerSecond = NodeBase.PowerToFruit,
                PowerStore = NodeBase.PowerStore, PowerPerSecond = NodeBase.SmallGen, PowerWeight = 1.3f, // (Jeremy, Nov 4: was 1)
                PowerTransferPerSecond = NodeBase.SmallGen * 2.15f, TakesBuffs = true,
            },
            [NodeKind.Lab] = new(NodeKind.Lab)
            {
                Name = "Lab", Description = "Makes gene motes that wander your garden. Motes that make it to your core help you unlock the next expansion.\nFruit: 3 Notes, that increase gene generation.",
                Radius = 15, Mass = 2, Force = 1.5f, MaxLinks = 1, Shape = Shape.Hexagon, Rgb = 0x9370E0,
                Fruit = NodeKind.Research, MaxFruits = 3, PowerToFruitPerSecond = NodeBase.PowerToFruit,
                PowerStore = NodeBase.PowerStore, PowerPerSecond = NodeBase.PowerDrain * 1.5f,
                PowerTransferPerSecond = NodeBase.PowerTransferSub,
                BlobsPerHour = 720, Sends = BlobKind.Genes, TakesBuffs = true, // one every 5 s
            },
            [NodeKind.Grove] = new(NodeKind.Grove)
            {
                Name = "Grove", Description = "Sends growth motes that help your garden grow. Growth motes can do 3 things: start the formation of new buds, speed up growing buds or grow fruit on stems and flowers.\nFruit: 3 Watts, that increase growth generation.",
                Radius = 15, Mass = 2, Force = 1.5f, MaxLinks = 1, Shape = Shape.Square, Rgb = 0xE07000,
                Fruit = NodeKind.Watts, MaxFruits = 3, PowerToFruitPerSecond = NodeBase.PowerToFruit,
                PowerStore = NodeBase.PowerStore, PowerPerSecond = NodeBase.PowerDrain,
                PowerTransferPerSecond = NodeBase.PowerTransferSub,
                BlobsPerHour = 1200, Sends = BlobKind.Growth, TakesBuffs = true, // one every 3 s
            },
            [NodeKind.Leaf] = new(NodeKind.Leaf)
            {
                Name = "Leaf", Description = "Cuts its stem's drain by a quarter.",
                Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Triangle, Rgb = 0x03AA03,
                PowerStore = NodeBase.FruitStore, FlowerPowerFactor = -0.25f,
            },
            [NodeKind.Burr] = new(NodeKind.Burr)
            {
                Name = "Burr", Description = NodeBase.FruitText,
                Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Triangle, Rgb = 0xE02323,
                PowerStore = NodeBase.FruitStore, FlowerBonus = 0.1f,
            },
            [NodeKind.Research] = new(NodeKind.Research)
            {
                Name = "Note", Description = NodeBase.FruitText,
                Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Pentagon, Rgb = 0x9370E0,
                PowerStore = NodeBase.FruitStore, FlowerBonus = 0.1f,
            },
            [NodeKind.Watts] = new(NodeKind.Watts)
            {
                Name = "Watts", Description = NodeBase.FruitText,
                Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Circle, Rgb = 0xE5E570, // (the generator's yellow: Jeremy, playtest 3, Dec 12; was 0xF0A040)
                PowerStore = NodeBase.FruitStore, FlowerBonus = 0.1f,
            },
            // Berries (DESIGN.md, Crawlers: the old wood, Dec 4), the crawlers' food: the old game's food fruit, an orange
            // pentagon. They keep wood's tenth to their flower's main effect (an Orchard's growth; a Home has none).
            [NodeKind.Berries] = new(NodeKind.Berries)
            {
                Name = "Berry", Description = NodeBase.FruitText,
                Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Pentagon, Rgb = 0xE07000,
                PowerStore = NodeBase.FruitStore, FlowerBonus = 0.1f,
            },
            // The Home (DESIGN.md, Crawlers > Homes; the old game's home, data/NodeData.ts): a blue circle with 1 link and
            // 3 Berries, planted from a bud button like a grove or lab once the core track's Home Node is bought. No cap
            // of its own, only the node budget. Since the 7g design (Dec 10) a planted Home bud may grow wild, into a Shrine
            // or a Wild Home (see WildFlowers), and it has a Hub path. Upkeep: Tuning.HomeUpkeep, 10 (Jeremy, Dec 10; the
            // 7a draft was the grove's 4), which its Hub path brings down.
            [NodeKind.Home] = new(NodeKind.Home)
            {
                Name = "Home", Description = "Where crawlers live: one is born as it grows, while crawlers are fewer than Homes. Grows Berries, the food that crawlers eat.\nFruit: 3 Berries, that feed crawlers.",
                Radius = 15, Mass = 2, Force = 1.5f, MaxLinks = 1, Shape = Shape.Circle, Rgb = 0x0093FC,
                Fruit = NodeKind.Berries, MaxFruits = 3, PowerToFruitPerSecond = NodeBase.PowerToFruit,
                PowerStore = NodeBase.PowerStore, PowerPerSecond = -Tuning.HomeUpkeep,
                PowerTransferPerSecond = NodeBase.PowerTransferSub,
            },
        };
        foreach (var spec in WildFlowers.All(all)) all[spec.Kind] = spec;
        // A Bloomling (DESIGN.md, Bloomlings and evolutions): a small flower at the end of a branch, planted by hand, that
        // only takes power in (no upkeep, and no transfer to send any on), heavy so its neighbours favour it. Its store
        // is the choice's; once an evolution is chosen, the evolution's target (see PlantNode.Store).
        all[NodeKind.Bloomling] = new(NodeKind.Bloomling)
        {
            Name = "Bloomling", Description = "Must be manually planted. Choose an evolution then, when its power reaches maximum, it activates the evolution and transforms into a wildflower.",
            Radius = 11, Mass = 1.5f, Force = 1.5f, MaxLinks = 1, Shape = Shape.Sprout, Rgb = 0xB4F08C,
            PowerStore = NodeBase.PowerStore, PowerPerSecond = 0, PowerWeight = 1.5f, // (weight: Jeremy, Dec 1, kept after play; 1.2 from Nov 4)
            PowerTransferPerSecond = 0,
        };
        // The Hub (DESIGN.md, The Hub): a stem in its own shade of green, taking no stem slot, that catches gene blobs as
        // the core does, into a pool of its own. Its upkeep rises with every level bought on it (see Garden.UpdateBoosts).
        all[NodeKind.Hub] = new(NodeKind.Hub)
        {
            Name = "Hub", Description = "Must be manually planted. Absorbs gene motes, like the core, to earn Hub points. Each boost increases the Hub's drain.",
            Radius = 25, Mass = 20, Force = 20, MaxLinks = 3, Shape = Shape.Wheel, Rgb = 0x2ED89A,
            PowerStore = NodeBase.PowerStore * 10f, PowerPerSecond = -Tuning.HubUpkeep, PowerWeight = 1.1f,
            PowerTransferPerSecond = Tuning.HubTransfer,
        };
        return all;
    }
}

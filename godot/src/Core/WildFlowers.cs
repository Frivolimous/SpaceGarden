namespace SpaceGarden.Core;

// The wild flowers (DESIGN.md, Wild flowers): a new bud, planted or passive, may grow into one of these instead of
// its basic kind. Each is its base kind's spec with its own name, look, fruit and quirk; the passive-only kinds have no
// base and are white (so are the Amplifier and the Resistor). A stem or generator kind (but the Amplifier and the Resistor) takes its base kind's slot as
// well as a wild flower slot. Description is the table's Effect, the Codex's line alone; WildSpec.Quirk is the card's alone (Jeremy, Nov 4: each worded for its place). Their
// numbers are Jeremy's table of Nov 3, here; their quirks' are in Tuning (Wild flowers). Their fruit: every fruit adds a
// tenth to its flower's main effect (the Orchard's Berries too, which crawlers will eat: see NodeSpecs), but leaves (a
// quarter off its upkeep) and glow, a white fruit that sends buff blobs, one a minute.
static class WildFlowers
{
    public static IEnumerable<NodeSpec> All(IReadOnlyDictionary<NodeKind, NodeSpec> basic)
    {
        var stem = basic[NodeKind.Stem];
        var generator = basic[NodeKind.Generator];
        var grove = basic[NodeKind.Grove];
        var lab = basic[NodeKind.Lab];

        yield return new NodeSpec(NodeKind.Glow)
        {
            Name = "Glow", Description = "Sends 1 buff mote every 60s up to 6 links away, increasing flower output for 30s.",
            Radius = 5, Mass = 0.5f, Force = 0.2f, MaxLinks = 0, Shape = Shape.Burst8, Rgb = 0xF6F6F0,
            PowerStore = NodeBase.FruitStore, Sends = BlobKind.Buff, BlobsPerHour = Tuning.GlowBlobs,
        };

        // The passive-only kinds are small flowers of their own, at the end of a branch, with glow fruit.
        var passive = new NodeSpec(NodeKind.Buffer)
        {
            Name = "", Description = "",
            Radius = 13, Mass = 2, Force = 1.5f, MaxLinks = 1, Shape = Shape.Circle, Rgb = 0xF0F0F0,
            Fruit = NodeKind.Glow, PowerToFruitPerSecond = NodeBase.PowerToFruit,
            PowerStore = 150, PowerPerSecond = -6, PowerTransferPerSecond = 15,
        };

        NodeSpec Wild(NodeSpec basis, NodeKind kind, string name, Shape shape, uint rgb, WildUnlock unlock, string effect,
            string quirk)
        {
            bool passiveOnly = ReferenceEquals(basis, passive);
            bool capped = basis.Kind is NodeKind.Stem or NodeKind.Generator;
            return basis with
            {
                Kind = kind, Name = name, Description = effect, Shape = shape, Rgb = rgb,
                Wild = new WildSpec(passiveOnly ? null : basis.Kind, unlock, quirk, BaseSlot: capped && !passiveOnly),
            };
        }

        // Every kind can grow wild from the first wild flower slot (Jeremy, Nov 3: unlocking the Big Stem, Pulsar and
        // Twin Star by evolution was anticlimactic; the core track only adds slots). Each kind's store, power made (+)
        // or upkeep (-), power weight, transfer, links and fruit are Jeremy's table of Nov 3.

        // The stem kinds. The Amplifier and the Resistor take only a wild flower slot, and are white, the specialists'
        // hue (Jeremy, Oct 30).
        var amplifier = Wild(stem, NodeKind.Amplifier, "Amplifier", Shape.Plus, 0xF2F2F2, WildUnlock.Start,
            "Gene and growth motes passing through have a 25% chance to double in value. Buff motes travel 3 links further.\nFruit: 1 Glow", "Chance to double motes.");
        yield return amplifier with
        {
            Radius = 11, MaxLinks = 2, Fruit = NodeKind.Glow, MaxFruits = 1, DoublesBlobs = true,
            PowerStore = 150, PowerPerSecond = -12, PowerWeight = 1.1f, PowerTransferPerSecond = 20,
            Wild = amplifier.Wild! with { BaseSlot = false },
        };
        var resistor = Wild(stem, NodeKind.Resistor, "Resistor", Shape.Minus, 0xF2F2F2, WildUnlock.Start,
            "Motes cannot pass through from either side.\nFruit: 1 Glow", "Motes can't go through.");
        yield return resistor with
        {
            Radius = 7, MaxLinks = 2, Fruit = NodeKind.Glow, MaxFruits = 1, BlocksBlobs = true,
            PowerStore = 150, PowerPerSecond = -6, PowerWeight = 1.1f, PowerTransferPerSecond = 10,
            Wild = resistor.Wild! with { BaseSlot = false },
        };
        yield return Wild(stem, NodeKind.Tendril, "Tendril", Shape.Trefoil, 0x78E010, WildUnlock.Start,
            "A stem with high max power and fast, steady power transfer.\nFruit: 3 Leaves\nTakes a wildflower and stem slot.", "Fast, steady transfer.") with
        {
            Radius = 8, LinkScale = Tuning.TendrilLink, MaxFruits = 3,
            PowerStore = 300, PowerPerSecond = -6, PowerWeight = 1.1f, PowerTransferPerSecond = 60,
            TransferSplits = Tuning.TendrilSplits,
        };
        yield return Wild(stem, NodeKind.BigStem, "Big Stem", Shape.Quatrefoil, 0x10C838, WildUnlock.Start,
            "A stem with room for 3 new parts instead of 2, but slow power transfer.\nFruit: 2 Leaves\nTakes a wildflower and stem slot.", "4 links.") with
        {
            Radius = 13, Mass = 1.5f, MaxLinks = 4,
            PowerStore = 250, PowerPerSecond = -6, PowerWeight = 1.1f, PowerTransferPerSecond = 25,
        };

        // The generator kinds, each taking a generator slot too.
        yield return Wild(generator, NodeKind.Pulsar, "Pulsar", Shape.Star5, 0xF2D84A, WildUnlock.Start,
            "A generator that makes way more power, released in bursts.\nFruit: 2 Burrs\nTakes a wildflower and generator slot.", "Power released in bursts.") with
        {
            // (20, not the table's 24, Jeremy, Nov 3-4: it works at full output all the way to 150%, past full, so it
            // beats a generator, which slows as it fills, by more than the numbers say; 21, then 19, then 20 after the
            // balance test.)
            PowerStore = 200, PowerPerSecond = 20, PowerWeight = 0.9f,
            BurstShare = Tuning.PulsarBurst, BurstFill = Tuning.PulsarBurstFill,
        };
        yield return Wild(generator, NodeKind.TwinStar, "Twin Star", Shape.Star10, 0xE8EE8C, WildUnlock.Start,
            "A generator with an extra link, allowing the branch to grow past.\nFruit: 2 Watts\nTakes a wildflower and generator slot.", "Generator with 2 links.") with
        {
            MaxLinks = 2, Fruit = NodeKind.Watts,
            PowerStore = 200, PowerPerSecond = 14, PowerWeight = 1.3f, PowerTransferPerSecond = 42, // (Nov 4, the balance test: was 12; weight 1.1 before)
        };
        yield return Wild(generator, NodeKind.Ember, "Ember", Shape.Flame, 0xF0BE50, WildUnlock.Start,
            "A generator with massive power that fades over 24 hours until it burns out and frees the slot.\nFruit: None\nTakes a wildflower and generator slot.",
            "Powerful, but burns out after 24h.") with
        {
            LifeSeconds = Tuning.EmberLifeSeconds, Dims = true, Fruit = null, MaxFruits = 0,
            PowerStore = 200, PowerPerSecond = 36, PowerWeight = 1.3f, PowerTransferPerSecond = 54, // (Nov 4, the balance test: was 30; weight 1 before)
        };

        // The grove kinds. A growth blob of BlobValue 2 carries 0.2 growth, twice a grove's.
        // The Orchard (the Lumber Grove until Dec 10, the 7g design): 2 Berries (was 5, too strong on a grove), so a
        // blob every 2.8 s (was 3.5 s), the same growth as before with every fruit ripe (1.2 × 1.25 = 1.5).
        yield return Wild(grove, NodeKind.Orchard, "Orchard", Shape.Star8, 0xC8661E, WildUnlock.Start,
            "A grove that produces way more growth.\nFruit: 2 Berries", "Double growth motes.") with
        {
            Fruit = NodeKind.Berries, MaxFruits = Tuning.OrchardBerries, BlobsPerHour = 3600 / Tuning.OrchardBlobSeconds, BlobValue = 2,
            PowerStore = 300, PowerPerSecond = -7, PowerTransferPerSecond = 15,
        };
        yield return Wild(grove, NodeKind.SeedPod, "Seed Pod", Shape.Oval, 0xEA8A34, WildUnlock.Start,
            "A grove that sends out a huge burst of growth at once each minute.\nFruit: 3 Watts", "Big bursts of growth every minute.") with
        {
            BlobsPerHour = 1200, BlobBurst = 20, BlobValue = 2,
            PowerStore = 400, PowerPerSecond = -5, PowerTransferPerSecond = 15,
        };

        // The lab kinds. A gene blob of BlobValue 2 carries 2 genes.
        yield return Wild(lab, NodeKind.WildLab, "Wild Lab", Shape.Star6, 0xA478F0, WildUnlock.Start,
            "A lab that drains more power but produces many more genes.\nFruit: 6 Notes", "More fruit gives more genes.") with
        {
            MaxFruits = 6, BlobsPerHour = 600, BlobValue = 2,
            PowerStore = 300, PowerPerSecond = -12, PowerTransferPerSecond = 15,
        };
        yield return Wild(lab, NodeKind.Lichen, "Lichen", Shape.Lobes6, 0x8C84D4, WildUnlock.Start,
            "Slightly higher gene output than a basic lab, its leaves bring its drain down to 0.\nFruit: 4 Leaves", "Leaves reduce its drain to 0.") with
        {
            Radius = stem.Radius, Fruit = NodeKind.Leaf, MaxFruits = 4, BlobsPerHour = 600, BlobValue = 2,
            PowerStore = 150, PowerPerSecond = -6, PowerTransferPerSecond = 0,
        };

        // The Home kinds (the 7g design, Jeremy, Dec 10), grown only from a planted Home bud (passive buds are never
        // Homes). Each counts as a Home for crawlers being born, and has the Home's numbers but its upkeep and Berries
        // (Jeremy, Dec 10); neither takes the Home path's cuts to its upkeep.
        var home = basic[NodeKind.Home];
        yield return Wild(home, NodeKind.Shrine, "Shrine", Shape.Sparkle, 0x6CC4FF, WildUnlock.Start,
            $"A Home that inspires: crawlers within {Tuning.ShrineReach} links of it earn {Tuning.ShrineBonus:0%} more wisdom (the best Shrine in reach counts, not the sum).\nFruit: {Tuning.ShrineBerries} Berry",
            "Crawlers near it earn more wisdom.") with
        {
            MaxFruits = Tuning.ShrineBerries, PowerPerSecond = -Tuning.ShrineUpkeep,
        };
        yield return Wild(home, NodeKind.WildHome, "Wild Home", Shape.Cluster, 0x1F64E0, WildUnlock.Start,
            $"A Home bearing many more Berries, for much more drain.\nFruit: {Tuning.WildHomeBerries} Berries",
            "More Berries, more drain.") with
        {
            MaxFruits = Tuning.WildHomeBerries, PowerPerSecond = -Tuning.WildHomeUpkeep,
        };

        // The passive-only kinds.
        yield return Wild(passive, NodeKind.Buffer, "Buffer", Shape.Burst8, 0xF2F2F2, WildUnlock.Start,
            "Sends a buff mote every 4s up to 6 links away, increasing flower output for 30s.\nFruit: 2 Glows", "Buffs nearby flowers.") with
        {
            Sends = BlobKind.Buff, BlobsPerHour = Tuning.BufferBlobs, MaxFruits = 2, PowerPerSecond = -5, // (Jeremy, Nov 4: was -10)
        };
        yield return Wild(passive, NodeKind.CometBloom, "Comet Bloom", Shape.Gear, 0xFFFFFF, WildUnlock.Start,
            "For its first 10 minutes, every gene and growth mote in the garden is worth double and buffs last twice as long. Then it lies dormant for 6h until it disappears and frees the slot.\nFruit: 2 Glows",
            "Doubles all motes for 10m.") with
        {
            MaxFruits = 2, PowerStore = 200, Dims = true,
            LifeSeconds = Tuning.CometActiveSeconds + Tuning.CometFadeSeconds, ActiveSeconds = Tuning.CometActiveSeconds,
        };
        yield return Wild(passive, NodeKind.Moonflower, "Moonflower", Shape.Rose, 0xE6ECFA, WildUnlock.Start,
            "Buds within 5 links are twice as likely to grow wild, and wildflowers within 5 links have +25% output.\nFruit: 3 Glows", "Boosts wildflowers nearby.") with
        {
            WildBoost = Tuning.MoonflowerBoost, MaxFruits = 3, PowerStore = 400, PowerPerSecond = -10,
        };
        // Retired (Jeremy, Nov 3): it no longer grows; one in an older garden keeps working.
        yield return Wild(passive, NodeKind.NebulaBloom, "Nebula Bloom", Shape.Swirl, 0xF4EEFA, WildUnlock.Start,
            "No longer grows. Power reaching a Bloomling within 5 links counts double.\nFruit: 3 Glows", "Retired: no longer grows.") with
        {
            MaxFruits = 3, BloomlingBoost = Tuning.NebulaFill, Retired = true,
        };
    }
}

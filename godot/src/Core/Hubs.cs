namespace SpaceGarden.Core;

// What a Hub level raises on a kind, a share a level, adding up: the power it makes, the blobs it sends (genes, growth
// or buffs), how fast it sends power on, its upkeep (a negative share: less), its fruit slots or links (whole ones), or
// an Amplifier's chance to double a blob.
// (Jeremy, Nov 3: BuffStrength, every buff's bonus; Active, a Comet Bloom's active seconds; Moonlit, the Moonflower's
// bonus to wild flowers near it. 7g: Wisdom, the Shrine's bonus to crawlers near it.)
public enum HubAxis { Gen, Blobs, Transfer, Upkeep, Fruits, Links, Chance, BuffStrength, Active, Moonlit, Wisdom }

// One thing every level of a path gives: Share more of an axis on a kind (the path's own, or its family's).
public sealed record HubEffect(NodeKind Kind, HubAxis Axis, float Share);

// A path's milestone (DESIGN.md, The Hub): reached at Level, on top of that level's own effects. Its effect on the
// path's kind: fruit slots or links more, its transfer, upkeep, store or life multiplied, a share of its output that
// holds whatever its store (OutputFloor), its gene blobs going further and faster (Reach), each of its leaves adding
// a share to its output (LeafBonus), its buds growing on their own faster (BudGrow). The rest are read where they act
// (Garden.HubAt): the stem cap, an Amplifier's triple, the buffs, a Moonflower's range and the Hub's own upkeep. Text is the panel's line.
public sealed record HubMilestone(int Level, string Text)
{
    public int Fruits { get; init; }
    public int Links { get; init; }
    public float Transfer { get; init; } = 1;
    public float Upkeep { get; init; } = 1;
    public float Store { get; init; } = 1;
    public float Life { get; init; } = 1;
    public float OutputFloor { get; init; }
    public float Reach { get; init; } = 1;
    public float LeafBonus { get; init; }
    public float BudGrow { get; init; } = 1;
    public float StoreAdd { get; init; } // power store added flat, after the multipliers (the stem's, Nov 3)
    public float LeafGen { get; init; } // power made, and sent on, once all its leaves are out (the Lichen's, Nov 3)
    // Where it takes over the path's earlier milestones (a level 5 that raises its level 3): the complete path's one
    // line for them all, in their place (Jeremy, playtest 3, Dec 14: "where the 5 is an enhancement of 3 only show the 5").
    public string? Whole { get; init; }
}

// A kind's path in the Hub's panel: each level's cost in points (so its number of levels), what every level gives
// (Each; PerLevel says it for the panel), and its milestones.
public sealed record HubPath(NodeKind Kind, int[] Costs, string PerLevel, HubEffect[] Each, params HubMilestone[] Milestones)
{
    public int MaxLevel => Costs.Length;

    // What reaching a level costs.
    public int Cost(int level) => Costs[level - 1];

    public HubMilestone? MilestoneAt(int level) => Milestones.FirstOrDefault(m => m.Level == level);

    // What the whole path gives once complete (Jeremy, Nov 7), a line each: every level's share times the levels (the
    // shares add up: "+20% transfer" five times is "+100% transfer"), then every milestone, but where a later one has a
    // Whole line, that line alone in place of it and those before it.
    public IReadOnlyList<string> CompleteLines()
    {
        var lines = PerLevel.Split("; ").Select(part =>
        {
            var total = System.Text.RegularExpressions.Regex.Replace(part, @"\d+(\.\d+)?",
                m => (double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture) * MaxLevel)
                    .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            return total.EndsWith(" link") ? total + "s" : total.EndsWith(" Berry") ? total[..^1] + "ies" : total;
        }).ToList();
        int last = Array.FindLastIndex(Milestones, m => m.Whole != null);
        if (last >= 0) lines.Add(Milestones[last].Whole!);
        lines.AddRange(Milestones.Skip(last + 1).Select(m => m.Text));
        return lines;
    }
}

// The Hub's paths (DESIGN.md, The Hub; Jeremy's step 5 addendum, every number a placeholder): one for every main kind
// the garden can grow, the basic ones, the wild flowers in the table's order, then the Hub's own. Basic kinds have 5
// levels (milestones at 3 and 5), the wild flowers and the Hub 3 (a milestone at 3), 108 points in all (7g; 92 before the Home's three): the Hub is meant
// to be finished. A wild flower's levels also boost its family: a stem, generator, grove or lab kind its base, the
// Amplifier, Resistor and passive-only kinds the core's power.
public static class Hubs
{
    static readonly int[] Basic = [1, 1, 2, 1, 3], Short = [1, 1, 2];

    public static readonly IReadOnlyList<HubPath> Paths = Build();

    public static HubPath Path(NodeKind kind) => Paths.First(p => p.Kind == kind);

    public static bool HasPath(NodeKind kind) => Paths.Any(p => p.Kind == kind);

    // Every level of every path.
    public static int TotalPoints => Paths.Sum(p => p.Costs.Sum());

    static List<HubPath> Build()
    {
        const NodeKind core = NodeKind.Core, stem = NodeKind.Stem, generator = NodeKind.Generator, grove = NodeKind.Grove,
            lab = NodeKind.Lab;
        HubPath Path(NodeKind kind, int[] costs, string each, HubEffect[] effects, params HubMilestone[] milestones) =>
            new(kind, costs, each, effects, milestones);
        HubEffect[] Own(NodeKind kind, HubAxis axis, float share, NodeKind family, HubAxis familyAxis, float familyShare) =>
            [new(kind, axis, share), new(family, familyAxis, familyShare)];
        // The specialists' and passive-only kinds' family: the core's power, +20% a level.
        HubEffect[] CorePower(NodeKind kind, HubAxis axis, float share) => Own(kind, axis, share, core, HubAxis.Gen, 0.2f);
        // The gene paths' (Jeremy, Nov 8): every share of genes a level adds, it adds to the drain too, as Rapid Evolution
        // does, so a gene Hub needs the power to match.
        HubEffect[] GenesAndDrain(NodeKind kind, float share, NodeKind family, float familyShare) =>
            [new(kind, HubAxis.Blobs, share), new(kind, HubAxis.Upkeep, share), new(family, HubAxis.Blobs, familyShare),
                new(family, HubAxis.Upkeep, familyShare)];

        return
        [
            Path(stem, Basic, "+20% transfer", [new(stem, HubAxis.Transfer, 0.2f)],
                new HubMilestone(3, $"Stem max power +{Tuning.HubStemStore:0}") { StoreAdd = Tuning.HubStemStore },
                new HubMilestone(5, $"Stem cap +{Tuning.HubStemCap}")),
            Path(generator, Basic, "+20% power gen", [new(generator, HubAxis.Gen, 0.2f)],
                new HubMilestone(3, "Power transfer ×1.5") { Transfer = 1.5f },
                new HubMilestone(5, "Power gen 50-100% with stored power, instead of 0-100%") { OutputFloor = 0.5f }),
            Path(grove, Basic, "+20% growth", [new(grove, HubAxis.Blobs, 0.2f)],
                new HubMilestone(3, "+1 fruit slot") { Fruits = 1 },
                new HubMilestone(5, "+2 fruit slots") { Fruits = 2, Whole = "+3 fruit slots" }),
            Path(lab, Basic, "+20% genes and drain", [new(lab, HubAxis.Blobs, 0.2f), new(lab, HubAxis.Upkeep, 0.2f)],
                new HubMilestone(3, $"Faded motes give the core {Tuning.HubFadedGenes3:0%}"),
                new HubMilestone(5, $"Faded motes give the core {Tuning.HubFadedGenes5:0%}") { Whole = $"Faded motes give the core {Tuning.HubFadedGenes5:0%}" }),
            // The Home's (the 7g design, Jeremy, Dec 10): its drain down a share of its base a level, and a Berry at
            // each milestone (3, 4, 5). No growth, and nothing of the skill map's crawler stats.
            Path(NodeKind.Home, Basic, $"−{Tuning.HomeUpkeepCut * 100:0.#}% drain", [new(NodeKind.Home, HubAxis.Upkeep, -Tuning.HomeUpkeepCut)],
                new HubMilestone(3, "+1 Berry") { Fruits = 1 },
                new HubMilestone(5, "+1 Berry") { Fruits = 1, Whole = "+2 Berries" }),

            Path(NodeKind.Amplifier, Short, "+10% chance to double a mote's value; core +20% power gen",
                CorePower(NodeKind.Amplifier, HubAxis.Chance, 0.1f),
                new HubMilestone(3, $"{Tuning.HubTripleChance * 100:0}% chance to triple")),
            Path(NodeKind.Resistor, Short, "+1 glow; core +20% power gen", CorePower(NodeKind.Resistor, HubAxis.Fruits, 1),
                new HubMilestone(3, "+1 link") { Links = 1 }),
            Path(NodeKind.Tendril, Short, "+30% transfer; stems +10% transfer",
                Own(NodeKind.Tendril, HubAxis.Transfer, 0.3f, stem, HubAxis.Transfer, 0.1f),
                new HubMilestone(3, "+1 link") { Links = 1 }),
            Path(NodeKind.BigStem, Short, "+30% transfer; stems +10% transfer",
                Own(NodeKind.BigStem, HubAxis.Transfer, 0.3f, stem, HubAxis.Transfer, 0.1f),
                new HubMilestone(3, "+1 link") { Links = 1 }),
            Path(NodeKind.Pulsar, Short, "+30% power gen; generators +10% power gen",
                Own(NodeKind.Pulsar, HubAxis.Gen, 0.3f, generator, HubAxis.Gen, 0.1f),
                new HubMilestone(3, "Max power ×1.5: bigger bursts") { Store = 1.5f }),
            Path(NodeKind.TwinStar, Short, "+30% power gen; generators +10% power gen",
                Own(NodeKind.TwinStar, HubAxis.Gen, 0.3f, generator, HubAxis.Gen, 0.1f),
                new HubMilestone(3, "Transfer +50%") { Transfer = 1.5f }),
            Path(NodeKind.Ember, Short, "+30% power gen; generators +10% power gen",
                Own(NodeKind.Ember, HubAxis.Gen, 0.3f, generator, HubAxis.Gen, 0.1f),
                new HubMilestone(3, "Burns 50% longer (fades over 1.5 days)") { Life = 1.5f }),
            Path(NodeKind.Orchard, Short, "+30% growth; groves +10% growth",
                Own(NodeKind.Orchard, HubAxis.Blobs, 0.3f, grove, HubAxis.Blobs, 0.1f),
                new HubMilestone(3, "Drain −50%") { Upkeep = 0.5f }),
            Path(NodeKind.SeedPod, Short, "+30% growth; groves +10% growth",
                Own(NodeKind.SeedPod, HubAxis.Blobs, 0.3f, grove, HubAxis.Blobs, 0.1f),
                new HubMilestone(3, "Buds its motes start are twice as likely to grow wild")),
            Path(NodeKind.WildLab, Short, "+30% genes and drain; labs +10% genes and drain",
                GenesAndDrain(NodeKind.WildLab, 0.3f, lab, 0.1f),
                new HubMilestone(3, $"Max power +{Tuning.HubWildLabStore:0}: steadier") { StoreAdd = Tuning.HubWildLabStore }),
            Path(NodeKind.Lichen, Short, "+30% genes and drain; labs +10% genes and drain",
                GenesAndDrain(NodeKind.Lichen, 0.3f, lab, 0.1f),
                new HubMilestone(3, $"With all 4 leaves, makes {Tuning.HubLichenGen:0} power gen a second and transfers at {Tuning.HubLichenGen:0}")
                    { LeafGen = Tuning.HubLichenGen }),
            Path(NodeKind.Buffer, Short, "All buffs +10%", [new(NodeKind.Buffer, HubAxis.BuffStrength, 0.1f)],
                new HubMilestone(3, $"Buffs last +{Tuning.HubBuffSeconds:0} s")),
            Path(NodeKind.CometBloom, Short, "Active 2 minutes longer; core +20% power gen",
                CorePower(NodeKind.CometBloom, HubAxis.Active, 120),
                new HubMilestone(3, "Lingers half as long once dormant") { Life = 0.5f }),
            Path(NodeKind.Moonflower, Short, "Wildflowers near it +5% more; core +20% power gen",
                CorePower(NodeKind.Moonflower, HubAxis.Moonlit, 0.05f),
                new HubMilestone(3, $"Range from {Tuning.MoonflowerReach} links to {Tuning.HubMoonflowerReach}")),
            // (No Nebula Bloom path: it's retired, Nov 3. Levels bought on it before stay in the save, unused.)
            // The Home's wild kinds (7g): their family is the basic Home, whose drain each level brings down a little
            // more (the variants' own drain stays).
            Path(NodeKind.Shrine, Short, $"+{Tuning.HubShrineBonus * 100:0}% wisdom near it; Homes −{Tuning.HomeFamilyCut * 100:0.#}% drain",
                Own(NodeKind.Shrine, HubAxis.Wisdom, Tuning.HubShrineBonus, NodeKind.Home, HubAxis.Upkeep, -Tuning.HomeFamilyCut),
                new HubMilestone(3, $"Reach from {Tuning.ShrineReach} links to {Tuning.HubShrineReach}")),
            Path(NodeKind.WildHome, Short, $"+1 Berry; Homes −{Tuning.HomeFamilyCut * 100:0.#}% drain",
                Own(NodeKind.WildHome, HubAxis.Fruits, 1, NodeKind.Home, HubAxis.Upkeep, -Tuning.HomeFamilyCut),
                new HubMilestone(3, "+1 Berry") { Fruits = 1 }),

            // The Hub's own (Jeremy, Oct 31): 3 links to start, +1 a level up to 6.
            Path(NodeKind.Hub, Short, "+1 link", [new(NodeKind.Hub, HubAxis.Links, 1)],
                new HubMilestone(3, "The drain each Hub upgrade adds −20%")),
        ];
    }
}

// The Hub's state in a save: its pool (genes not yet a point), the points to spend, the points earned and genes
// caught over the garden's life, and the levels bought on each path.
public sealed record HubSave(double Pool, int Points, int Earned, double Genes, Dictionary<NodeKind, int> Levels);

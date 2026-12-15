namespace SpaceGarden.Core;

// The evolutions (DESIGN.md, Bloomlings and evolutions), in the table's order.
public enum EvolutionKind
{
    BuildYourCore, SecondPath, LongStemmed, SmartParticles, RapidEvolution, MorePower, PulsarPower, TwinStars, BigStem,
    WildBloom, ResonantFrequency,
}

// An evolution's effect at level I, each field a change to the garden (1 or 0: none). Every later level gives the same
// again, never less, adding up: a multiplier's share of the base (Build your Core: core power x2, x3, x4; see At), a
// cap's +2 each time, Smart Particles' chance 50% then always. Caps (CoreLinks, Generators, WildFlowers) are raised as
// each level blooms; the rest hold while bloomed. Jeremy's table of Nov 3:
// - Core: power made, transfer and store (Build your Core), links (Second Path).
// - Stems (the stem, the Big Stem and the Tendril): transfer and store (Long Stemmed). StemFruits: Big Stem's, retired.
// - SmartChance: how often a blob avoids a dead end (see Garden.Wanders).
// - Labs (the lab, the Wild Lab and the Lichen): the genes each blob carries, and their upkeep (Rapid Evolution).
// - Generators: the cap; power made by every generator kind (Pulsar Power); transfer by the generator, the Twin Star
//   and the Ember (More Power; a Pulsar bursts instead). GeneratorTransfer for the Pulsar too: Twin Stars', retired.
// - Wild flowers: the limit, and WildEffect on the Pulsar's, Twin Star's and Ember's power and the Orchard's,
//   Seed Pod's, Wild Lab's, Lichen's and Buffer's blobs (Wild Bloom).
// - BuffBonus: added to every buff's bonus (Resonant Frequency: 200%, then 250%, then 300% of the output).
public sealed record EvolutionLevel
{
    public float CoreGen { get; init; } = 1;
    public float CoreTransfer { get; init; } = 1;
    public float CoreStore { get; init; } = 1;
    public int CoreLinks { get; init; }
    public float StemTransfer { get; init; } = 1;
    public float StemStore { get; init; } = 1;
    public int StemFruits { get; init; }
    public float SmartChance { get; init; }
    public float LabBlobSize { get; init; } = 1;
    public float LabUpkeep { get; init; } = 1;
    public int Generators { get; init; }
    public float GeneratorGen { get; init; } = 1;
    public float GeneratorTransfer { get; init; } = 1;
    public float AllGeneratorTransfer { get; init; } = 1;
    public int WildFlowers { get; init; }
    public float WildEffect { get; init; } = 1;
    public float BuffBonus { get; init; }

    // The effect in all at a level (Jeremy, Oct 31): each level adds level I's again.
    public EvolutionLevel At(int level)
    {
        float Times(float by) => 1 + level * (by - 1);
        return new EvolutionLevel
        {
            CoreGen = Times(CoreGen), CoreTransfer = Times(CoreTransfer), CoreStore = Times(CoreStore),
            CoreLinks = CoreLinks * level,
            StemTransfer = Times(StemTransfer), StemStore = Times(StemStore), StemFruits = StemFruits * level,
            SmartChance = Math.Min(1, SmartChance * level),
            LabBlobSize = Times(LabBlobSize), LabUpkeep = Times(LabUpkeep), Generators = Generators * level,
            GeneratorGen = Times(GeneratorGen), GeneratorTransfer = Times(GeneratorTransfer),
            AllGeneratorTransfer = Times(AllGeneratorTransfer),
            WildFlowers = WildFlowers * level, WildEffect = Times(WildEffect), BuffBonus = BuffBonus * level,
        };
    }

    // What it does, for the choice menu and the Almanac, in the words the Codex uses (send power, slots; Jeremy, Dec 2):
    // "Core makes ×2 power, sends it ×2 faster and holds ×1.5 more".
    public string Text
    {
        get
        {
            var parts = new List<string>();
            static string X(float by) => $"×{by:0.##}";
            static string Slots(int n, string what) => n == 1 ? $"+1 {what} slot" : $"+{n} {what} slots";
            if (CoreLinks != 0) parts.Add(CoreLinks == 1 ? "+1 core link" : $"+{CoreLinks} core links");
            // The core's: "Core makes ×2 power, sends it ×2 faster and holds ×1.5 more".
            var core = new List<string>();
            if (CoreGen != 1) core.Add($"makes {X(CoreGen)} power");
            if (CoreTransfer != 1) core.Add(core.Count > 0 ? $"sends it {X(CoreTransfer)} faster" : $"sends power {X(CoreTransfer)} faster");
            if (CoreStore != 1) core.Add($"holds {X(CoreStore)} more");
            if (core.Count > 0) parts.Add("core " + And(core));
            var stems = new List<string>();
            if (StemTransfer != 1) stems.Add($"send power {X(StemTransfer)} faster");
            if (StemStore != 1) stems.Add($"hold {X(StemStore)} more");
            if (stems.Count > 0) parts.Add("stems " + And(stems));
            if (StemFruits != 0) parts.Add($"stems hold +{StemFruits} leaf");
            if (SmartChance >= 1) parts.Add("motes always avoid dead-end branches");
            else if (SmartChance > 0) parts.Add($"motes avoid dead-end branches {SmartChance * 100:0}% of the time (always at II)");
            if (LabBlobSize != 1) parts.Add($"labs' gene motes carry {X(LabBlobSize)} genes");
            if (LabUpkeep != 1) parts.Add($"labs drain {X(LabUpkeep)} power");
            if (Generators != 0) parts.Add(Slots(Generators, "generator"));
            if (GeneratorGen != 1) parts.Add($"all generators, wild ones too, make {X(GeneratorGen)} power");
            if (GeneratorTransfer != 1) parts.Add($"generators send power {X(GeneratorTransfer)} faster");
            if (AllGeneratorTransfer != 1) parts.Add($"generators send power {X(AllGeneratorTransfer)} faster");
            if (WildFlowers != 0) parts.Add(Slots(WildFlowers, "wildflower"));
            if (WildEffect != 1) parts.Add($"wildflower output +{(WildEffect - 1) * 100:0}%");
            // (What it adds to every buff: Jeremy, Dec 2.)
            if (BuffBonus > 0) parts.Add($"buffs from the Buffer Flower and Glow Fruit give +{BuffBonus * 100:0}% output");
            if (parts.Count == 0) return "";
            parts[0] = char.ToUpperInvariant(parts[0][0]) + parts[0][1..];
            return string.Join(", ", parts);
        }
    }

    // "a", "a and b", "a, b and c".
    static string And(List<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];
}

// An evolution: its name, the wild flower its Bloomling becomes, its theme's role hue (its slot in the choice menu, its
// name in the Almanac), its effect at level I, its repeat limit (1: one-off), whether it's offered only once repeats
// are (Late: Long Stemmed), and whether it's retired (never offered again; one already taken keeps its effect).
public sealed record EvolutionSpec(EvolutionKind Kind, string Name, NodeKind Becomes, uint Rgb, EvolutionLevel Effect,
    int MaxLevel, bool Late = false, bool Retired = false)
{
    // An unlock evolution's flower joins the wild flower pool as it blooms (none since Nov 3: every kind is Start).
    public bool Unlocks => NodeSpecs.All[Becomes].Wild?.Unlock == WildUnlock.Evolution;
}

// The evolution table (DESIGN.md), Jeremy's of Nov 3: each level the same again (x2, x3, x4). Twin Stars and Big Stem
// are retired. Watch More Power and Pulsar Power in play as likely default picks.
public static class Evolutions
{
    // The role hues: power, structure, genes, and the specialists' white.
    const uint Power = 0xE5E570, Structure = 0x07E000, Genes = 0x9370E0, Specialist = 0xF2F2F2;

    public static readonly IReadOnlyDictionary<EvolutionKind, EvolutionSpec> All = new Dictionary<EvolutionKind, EvolutionSpec>
    {
        [EvolutionKind.BuildYourCore] = new(EvolutionKind.BuildYourCore, "Core Growth", NodeKind.Ember, Power,
            new() { CoreGen = 2, CoreTransfer = 2, CoreStore = 1.5f }, MaxLevel: 3),
        [EvolutionKind.SecondPath] = new(EvolutionKind.SecondPath, "Second Path", NodeKind.Amplifier, Structure,
            new() { CoreLinks = 1, CoreTransfer = 2 }, MaxLevel: 3),
        [EvolutionKind.LongStemmed] = new(EvolutionKind.LongStemmed, "Long Stemmed", NodeKind.Tendril, Structure,
            new() { StemTransfer = 2, StemStore = 2 }, MaxLevel: 2, Late: true),
        [EvolutionKind.SmartParticles] = new(EvolutionKind.SmartParticles, "Smart Motes", NodeKind.Resistor, Specialist,
            new() { SmartChance = 0.5f }, MaxLevel: 2),
        [EvolutionKind.RapidEvolution] = new(EvolutionKind.RapidEvolution, "Rapid Evolution", NodeKind.WildLab, Genes,
            new() { LabBlobSize = 1.5f, LabUpkeep = 1.5f }, MaxLevel: 3), // (Jeremy, Nov 3: x2 upkeep starved the plant; Nov 4: x2 genes, then x1.5 and x1.5 drain after the balance test, +86% at x2)
        [EvolutionKind.MorePower] = new(EvolutionKind.MorePower, "More Power", NodeKind.Lichen, Power,
            new() { Generators = 2, GeneratorTransfer = 2 }, MaxLevel: 3),
        [EvolutionKind.PulsarPower] = new(EvolutionKind.PulsarPower, "Best Generation", NodeKind.Pulsar, Power,
            new() { GeneratorGen = 2 }, MaxLevel: 3),
        [EvolutionKind.TwinStars] = new(EvolutionKind.TwinStars, "Twin Stars", NodeKind.TwinStar, Power,
            new() { AllGeneratorTransfer = 1.5f }, MaxLevel: 2, Retired: true),
        [EvolutionKind.BigStem] = new(EvolutionKind.BigStem, "Big Stem", NodeKind.BigStem, Structure,
            new() { StemFruits = 1 }, MaxLevel: 2, Retired: true),
        [EvolutionKind.WildBloom] = new(EvolutionKind.WildBloom, "Wild Bloom", NodeKind.Moonflower, Specialist,
            new() { WildFlowers = 2, WildEffect = 1.25f }, MaxLevel: 3),
        [EvolutionKind.ResonantFrequency] = new(EvolutionKind.ResonantFrequency, "Resonant Frequency", NodeKind.Buffer, Specialist,
            new() { BuffBonus = 0.5f }, MaxLevel: 3),
    };

    // An evolution's name at a level: "Core Growth", then "Core Growth II".
    public static string Name(EvolutionKind kind, int level) =>
        level <= 1 ? All[kind].Name : $"{All[kind].Name} {Roman(level)}";

    static string Roman(int n) => n switch { 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => n.ToString() };

    // Parse a name as the dev flags give it: "SecondPath", "second path" or "second-path".
    public static EvolutionKind? Parse(string name)
    {
        string plain = new(name.Where(char.IsLetter).ToArray());
        return Enum.GetValues<EvolutionKind>().Cast<EvolutionKind?>()
            .FirstOrDefault(k => k.ToString()!.Equals(plain, StringComparison.OrdinalIgnoreCase));
    }
}

// An evolution chosen for a Bloomling (DESIGN.md, Bloomlings and evolutions): which, at what level, its target (the
// Bloomling's store from then on), when it was chosen, and whether it has bloomed and when (in the garden's age). A
// Bloomling pruned before it blooms leaves its evolution waiting (and its slot): the next Bloomling to emerge takes it
// up, starting empty as every new part does (see Garden, Bloomlings).
public sealed class Evolution
{
    public EvolutionKind Kind;
    public int Level = 1;
    public double Target;
    public double ChosenAt;
    public bool Bloomed;
    public double BloomedAt;

    public EvolutionSpec Spec => Evolutions.All[Kind];
    public string Name => Evolutions.Name(Kind, Level);
    // What this level adds: level I's effect again, every time.
    public EvolutionLevel Effect => Spec.Effect;
}

// A garden's evolutions' and Hub's effect on one kind: its power made, its upkeep, how fast it sends power on, its
// blobs, fruit it can hold beyond its spec's (see Garden.UpdateBoosts). The Hub's paths add: links beyond its spec's,
// its store and life multiplied, the share of its output that holds whatever its fill (OutputFloor), how much further
// and faster its gene blobs go (Reach), a share of output each leaf adds (LeafBonus), and how much faster its buds grow
// on their own (BudGrow) (see HubMilestone).
public sealed record Boost(float Gen = 1, float Upkeep = 1, float Transfer = 1, float Blobs = 1, int Fruits = 0)
{
    public int Links { get; init; }
    public float Store { get; init; } = 1;
    public float Life { get; init; } = 1;
    public float OutputFloor { get; init; }
    public float Reach { get; init; } = 1;
    public float LeafBonus { get; init; }
    public float BudGrow { get; init; } = 1;
    // What each blob it sends carries, times its spec's BlobValue (Rapid Evolution: a lab's gene motes' size).
    public float Value { get; init; } = 1;
    // Seconds added to its active time (a Comet Bloom's, with its Hub path).
    public float Active { get; init; }
    // Power store added flat, after Store multiplies (the Stem's Hub milestone).
    public float StoreAdd { get; init; }
    // Power made a second, and its transfer, once every leaf it can hold is out (the Lichen's Hub milestone).
    public float LeafGen { get; init; }

    public static readonly Boost None = new();
}

public sealed record EvolutionSave(EvolutionKind Kind, int Level, double Target, bool Bloomed, double BloomedAt,
    double ChosenAt = 0);

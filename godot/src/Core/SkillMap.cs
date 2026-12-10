namespace SpaceGarden.Core;

// The crawlers' skill map (DESIGN.md, Crawlers > Wisdom and the skill map; Jeremy's sketch, docs/crawler-skill-map.png):
// 41 nodes round the Crawlers hub, bought with wisdom one at a time, each next to one already owned (the hub is owned
// from the start), with no respec. The graph, the cost curve and the buy rule (step 7d); the colony holds what it owns
// (Colony.Skills, bought through Garden.BuySkill). No node has an effect yet.
public enum Skill
{
    Crawlers, // the hub
    Research, Research2, Research3,
    Ponder, Ponder2, Ponder3,
    Power, Power2, Power3,
    Dance, Dance2, Dance3,
    Tend, Tend2, Tend3,
    Breed, Breed2,
    Shaman, Bless2,
    Buff, Execute, ExtraShaman,
    Chieftain, ChiefSpeed, ChiefHealth, ExtraChief,
    TendRefresh, IdleToPonder, Wisdom,
    Sturdy1, Sturdy2, Sturdy3,
    Speed1, Speed2, Speed3,
    Eating1, Eating2, Eating3,
    Longevity1, Longevity2, Longevity3,
}

// A job node unlocks a command (or a crawler type); a boost raises a number.
public enum SkillKind { Hub, Job, Boost }

// One node: its group (the table's), its name, a short label for a small circle, and what it gives.
public sealed record SkillNode(Skill Id, string Group, string Name, string Short, SkillKind Kind, string Effect);

public static class SkillMap
{
    static SkillNode Job(Skill id, string group, string name, string brief, string effect) => new(id, group, name, brief, SkillKind.Job, effect);
    static SkillNode Boost(Skill id, string group, string name, string brief, string effect) => new(id, group, name, brief, SkillKind.Boost, effect);

    public static readonly IReadOnlyList<SkillNode> Nodes =
    [
        new(Skill.Crawlers, "Crawlers", "Crawlers", "Crawlers", SkillKind.Hub, "The colony: owned from the start"),
        Job(Skill.Research, "Research", "Research", "Res", "Learn Research: crawlers carry Notes to the core as genes"),
        Boost(Skill.Research2, "Research", "Research II", "II", "More genes for each Note carried"),
        Boost(Skill.Research3, "Research", "Research III", "III", "More genes again for each Note carried"),
        Job(Skill.Ponder, "Ponder", "Ponder", "Pon", "Learn Ponder: a crawler stands and thinks, for bonus wisdom"),
        Boost(Skill.Ponder2, "Ponder", "Ponder II", "II", "More wisdom while pondering"),
        Boost(Skill.Ponder3, "Ponder", "Ponder III", "III", "More wisdom again while pondering"),
        Job(Skill.Power, "Power", "Power", "Pow", "Learn Power: crawlers carry Watts to seedlings and low parts"),
        Boost(Skill.Power2, "Power", "Power II", "II", "More power for each Watts carried"),
        Boost(Skill.Power3, "Power", "Power III", "III", "More power again for each Watts carried"),
        Job(Skill.Dance, "Dance", "Dance", "Dan", "Learn Dance: crawlers hop on the core to fill it"),
        Boost(Skill.Dance2, "Dance", "Dance II", "II", "More power from each dance, and longer"),
        Boost(Skill.Dance3, "Dance", "Dance III", "III", "More power again from each dance"),
        Job(Skill.Tend, "Tend", "Tend", "Ten", "Learn Tend: crawlers speed up forming fruit and buds"),
        Boost(Skill.Tend2, "Tend", "Tend II", "II", "Faster tending"),
        Boost(Skill.Tend3, "Tend", "Tend III", "III", "Faster tending again"),
        Job(Skill.Breed, "Breed", "Breed", "Bre", "Learn Breed: crawlers eat Berries until they breed"),
        Boost(Skill.Breed2, "Breed", "Breed II", "II", "Breeding comes at a lower health"),
        Job(Skill.Shaman, "Shaman", "Shaman", "Sha", "The Shaman appears (at most 1), with Bless: speeds up a crawler"),
        Boost(Skill.Bless2, "Shaman", "Bless II", "Bl", "A stronger, longer Bless"),
        Job(Skill.Buff, "Buff", "Buff", "Buf", "The Shaman learns Buff: buffs a part"),
        Job(Skill.Execute, "Execute", "Execute", "Ex", "The Shaman learns Execute, and crawlers get a Flag button"),
        Boost(Skill.ExtraShaman, "Extra Shaman", "Extra Shaman", "+1", "Shamans: at most +1"),
        Job(Skill.Chieftain, "Chieftain", "Chieftain", "Chf", "The Chieftain appears: a stronger crawler (at most 1)"),
        Boost(Skill.ChiefSpeed, "Chieftain", "Chief Speed", "Spd", "The Chieftain moves faster"),
        Boost(Skill.ChiefHealth, "Chieftain", "Chief Health", "Hp", "The Chieftain's maximum health rises"),
        Boost(Skill.ExtraChief, "Extra Chief", "Extra Chief", "+1", "Chieftains: at most +1"),
        Boost(Skill.TendRefresh, "Tend Refresh", "Tend Refresh", "Ref", "Tending an Ember or a Comet Bloom pauses its decay"),
        Boost(Skill.IdleToPonder, "Idle to Ponder", "Idle to Ponder", "I→P", "Wander and Idle less, Ponder more"),
        Boost(Skill.Wisdom, "Wisdom", "Wisdom+", "W+", "+20% base wisdom gain"),
        Boost(Skill.Sturdy1, "Sturdy", "Sturdy I", "St", "Higher maximum health"),
        Boost(Skill.Sturdy2, "Sturdy", "Sturdy II", "II", "Higher maximum health again"),
        Boost(Skill.Sturdy3, "Sturdy", "Sturdy III", "III", "Higher maximum health again"),
        Boost(Skill.Speed1, "Speed", "Speed I", "Sp", "Faster movement"),
        Boost(Skill.Speed2, "Speed", "Speed II", "II", "Faster movement again"),
        Boost(Skill.Speed3, "Speed", "Speed III", "III", "Faster movement again"),
        Boost(Skill.Eating1, "Eating", "Eating I", "Eat", "More health from food"),
        Boost(Skill.Eating2, "Eating", "Eating II", "II", "More health from food again"),
        Boost(Skill.Eating3, "Eating", "Eating III", "III", "More health from food again"),
        Boost(Skill.Longevity1, "Longevity", "Longevity I", "Lon", "Slower health drain"),
        Boost(Skill.Longevity2, "Longevity", "Longevity II", "II", "Slower health drain again"),
        Boost(Skill.Longevity3, "Longevity", "Longevity III", "III", "Slower health drain again"),
    ];

    public static SkillNode Node(Skill id) => Nodes[(int)id];

    // The sketch's edges (it wins over the doc's list, which misses the Ponder, Sturdy and Dance chains), undirected.
    public static readonly IReadOnlyList<(Skill A, Skill B)> Edges =
    [
        (Skill.Crawlers, Skill.Research), (Skill.Crawlers, Skill.Power), (Skill.Crawlers, Skill.Tend), (Skill.Crawlers, Skill.Breed),
        (Skill.Research, Skill.Research2), (Skill.Research2, Skill.Research3),
        (Skill.Research, Skill.Ponder), (Skill.Research, Skill.Wisdom),
        (Skill.Ponder, Skill.Ponder2), (Skill.Ponder2, Skill.Ponder3),
        (Skill.Ponder, Skill.IdleToPonder), (Skill.Ponder, Skill.Sturdy1),
        (Skill.Sturdy1, Skill.Sturdy2), (Skill.Sturdy2, Skill.Sturdy3), (Skill.Sturdy1, Skill.Dance),
        (Skill.Dance, Skill.Dance2), (Skill.Dance2, Skill.Dance3), (Skill.Dance, Skill.Power),
        (Skill.Power, Skill.Power2), (Skill.Power2, Skill.Power3), (Skill.Power, Skill.Chieftain),
        (Skill.Chieftain, Skill.ChiefSpeed), (Skill.Chieftain, Skill.ChiefHealth),
        (Skill.ChiefSpeed, Skill.ExtraChief), (Skill.ChiefHealth, Skill.ExtraChief), (Skill.Chieftain, Skill.Speed1),
        (Skill.Speed1, Skill.Speed2), (Skill.Speed2, Skill.Speed3), (Skill.Speed1, Skill.Tend),
        (Skill.Tend, Skill.Tend2), (Skill.Tend2, Skill.Tend3), (Skill.Tend, Skill.TendRefresh), (Skill.Tend, Skill.Eating1),
        (Skill.Breed, Skill.Breed2), (Skill.Breed, Skill.Eating1), (Skill.Breed, Skill.Longevity1),
        (Skill.Eating1, Skill.Eating2), (Skill.Eating2, Skill.Eating3),
        (Skill.Longevity1, Skill.Longevity2), (Skill.Longevity2, Skill.Longevity3), (Skill.Longevity1, Skill.Shaman),
        (Skill.Wisdom, Skill.Shaman),
        (Skill.Shaman, Skill.Buff), (Skill.Shaman, Skill.Execute), (Skill.Shaman, Skill.Bless2), (Skill.Bless2, Skill.ExtraShaman),
    ];

    static readonly Dictionary<Skill, Skill[]> neighbours = Nodes.ToDictionary(n => n.Id,
        n => Edges.Where(e => e.A == n.Id || e.B == n.Id).Select(e => e.A == n.Id ? e.B : e.A).ToArray());

    public static IReadOnlyList<Skill> Neighbours(Skill id) => neighbours[id];

    // The nth purchase's cost in wisdom (n from 1): c × 1.025^(n−1) × n^0.77, the Hub point curve's shape. Every node
    // costs the same, so the order doesn't change the total.
    public static double Cost(int n, double? baseCost = null) =>
        (baseCost ?? Tuning.SkillBaseCost) * Math.Pow(Tuning.SkillGrowth, n - 1) * Math.Pow(n, Tuning.SkillPower);
}

// A colony's purchases on the map, in the order bought (the hub is owned from the start and isn't one). The rules
// only: the wisdom is the colony's (Colony.Wisdom), which Garden.BuySkill spends. Saved as GardenSave.Skills.
public sealed class SkillState
{
    readonly HashSet<Skill> owned = [Skill.Crawlers];
    readonly List<Skill> order = [];

    public IReadOnlyCollection<Skill> Owned => owned;
    public bool Owns(Skill id) => owned.Contains(id);

    // The nodes bought, in order (the hub isn't one).
    public IReadOnlyList<Skill> Order => order;
    public int Bought => order.Count;

    // What the next node costs, whichever it is.
    public double NextCost => SkillMap.Cost(Bought + 1);

    // The wisdom spent so far: every purchase's cost.
    public double Spent => Enumerable.Range(1, Bought).Sum(n => SkillMap.Cost(n));

    // A node can be bought if it isn't owned and is next to one that is.
    public bool CanReach(Skill id) => !owned.Contains(id) && SkillMap.Neighbours(id).Any(owned.Contains);

    // ... and the wisdom covers it.
    public bool CanBuy(Skill id, double wisdom) => CanReach(id) && wisdom >= NextCost;

    // Whether any node could be bought with this much wisdom (false once the map is complete).
    public bool AnyAffordable(double wisdom) => wisdom >= NextCost && SkillMap.Nodes.Any(n => CanReach(n.Id));

    // Buys a node if it can: the wisdom left after, or null if it can't.
    public double? Buy(Skill id, double wisdom)
    {
        if (!CanBuy(id, wisdom)) return null;
        double left = wisdom - NextCost;
        Grant(id);
        return left;
    }

    // Marks a node owned without the rules (a loaded save, dev presets), counted as bought.
    public void Grant(Skill id)
    {
        if (owned.Add(id)) order.Add(id);
    }
}

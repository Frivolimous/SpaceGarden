namespace SpaceGarden.Core;

// The crawlers' skill map (DESIGN.md, Crawlers > Wisdom and the skill map; Jeremy's sketch, docs/crawler-skill-map.png):
// 49 nodes round the Crawlers hub, bought with wisdom one at a time, each next to one already owned (the hub is owned
// from the start), with no respec. The graph, the cost curve and the buy rule (step 7d); the colony holds what it owns
// (Colony.Skills, bought through Garden.BuySkill); their effects are in Colony (SKILLS) and Tuning (Skill…), the 7e
// nodes' (the Shaman's and the Elite's, Tend Refresh) among them.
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
    Elite, EliteSpeed, EliteHealth, ExtraElite,
    TendRefresh, IdleToPonder, Wisdom,
    Sturdy1, Sturdy2, Sturdy3,
    Speed1, Speed2, Speed3,
    Eating1, Eating2, Eating3,
    Longevity1, Longevity2, Longevity3,
    // The ring (Jeremy, Dec 16; appended, so saves by name and the node list's order keep working):
    Learning, StrongBacks1, StrongBacks2, Greenstep1, Greenstep2, LastRites, Chorus, Devotion,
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
        Boost(Skill.Research2, "Research", "Research II", "II", "Notes carried give 15% more genes"),
        Boost(Skill.Research3, "Research", "Research III", "III", "Notes carried give 15% more genes again (+30% in all)"),
        Job(Skill.Ponder, "Ponder", "Ponder", "Pon", "Learn Ponder: a crawler stands and thinks, for bonus wisdom"),
        Boost(Skill.Ponder2, "Ponder", "Ponder II", "II", "Pondering gives 40% more wisdom"),
        Boost(Skill.Ponder3, "Ponder", "Ponder III", "III", "Pondering gives 40% more wisdom again (+80% in all)"),
        // (Named Power, its crawlers Wattkeepers, until playtest 3, Dec 15: Jeremy, "use charge everywhere". Two lines, so
        // it doesn't widen the panel.)
        Job(Skill.Power, "Charge", "Charge", "Cha", $"Learn Charge: crawlers carry Watts to a part and charge it.\nFor {Tuning.CrawlerChargeSeconds / 60:0} minutes it holds and works at up to {1 + Tuning.CrawlerChargeBonus:0%} of its power"),
        Boost(Skill.Power2, "Charge", "Charge II", "II", $"A charge gives 5% more (up to {1 + Tuning.CrawlerChargeBonus + Tuning.SkillChargeStep:0%})"),
        Boost(Skill.Power3, "Charge", "Charge III", "III", $"A charge gives 5% more again (up to {1 + Tuning.CrawlerChargeBonus + 2 * Tuning.SkillChargeStep:0%})"),
        Job(Skill.Dance, "Dance", "Dance", "Dan", "Learn Dance: crawlers hop on the core to fill it"),
        Boost(Skill.Dance2, "Dance", "Dance II", "II", "A dance spreads 25% more of the core's gen (75%)"),
        Boost(Skill.Dance3, "Dance", "Dance III", "III", "A dance spreads 25% more of the core's gen again (100%)"),
        Job(Skill.Tend, "Tend", "Tend", "Ten", "Learn Tend: crawlers tend groves, which grow faster while tended"),
        Boost(Skill.Tend2, "Tend", "Tend II", "II", "A tended grove grows 25% more (×2.25)"),
        Boost(Skill.Tend3, "Tend", "Tend III", "III", "A tended grove grows 25% more again (×2.5)"),
        Job(Skill.Breed, "Breed", "Breed", "Bre", "Learn Breed: crawlers eat Berries until past 160% health, then breed"),
        Boost(Skill.Breed2, "Breed", "Breed II", "II", "Crawlers breed at 125% health instead of 160%"),
        Job(Skill.Shaman, "Shaman", "Shaman", "Sha", "The Shaman appears (at most 1). Bless: a crawler on or next to its part is 25% faster for 30 s"),
        Boost(Skill.Bless2, "Shaman", "Bless II", "Bl", "Bless gives 10% more speed (35%)"),
        Job(Skill.Buff, "Buff", "Buff", "Buf", "The Shaman learns Buff: it walks to a part without a buff and buffs it"),
        Job(Skill.Execute, "Execute", "Execute", "Ex", "The Shaman learns Execute, and crawlers get an Execute button: it seeks out a marked crawler and executes it"),
        Boost(Skill.ExtraShaman, "Extra Shaman", "Extra Shaman", "+1", "Shamans: at most 2"),
        Job(Skill.Elite, "Elite", "Elite", "Eli", "The Elite appears (at most 1): 50% more health and speed, hungry 25% slower; it never breeds"),
        Boost(Skill.EliteSpeed, "Elite", "Elite Speed", "Spd", "The Elite moves 50% faster"),
        Boost(Skill.EliteHealth, "Elite", "Elite Health", "Hp", "The Elite's health +50%"),
        Boost(Skill.ExtraElite, "Extra Elite", "Extra Elite", "+1", "Elites: at most 2"),
        Boost(Skill.TendRefresh, "Tend Refresh", "Tend Refresh", "Ref", "Crawlers tend Embers and Comet Blooms too, and their clock stops while tended"),
        Boost(Skill.IdleToPonder, "Idle to Ponder", "Idle to Ponder", "I→P", "Crawlers wander and idle less and ponder more"),
        Boost(Skill.Wisdom, "Wisdom", "Wisdom+", "W+", "+20% base wisdom gain"),
        Boost(Skill.Sturdy1, "Sturdy", "Sturdy I", "St", "Full health +15%"),
        Boost(Skill.Sturdy2, "Sturdy", "Sturdy II", "II", "Full health +15% again"),
        Boost(Skill.Sturdy3, "Sturdy", "Sturdy III", "III", "Full health +15% again"),
        Boost(Skill.Speed1, "Speed", "Speed I", "Sp", "Speed +10%"),
        Boost(Skill.Speed2, "Speed", "Speed II", "II", "Speed +10% again"),
        Boost(Skill.Speed3, "Speed", "Speed III", "III", "Speed +10% again"),
        Boost(Skill.Eating1, "Eating", "Eating I", "Eat", "A Berry gives 10 more health (65% to 75%)"),
        Boost(Skill.Eating2, "Eating", "Eating II", "II", "A Berry gives 10 more health again (85%)"),
        Boost(Skill.Eating3, "Eating", "Eating III", "III", "A Berry gives 10 more health again (95%)"),
        Boost(Skill.Longevity1, "Longevity", "Longevity I", "Lon", "Health drains 10% slower"),
        Boost(Skill.Longevity2, "Longevity", "Longevity II", "II", "Health drains 10% slower again"),
        Boost(Skill.Longevity3, "Longevity", "Longevity III", "III", "Health drains 10% slower again"),
        Boost(Skill.Learning, "Research", "Learning", "Lrn", $"Each Note carried to the core also gives {Tuning.SkillLearningWisdom} wisdom"),
        Boost(Skill.StrongBacks1, "Strong backs", "Strong backs I", "SB", $"Carrying slows crawlers {Tuning.CrawlerCarrySlow - Tuning.SkillStrongBacksStep:0%} instead of {Tuning.CrawlerCarrySlow:0%}"),
        Boost(Skill.StrongBacks2, "Strong backs", "Strong backs II", "II", $"Carrying doesn't slow crawlers at all"),
        Boost(Skill.Greenstep1, "Greenstep", "Greenstep I", "Gs", $"A part a crawler walks onto sends power {Tuning.SkillGreenstepStep:0%} faster for {Tuning.SkillGreenstepSeconds:0} s"),
        Boost(Skill.Greenstep2, "Greenstep", "Greenstep II", "II", $"A walked-on part sends power {2 * Tuning.SkillGreenstepStep:0%} faster"),
        Boost(Skill.LastRites, "Execute", "Last rites", "LR", $"An executed crawler leaves a ripe Berry on the nearest Home with room, and the colony gains {Tuning.SkillLastRitesMinutes:0} minutes of its wisdom"),
        Boost(Skill.Chorus, "Dance", "Chorus", "Ch", $"A dance spreads {Tuning.SkillChorusStep:0%} more for each other crawler dancing on the core with it (up to +{Tuning.SkillChorusCap:0%})"),
        Boost(Skill.Devotion, "Devotion", "Devotion", "Dv", $"A crawler's loved job weighs ×{Tuning.SkillDevotionLove:0} instead of ×{Tuning.CrawlerLoveFactor:0}"),
    ];

    public static SkillNode Node(Skill id) => Nodes[(int)id];

    // The ring (Jeremy, Dec 16): the hub links only to the four main jobs (Research, Charge, Dance, Breed). Between each
    // two sits a second job (Tend, Shaman, Elite, Ponder), joined straight to one main job (always the next one round, a
    // pinwheel: Charge to Tend, Dance to the Shaman, Breed to the Elite, Research to Ponder) and, from the other side,
    // through a passive (Greenstep, Speed, Sturdy, Eating). Another passive sits between each second job and its parent,
    // open from either (Strong backs, Devotion, Longevity, Wisdom). Links run both ways, so a second job hangs off its
    // parent itself, never its level II.
    public static readonly IReadOnlyList<(Skill A, Skill B)> Edges =
    [
        (Skill.Crawlers, Skill.Research), (Skill.Crawlers, Skill.Power), (Skill.Crawlers, Skill.Dance), (Skill.Crawlers, Skill.Breed),
        // The main jobs' chains.
        (Skill.Research, Skill.Research2), (Skill.Research2, Skill.Research3), (Skill.Research2, Skill.Learning),
        (Skill.Power, Skill.Power2), (Skill.Power2, Skill.Power3),
        (Skill.Dance, Skill.Dance2), (Skill.Dance2, Skill.Dance3), (Skill.Dance2, Skill.Chorus),
        (Skill.Breed, Skill.Breed2),
        // The second jobs, each off its parent, and their groups.
        (Skill.Research, Skill.Ponder), (Skill.Ponder, Skill.Ponder2), (Skill.Ponder2, Skill.Ponder3), (Skill.Ponder, Skill.IdleToPonder),
        (Skill.Power, Skill.Tend), (Skill.Tend, Skill.Tend2), (Skill.Tend2, Skill.Tend3), (Skill.Tend, Skill.TendRefresh),
        (Skill.Dance, Skill.Shaman), (Skill.Shaman, Skill.Buff), (Skill.Shaman, Skill.Execute), (Skill.Execute, Skill.LastRites),
        (Skill.Shaman, Skill.Bless2), (Skill.Bless2, Skill.ExtraShaman),
        (Skill.Breed, Skill.Elite), (Skill.Elite, Skill.EliteSpeed), (Skill.Elite, Skill.EliteHealth),
        (Skill.EliteSpeed, Skill.ExtraElite), (Skill.EliteHealth, Skill.ExtraElite),
        // The crossroads: a main job to the second job on its other side.
        (Skill.Research, Skill.Greenstep1), (Skill.Greenstep1, Skill.Tend), (Skill.Greenstep1, Skill.Greenstep2),
        (Skill.Power, Skill.Speed1), (Skill.Speed1, Skill.Shaman), (Skill.Speed1, Skill.Speed2), (Skill.Speed2, Skill.Speed3),
        (Skill.Dance, Skill.Sturdy1), (Skill.Sturdy1, Skill.Elite), (Skill.Sturdy1, Skill.Sturdy2), (Skill.Sturdy2, Skill.Sturdy3),
        (Skill.Breed, Skill.Eating1), (Skill.Eating1, Skill.Ponder), (Skill.Eating1, Skill.Eating2), (Skill.Eating2, Skill.Eating3),
        // The triangles: a second job and its parent.
        (Skill.Tend, Skill.StrongBacks1), (Skill.StrongBacks1, Skill.Power), (Skill.StrongBacks1, Skill.StrongBacks2),
        (Skill.Shaman, Skill.Devotion), (Skill.Devotion, Skill.Dance),
        (Skill.Elite, Skill.Longevity1), (Skill.Longevity1, Skill.Breed), (Skill.Longevity1, Skill.Longevity2), (Skill.Longevity2, Skill.Longevity3),
        (Skill.Ponder, Skill.Wisdom), (Skill.Wisdom, Skill.Research),
    ];

    static readonly Dictionary<Skill, Skill[]> neighbours = Nodes.ToDictionary(n => n.Id,
        n => Edges.Where(e => e.A == n.Id || e.B == n.Id).Select(e => e.A == n.Id ? e.B : e.A).ToArray());

    public static IReadOnlyList<Skill> Neighbours(Skill id) => neighbours[id];

    // The nth purchase's cost in wisdom (n from 1): 2 × n³, at least 5 (Tuning.SkillCostScale, SkillCostPower,
    // SkillMinCost). Every node costs the same, so the order doesn't change the total.
    public static double Cost(int n) =>
        Math.Max(Tuning.SkillMinCost, Tuning.SkillCostScale * Math.Pow(n, Tuning.SkillCostPower));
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

    // The next count purchases' costs together, as far as the map goes (the wisdom cap; kept for the purchases made, as
    // it's asked every economy step for every crawler).
    public double NextCosts(int count)
    {
        if (nextCosts.Bought != Bought || nextCosts.Count != count)
        {
            int left = SkillMap.Nodes.Count(n => n.Id != Skill.Crawlers) - Bought;
            double sum = Enumerable.Range(Bought + 1, Math.Clamp(count, 0, Math.Max(0, left))).Sum(n => SkillMap.Cost(n));
            nextCosts = (Bought, count, sum);
        }
        return nextCosts.Sum;
    }
    (int Bought, int Count, double Sum) nextCosts = (-1, 0, 0);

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

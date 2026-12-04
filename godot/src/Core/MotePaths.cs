namespace SpaceGarden.Core;

// One kind of mote, the garden over, per growth hour, on average, now (Jeremy, Dec 4: the Mote paths card).
// Made: what leaves the flowers. Reaching: what gets where it's used (genes: the core, or a Hub that catches them;
// growth: a part that takes it in; a buff: a part it buffs), counted as it left, before any Amplifier. Amplified: what
// an Amplifier adds on top of what reaches (its doubling, or tripling); none for buffs, which an Amplifier sends
// further instead. Share: reaching against made (null with nothing made).
public readonly record struct MoteFlow(double Made, double Reaching, double Amplified)
{
    public double? Share => Made > 0 ? Reaching / Made : null;
}

// What the Mote paths card shows (DESIGN.md, Information display): genes and growth in their own units (genes; basic
// growth motes, a Lumber Grove's worth less), buffs in motes. Each sender's mote walked as odds (as GardenStats' gene
// rate is), so it's an estimate of the garden as it stands now. (A Comet Bloom's mixed burst is left out, as in the
// gene rate; while one is active, the others' motes carry its extra value.)
public sealed record MotePaths(MoteFlow Genes, MoteFlow Growth, MoteFlow Buffs)
{
    public static MotePaths Of(Garden garden)
    {
        double comet = garden.CometActive ? Tuning.CometBlobValue : 1;
        bool hubCatches = garden.Nodes.Any(n => n.IsHub && garden.CatchesGenes(n));
        var takes = garden.GrowthTakes();
        MoteFlow genes = default, growth = default, buffs = default;
        foreach (var n in garden.Nodes)
        {
            double motes = Garden.BlobsPerHour(n);
            if (motes <= 0) continue;
            switch (n.Spec.Sends)
            {
                case BlobKind.Genes:
                {
                    double made = motes * Tuning.BlobGenes * Garden.ValueOf(n) * comet;
                    var (core, hub) = GardenStats.GeneReaches(garden, n);
                    var worth = GardenStats.GeneWorth(garden, n);
                    if (!hubCatches) hub = worth.Hub = 0;
                    // (With the labs' Hub milestones, the motes that fade give the core a share too: it counts as
                    // reaching, so Genes made, reaching and amplified add up to the gene rate and the Hub's.)
                    genes = Add(genes, made, made * (core + hub + worth.Faded * garden.FadedGenes),
                        made * (worth.Core + worth.Hub - core - hub));
                    break;
                }
                case BlobKind.Growth:
                {
                    double made = motes * Garden.ValueOf(n) * comet;
                    var (odds, worth) = GrowthWalk(garden, n, takes);
                    growth = Add(growth, made, made * odds, made * (worth - odds));
                    break;
                }
                case BlobKind.Buff:
                    buffs = Add(buffs, motes, motes * BuffUsed(garden, n), 0);
                    break;
            }
        }
        return new MotePaths(genes, growth, buffs);
    }

    static MoteFlow Add(MoteFlow flow, double made, double reaching, double amplified) =>
        new(flow.Made + made, flow.Reaching + reaching, flow.Amplified + Math.Max(0, amplified));

    // ==== GROWTH ==== \\

    // What a growth mote leaving this grove is worth where a part takes it in, on average (an Amplifier's doubling
    // weighed in): the mote's walk as odds, as for genes (GardenStats' Walk), but every part on the way may take it, at
    // its chance now (Garden.GrowthTakes: always while something forms in it, AbsorbChance with room to start
    // something). Growth motes go BlobMaxHops links (the labs' reach milestone is theirs alone).
    public static double GrowthTaken(Garden garden, PlantNode grove) => GrowthWalk(garden, grove, garden.GrowthTakes()).Worth;

    // The same, as the chance it's taken (Odds) and its worth there (Worth: the odds, an Amplifier's doubling weighed in).
    static (double Odds, double Worth) GrowthWalk(Garden garden, PlantNode grove, Func<PlantNode, double> takes)
    {
        var (amplifyChance, amplifiedWorth) = garden.Amplify;
        // The worth of being at a part, having come from another (null: still at the grove), and whether amplified
        // (an amplified mote's worth is its odds times amplifiedWorth).
        var now = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double> { [(grove, null, false)] = 1 };
        var next = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double>();
        double odds = 0, worthTaken = 0;
        for (int hop = 0; hop < Tuning.BlobMaxHops && now.Count > 0; hop++)
        {
            next.Clear();
            foreach (var ((at, from, amplified), worth) in now)
            {
                if (garden.SmartAt(at, BlobKind.Growth))
                {
                    Spread(at, from, amplified, worth * garden.SmartChance, smart: true);
                    Spread(at, from, amplified, worth * (1 - garden.SmartChance), smart: false);
                }
                else Spread(at, from, amplified, worth, smart: false);
            }
            (now, next) = (next, now);
        }
        return (odds, worthTaken);

        void Spread(PlantNode at, PlantNode? from, bool amplified, double worth, bool smart)
        {
            if (worth <= 0) return;
            int options = 0;
            foreach (var branch in at.Branches) if (garden.Wanders(at, branch, BlobKind.Growth, smart)) options++;
            if (at.Parent is { } parent && garden.Wanders(at, parent, BlobKind.Growth, smart)) options++;
            if (options == 0) return; // (walled in: it fades)
            var skip = options > 1 && from != null && garden.Wanders(at, from, BlobKind.Growth, smart) ? from : null;
            double each = worth / (skip != null ? options - 1 : options);
            void Go(PlantNode to)
            {
                if (to == skip || !garden.Wanders(at, to, BlobKind.Growth, smart)) return;
                // (As Garden.Walk: taken in first, then an Amplifier may amplify what passes on.)
                double chance = takes(to);
                worthTaken += each * chance;
                odds += amplified ? each * chance / amplifiedWorth : each * chance;
                double on = each * (1 - chance);
                if (on <= 0) return;
                if (!amplified && to.Spec.DoublesBlobs && amplifyChance > 0)
                {
                    Add((to, at, true), on * amplifyChance * amplifiedWorth);
                    Add((to, at, false), on * (1 - amplifyChance));
                }
                else Add((to, at, amplified), on);
            }
            foreach (var branch in at.Branches) Go(branch);
            if (at.Parent != null) Go(at.Parent);
        }

        void Add((PlantNode, PlantNode?, bool) key, double worth) => next[key] = next.GetValueOrDefault(key) + worth;
    }

    // ==== BUFFS ==== \\

    // The chance a buff mote leaving this Buffer (or glow fruit) is used, as Garden.SendBuff walks it, as odds: a glow's
    // starts on the part it hangs from; it wanders BufferReach links, BufferAmplifiedReach more once it has passed an
    // Amplifier, and the first part that takes it (Garden.TakesBuff: one that uses buffs, with less than
    // BuffRefreshSeconds of one left) uses it up.
    public static double BuffUsed(Garden garden, PlantNode from)
    {
        static bool Takes(PlantNode part) => part.Spec.TakesBuffs && part.Buff < Tuning.BuffRefreshSeconds;
        var start = from;
        if (from.Spec.IsFruit && from.Parent is { } parent)
        {
            if (Takes(parent)) return 1;
            start = parent;
        }
        var now = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double> { [(start, null, false)] = 1 };
        var next = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double>();
        double used = 0;
        for (int hop = 0; hop < Tuning.BufferReach + Tuning.BufferAmplifiedReach && now.Count > 0; hop++)
        {
            next.Clear();
            foreach (var ((at, came, amplified), odds) in now)
            {
                if (!amplified && hop >= Tuning.BufferReach) continue; // (out of reach: it fades)
                if (garden.SmartAt(at, BlobKind.Buff))
                {
                    Spread(at, came, amplified, odds * garden.SmartChance, smart: true);
                    Spread(at, came, amplified, odds * (1 - garden.SmartChance), smart: false);
                }
                else Spread(at, came, amplified, odds, smart: false);
            }
            (now, next) = (next, now);
        }
        return used;

        void Spread(PlantNode at, PlantNode? came, bool amplified, double odds, bool smart)
        {
            if (odds <= 0) return;
            int options = 0;
            foreach (var branch in at.Branches) if (garden.Wanders(at, branch, BlobKind.Buff, smart)) options++;
            if (at.Parent is { } parent && garden.Wanders(at, parent, BlobKind.Buff, smart)) options++;
            if (options == 0) return;
            var skip = options > 1 && came != null && garden.Wanders(at, came, BlobKind.Buff, smart) ? came : null;
            double each = odds / (skip != null ? options - 1 : options);
            void Go(PlantNode to)
            {
                if (to == skip || !garden.Wanders(at, to, BlobKind.Buff, smart)) return;
                if (Takes(to))
                {
                    used += each;
                    return;
                }
                var key = (to, at, amplified || to.Spec.DoublesBlobs);
                next[key] = next.GetValueOrDefault(key) + each;
            }
            foreach (var branch in at.Branches) Go(branch);
            if (at.Parent != null) Go(at.Parent);
        }
    }
}

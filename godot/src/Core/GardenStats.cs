namespace SpaceGarden.Core;

// What the garden card tells a player tending the garden (DESIGN.md, Information display): a snapshot of its power,
// its caps, its flowers, what's forming, its genes to spend and how fast more reach the core. Worked out from the
// garden as it is now; it changes nothing. Seedlings counts the seedlings growing, and SeedlingPower and SeedlingStore
// sum their power and stores (kept apart from PowerHeld and PowerStore: their power goes to their evolutions).
// Made against used (Jeremy, Dec 3, from the beta: there was no overall growth figure, and the gene rate was only in
// Expansions), per growth hour, on average, now. Genes made are what the labs' blobs carry as they leave (the lab cards'
// Genes, summed); genes used are those that reach the core (GenesPerHour, with the faded share from the labs' Hub
// milestones) and the Hub. Growth is counted in basic growth blobs (one of BlobGrowth; a Lumber Grove's are worth
// less): made is what the groves send, used what parts take in (GrowthTaken). The rest fades on the way. An Amplifier's
// doubling counts in used, so used can top made. (A Comet Bloom's mixed burst is left out, as in the gene rate.)
public sealed record GardenStats(
    float PowerHeld, float PowerStore, float Production, float Upkeep, float FullProduction, float FullUpkeep,
    int Stems, int Generators, int Groves, int Labs, int CoreLinksUsed, Capacity Capacity,
    int Fruit, int FruitRoom, IReadOnlyDictionary<NodeKind, int> BudsForming,
    double Genes, double GeneBalance, double GenesPerHour, Upgrade? Cheapest, int WildFlowers = 0,
    int Seedlings = 0, float SeedlingPower = 0, float SeedlingStore = 0,
    double GenesMadePerHour = 0, double GenesUsedPerHour = 0, double GrowthMadePerHour = 0, double GrowthUsedPerHour = 0)
{
    public float PowerFill => PowerStore > 0 ? PowerHeld / PowerStore : 0;

    // The share of what's made that's lost on the way, 0 to 1 (Jeremy, Dec 4: the readout shows the waste). Null with
    // nothing made. Never under 0: an Amplifier's doubling can put more to use than was sent, which loses nothing.
    public double? GenesLost => LostShare(GenesMadePerHour, GenesUsedPerHour);
    public double? GrowthLost => LostShare(GrowthMadePerHour, GrowthUsedPerHour);
    public static double? LostShare(double made, double used) => made > 0 ? Math.Clamp(1 - used / made, 0, 1) : null;

    // The garden costs more when full than it can make when full, so it can't stay full: it settles lower, its far
    // flowers lowest and working slowest. (Production and upkeep now both follow the fills, so they always meet.)
    public bool Overloaded => FullUpkeep > FullProduction;

    // Genes the balance still lacks for the cheapest next upgrade, and how long they take at the current rate, in
    // growth seconds (null: every upgrade bought, or no genes on their way; 0: it can be bought now).
    public double GenesToNext => Cheapest is { } next ? Math.Max(0, next.Cost - GeneBalance) : 0;
    public double? SecondsToNext => Cheapest == null ? null : GenesToNext <= 0 ? 0
        : GenesPerHour <= 0 ? null : GenesToNext / GenesPerHour * 3600;

    public static GardenStats Of(Garden garden)
    {
        // Per second. A full core or generator makes nothing just then, but counts at its full rate, as on its card.
        var (_, upkeep) = garden.PowerBalance();
        float production = garden.Nodes.Sum(Garden.ShownProductionPerSecond);
        var (fullProduction, fullUpkeep) = garden.FullPowerBalance();
        float held = 0, store = 0;
        int stems = 0, generators = 0, groves = 0, labs = 0, fruit = 0, fruitRoom = 0;
        int seedlings = 0;
        float seedlingPower = 0, seedlingStore = 0;
        double genesPerHour = 0, genesMade = 0, hubGenes = 0, growthMade = 0, growthUsed = 0;
        var takes = garden.GrowthTakes();
        bool hubCatches = garden.Nodes.Any(n => n.IsHub && garden.CatchesGenes(n));
        var buds = new Dictionary<NodeKind, int>();
        foreach (var n in garden.Nodes)
        {
            if (n.Spec.IsFruit)
            {
                fruit++;
                continue;
            }
            if (n.IsSeedling)
            {
                seedlings++;
                seedlingPower += n.Power;
                seedlingStore += n.Store;
            }
            if (n.HoldsGardenPower) // (a seedling's power goes to its evolution: counted apart)
            {
                held += n.Power;
                store += Garden.PowerCap(n); // (an Ember's falls as it dims)
            }
            fruitRoom += n.MaxFruits;
            if (n.FormingBud) buds[n.Forming!.Value] = buds.GetValueOrDefault(n.Forming!.Value) + 1;
            switch (n.Spec.Kind)
            {
                case NodeKind.Grove: groves++; break;
                case NodeKind.Lab: labs++; break;
            }
            // By the slot it takes: a Tendril or Big Stem counts as a stem, a Pulsar, Twin Star or Ember as a generator.
            switch (Garden.SlotOf(n.Spec.Kind))
            {
                case NodeKind.Stem: stems++; break;
                case NodeKind.Generator: generators++; break;
            }
            // Wild labs (a Wild Lab, Lichen) send genes too; a Lumber Grove or a Seed Pod growth.
            if (n.Spec.Sends == BlobKind.Genes)
            {
                double made = Garden.BlobsPerHour(n) * Tuning.BlobGenes * Garden.ValueOf(n) * Comet(garden);
                var worth = GeneWorth(garden, n); // (one walk for both: as GenesPerHourFrom, and the Hub's share)
                genesMade += made;
                genesPerHour += made * (worth.Core + worth.Faded * garden.FadedGenes);
                if (hubCatches) hubGenes += made * worth.Hub;
            }
            else if (n.Spec.Sends == BlobKind.Growth)
            {
                double made = Garden.BlobsPerHour(n) * Garden.ValueOf(n) * Comet(garden);
                if (made <= 0) continue;
                growthMade += made;
                growthUsed += made * GrowthTaken(garden, n, takes);
            }
        }
        return new GardenStats(held, store, production, upkeep, fullProduction, fullUpkeep, stems, generators, groves, labs,
            garden.Core.Branches.Count, garden.Caps, fruit, fruitRoom, buds, garden.Genes, garden.GeneBalance, genesPerHour,
            garden.Cheapest, garden.WildCount, seedlings, seedlingPower, seedlingStore,
            genesMade, genesPerHour + hubGenes, growthMade, growthUsed);
    }

    // The genes a lab gets to the core per growth hour, on average: the blobs it makes now, times what each brings the
    // core (the chance it finds it, more for an Amplifier's doubling on the way), twice while a Comet Bloom is active
    // (Jeremy, Nov 7: the real numbers, as deliveries count them).
    public static double GenesPerHourFrom(Garden garden, PlantNode lab)
    {
        // (With the lab's Hub milestones, the blobs that fade give the core a share too.)
        var worth = GeneWorth(garden, lab);
        double reach = worth.Core + worth.Faded * garden.FadedGenes;
        return Garden.BlobsPerHour(lab) * Tuning.BlobGenes * Garden.ValueOf(lab) * Comet(garden) * reach;
    }

    static double Comet(Garden garden) => garden.CometActive ? Tuning.CometBlobValue : 1;

    // ==== GROWTH TAKEN ==== \\

    // What a growth blob leaving this grove is worth where a part takes it in, on average (the chance it's taken, an
    // Amplifier's doubling weighed in): the blob's walk as odds, as for genes (Walk), but every part on the way may take
    // it, at its chance now (Garden.GrowthTakes: always while something forms in it, AbsorbChance with room to start
    // something). Growth blobs go BlobMaxHops links (the labs' reach milestone is theirs alone).
    public static double GrowthTaken(Garden garden, PlantNode grove) => GrowthTaken(garden, grove, garden.GrowthTakes());

    static double GrowthTaken(Garden garden, PlantNode grove, Func<PlantNode, double> takes)
    {
        var (amplifyChance, amplifiedWorth) = garden.Amplify;
        // The worth of being at a part, having come from another (null: still at the grove), and whether amplified.
        var now = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double> { [(grove, null, false)] = 1 };
        var next = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double>();
        double taken = 0;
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
        return taken;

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
                taken += each * chance;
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

    // The chance a gene blob leaving this lab finds the core before it fades (DESIGN.md, Economy, Blobs): the blob's
    // walk (Garden.Walk) followed exactly, as odds instead of dice. At each part it takes any link but the one it came
    // by (that one too at a dead end), each alike, for up to BlobMaxHops links; never onto a Resistor, and with Smart
    // Particles, at their chance, never into a dead end but the core (see Garden.Wanders). Depends only on the plant's
    // shape (and the evolutions bloomed).
    public static double GeneReach(Garden garden, PlantNode lab) => GeneReaches(garden, lab).Core;

    // The genes the Hub catches per growth hour, on average (all the labs' blobs, times the chance each finds the Hub
    // first: GeneReaches), for when its next point comes (Jeremy, Nov 3).
    public static double HubGenesPerHour(Garden garden)
    {
        if (!garden.Nodes.Any(n => n.IsHub && garden.CatchesGenes(n))) return 0;
        return garden.Nodes.Where(n => n.Spec.Sends == BlobKind.Genes)
            .Sum(lab => Garden.BlobsPerHour(lab) * Tuning.BlobGenes * Garden.ValueOf(lab) * Comet(garden) * GeneWorth(garden, lab).Hub);
    }

    // The chances a gene blob leaving this lab ends at the core, and at a Hub (one catching genes), as GeneReach.
    public static (double Core, double Hub) GeneReaches(Garden garden, PlantNode lab)
    {
        var walk = Walk(garden, lab);
        return (walk.Core, walk.Hub);
    }

    // What a gene blob leaving this lab is worth, on average, at the core, at a Hub, and where it fades: the chances, each
    // weighted by an Amplifier's doubling (or tripling) where the blob passed one first.
    public static (double Core, double Hub, double Faded) GeneWorth(Garden garden, PlantNode lab)
    {
        var walk = Walk(garden, lab);
        return (walk.CoreWorth, walk.HubWorth, walk.FadedWorth);
    }

    // The blob's walk as odds (see GeneReach), keeping apart the blobs an Amplifier has amplified (Garden.Walk: the
    // first Amplifier that comes up amplifies it, once at most): their odds are kept as worth, times what amplifying gave.
    static (double Core, double Hub, double CoreWorth, double HubWorth, double FadedWorth) Walk(Garden garden, PlantNode lab)
    {
        var core = garden.Core;
        if (lab == core) return (1, 0, 1, 0, 0);
        var (amplifyChance, amplifiedWorth) = garden.Amplify;
        // The odds of being at a part, having come from another (null: still at the lab), and whether it was amplified
        // (its odds then weighted by its worth), after each hop.
        var now = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double> { [(lab, null, false)] = 1 };
        var next = new Dictionary<(PlantNode At, PlantNode? From, bool Amplified), double>();
        double reached = 0, caught = 0, reachedWorth = 0, caughtWorth = 0, fadedWorth = 0;
        int hops = (int)MathF.Round(Tuning.BlobMaxHops * lab.Boost.Reach); // (further with the labs' Hub milestone)
        for (int hop = 0; hop < hops && now.Count > 0; hop++)
        {
            next.Clear();
            foreach (var ((at, from, amplified), odds) in now)
            {
                // Smart Particles steer SmartChance of the steps where they can; the rest go as before.
                if (garden.SmartAt(at, BlobKind.Genes))
                {
                    Spread(at, from, amplified, odds * garden.SmartChance, smart: true);
                    Spread(at, from, amplified, odds * (1 - garden.SmartChance), smart: false);
                }
                else Spread(at, from, amplified, odds, smart: false);
            }
            (now, next) = (next, now);
        }
        foreach (var odds in now.Values) fadedWorth += odds; // (out of steps)
        return (reached, caught, reachedWorth, caughtWorth, fadedWorth);

        // These odds of being at a part, having come from another, spread over its next links.
        void Spread(PlantNode at, PlantNode? from, bool amplified, double odds, bool smart)
        {
            if (odds <= 0) return;
            int options = 0; // the links it could take
            foreach (var branch in at.Branches) if (garden.Wanders(at, branch, BlobKind.Genes, smart)) options++;
            if (at.Parent is { } parent && garden.Wanders(at, parent, BlobKind.Genes, smart)) options++;
            if (options == 0)
            {
                fadedWorth += odds; // (walled in)
                return;
            }
            // (As Garden.StepFrom: the way it came is skipped when there's another, if it's an option at all.)
            var skip = options > 1 && from != null && garden.Wanders(at, from, BlobKind.Genes, smart) ? from : null;
            double each = odds / (skip != null ? options - 1 : options);
            void Go(PlantNode to)
            {
                if (to == skip || !garden.Wanders(at, to, BlobKind.Genes, smart)) return;
                // (Amplified odds are worth: the chance itself is their share of a plain blob's.)
                double chance = amplified ? each / amplifiedWorth : each;
                // (The Hub keeps what it catches, until every path is complete: then blobs pass through it.)
                if (to == core) { reached += chance; reachedWorth += each; }
                else if (garden.CatchesGenes(to)) { caught += chance; caughtWorth += each; } // (a Hub)
                else if (!amplified && to.Spec.DoublesBlobs && amplifyChance > 0)
                {
                    // An Amplifier amplifies its chance of the blobs that reach it unamplified.
                    Add((to, at, true), each * amplifyChance * amplifiedWorth);
                    Add((to, at, false), each * (1 - amplifyChance));
                }
                else Add((to, at, amplified), each);
            }
            foreach (var branch in at.Branches) Go(branch);
            if (at.Parent != null) Go(at.Parent);
        }

        void Add((PlantNode, PlantNode?, bool) key, double odds) => next[key] = next.GetValueOrDefault(key) + odds;
    }
}

// What a part's card shows (DESIGN.md, Information display): its power against its store, and its rates now (they
// follow its fill), per growth second or hour; Sends is how fast it can send power on. Makes, Sends and Upkeep are
// power a second; GrowthBlobsPerHour is a grove's growth blobs, GenesPerHour the genes a lab's blobs carry as they
// leave (production, not what reaches the core: see GardenStats.GeneReach). Links counts the parent's, against
// MaxLinks (the core's is Capacity.CoreLinks). Forming is the fruit or bud forming in it, if any, and how far along
// it is, 0-1. A full core or generator makes nothing, so its card shows Makes at its full rate instead. A seedling's
// Evolution is the one chosen, if any (its Store is then the evolution's target). Store is the most it can hold now
// (Garden.PowerCap: an Ember's falls as it dims; Jeremy, Nov 3).
public sealed record NodeStats(
    float Power, float Store, float Makes, float Sends, float Upkeep, float GrowthBlobsPerHour, float GenesPerHour,
    int Links, int MaxLinks, NodeKind? Forming, float FormingProgress, Evolution? Evolution = null)
{
    public static NodeStats Of(PlantNode node)
    {
        var spec = node.Spec;
        float blobs = Garden.BlobsPerHour(node);
        float progress = node.Forming is { } kind
            ? Math.Clamp(node.Growth / (NodeSpecs.All[kind].IsFruit ? Tuning.FruitGrowth : Tuning.BudGrowth), 0, 1)
            : 0;
        return new NodeStats(node.Power, Garden.PowerCap(node),
            Garden.ShownProductionPerSecond(node), spec.IsFruit ? 0 : Garden.SendsPerSecond(node),
            Garden.UpkeepPerSecond(node),
            spec.Sends == BlobKind.Growth ? blobs : 0, spec.Sends == BlobKind.Genes ? blobs * Tuning.BlobGenes * Garden.ValueOf(node) : 0,
            node.Links, node.MaxLinks, node.Forming, progress, node.Evolution);
    }
}

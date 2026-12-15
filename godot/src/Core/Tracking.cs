using System.Text.Json.Serialization;
using System.Globalization;
using System.Text;

namespace SpaceGarden.Core;

// What the garden remembers of its own life (DESIGN.md, Step 4: information and tracking): a few lifetime totals,
// four time series (History), and the Almanac's journal of moments. Garden keeps it up to date as it grows, a catch-up
// too; it changes nothing in the garden. Times are the garden's age: growth seconds it has lived, so they follow the
// growth speed and a catch-up's cap, as everything else in the rules does.
public sealed class Tracking
{
    // ==== TOTALS ==== \\

    // Growth seconds the garden has lived.
    public double Age;
    // Parts grown over its life, by kind (the first stem, passive growth, the player's buds and fruit; not the core).
    public readonly Dictionary<NodeKind, int> Grown = new();
    // Parts cut off by pruning (an undone prune doesn't count), and passive buds started by growth blobs.
    public int Pruned, PassiveBuds;
    // The most parts the garden has had at once (for the Almanac's milestones).
    public int MostParts;
    // The garden's size: the most main nodes (parts that aren't fruit, the core among them) it has had at once.
    // Pruning never lowers it. The shaping tools come by it (DESIGN.md, Upgrade tracks; see Garden.GainTools).
    public int MostMainNodes;

    public int PartsGrown => Grown.Values.Sum();

    public readonly History History = new();
    public readonly List<JournalEntry> Journal = new();
    // The firsts already logged, so each is logged once ("grew:Grove", "passive", "placed:Pot"). The journal favours the
    // garden's own moments; of the player's doings only the first of each shaping tool is one.
    public readonly HashSet<string> Firsts = new();

    // Logs a moment now.
    public void Log(JournalKind kind, string text) => Journal.Add(new JournalEntry(Age, kind, text));

    // Logs a first, once.
    public void First(string key, string text)
    {
        if (Firsts.Add(key)) Log(JournalKind.First, text);
    }

    // The garden reached these many parts at once (a part count milestone in the Almanac, the first time).
    public static readonly int[] PartMilestones = [25, 50, 100, 200, 300, 400, 500];

    // The kinds the garden has grown, each with the age it first grew at (the core: its planting). The Almanac's
    // Codex lists only these (DESIGN.md, Step 5: a kind is discovered the first time it grows).
    public readonly Dictionary<NodeKind, double> Discovered = new();
    // Wild flowers whose own life cycle ended them, by kind (an Ember burned out, a Comet Bloom withered).
    public readonly Dictionary<NodeKind, int> EndedCount = new();
    // The crawler types the garden has seen born, each with the age the first was (step 7f): the Codex's Crawlers.
    public readonly Dictionary<CrawlerKind, double> CrawlersFound = new();

    // A part grew (not loaded): counts it, and logs its kind's first (a wild flower's as its discovery; not fruit's:
    // Jeremy, Nov 3) and any part count reached for the first time.
    internal void Grew(NodeSpec spec, int parts)
    {
        Grown[spec.Kind] = Grown.GetValueOrDefault(spec.Kind) + 1;
        bool found = Discovered.TryAdd(spec.Kind, Age);
        if (spec.IsWild)
        {
            if (found) Log(JournalKind.Discovery, $"Wildflower discovered: {spec.Name}");
        }
        else if (spec.Kind == NodeKind.Hub) First("grew:Hub", "First Hub grown");
        else if (!spec.IsFruit) First($"grew:{spec.Kind}", $"First {spec.ProseName} emerged");
        if (parts <= MostParts) return;
        foreach (var milestone in PartMilestones)
            if (MostParts < milestone && parts >= milestone) Log(JournalKind.Milestone, $"The garden reached {milestone} parts");
        MostParts = parts;
    }

    // The garden has this many main nodes now (not loaded): its size rises if that's a new most.
    internal void Reached(int mainNodes) => MostMainNodes = Math.Max(MostMainNodes, mainNodes);

    // A wild flower's life cycle ended it: "An Ember burned out", "A Comet Bloom withered".
    internal void Ended(NodeSpec spec)
    {
        EndedCount[spec.Kind] = EndedCount.GetValueOrDefault(spec.Kind) + 1;
        Log(JournalKind.Ended, $"{Article(spec.Name)} {spec.Name} {EndedVerb(spec)}");
    }

    // A crawler was born (step 7f): its type's first is a journal moment ("First crawler born", "First Shaman born")
    // and its Codex entry.
    internal void CrawlerBorn(CrawlerType type)
    {
        if (CrawlersFound.TryAdd(type.Kind, Age)) First($"born:{type.Kind}", $"First {type.Name} born");
    }

    public static string EndedVerb(NodeSpec spec) => spec.Kind == NodeKind.Ember ? "burned out" : "withered";

    // "A" or "An" before a name.
    public static string Article(string name) => "AEIOU".Contains(name[0]) ? "An" : "A";

    // ==== PLAYTEST LOG ==== \\
    // A balancing aid (Jeremy, Nov 4, after the first playtest), exported beside the journal and never shown in the game:
    // what the player did and what the garden went through, as the pacing run reports it. Events: every purchase and Hub
    // level, the game hidden and shown, Bloomlings from emerging to bloom, every prune, the garden starving and
    // recovering. Snapshots: the garden as each hour of its age ends (see Garden.SnapshotNow).

    public readonly List<LogEntry> Events = new();
    public readonly List<Snapshot> Snapshots = new();
    // The flowers bloomed from Bloomlings (by part id), so a prune can tell them from wild ones grown passively.
    public readonly HashSet<int> BloomedIds = new();
    // Each Bloomling growing (by part id): when it emerged, the garden's stored power then, and the lowest since.
    public readonly Dictionary<int, BloomlingWatch> Bloomlings = new();
    // Since when the garden has been starving (its labs low on power), if it is.
    public double? StarvingSince;

    // Logs a playtest event now.
    public void Event(string kind, string text) => Events.Add(new LogEntry(Age, kind, text));

    // A part's name with its article, lower case: "a lab", "an Ember".
    public static string Named(NodeSpec spec) =>
        $"{Article(spec.Name).ToLowerInvariant()} {spec.ProseName}";

    // ==== SAVES ==== \\

    public TrackingSave ToSave() => new(Age, new(Grown), Pruned, PassiveBuds, MostParts, History.ToSave(),
        Journal.ToList(), Firsts.ToList(), MostMainNodes, new(Discovered), new(EndedCount), Events.ToList(),
        Snapshots.ToList(), BloomedIds.ToList(), new(Bloomlings), StarvingSince,
        CrawlersFound.Count > 0 ? new(CrawlersFound) : null);

    public static Tracking FromSave(TrackingSave? save)
    {
        var tracking = new Tracking();
        if (save == null) return tracking;
        tracking.Age = save.Age;
        foreach (var (kind, count) in save.Grown) tracking.Grown[kind] = count;
        tracking.Pruned = save.Pruned;
        tracking.PassiveBuds = save.PassiveBuds;
        tracking.MostParts = save.MostParts;
        tracking.MostMainNodes = save.MostMainNodes;
        tracking.History.Load(save.History);
        // (The Lumber Grove is the Orchard since Dec 10, the 7g design: its old journal lines read the new name.)
        tracking.Journal.AddRange(save.Journal.Select(e => e.Text.Contains("Lumber Grove")
            ? e with { Text = e.Text.Replace("a Lumber Grove", "an Orchard").Replace("Lumber Grove", "Orchard") } : e)
            // (And the seedling is the Bloomling since Dec 15: its old lines, and its first, read the new name.)
            .Select(e => e.Text.Contains("seedling", StringComparison.OrdinalIgnoreCase) ? e with { Text = Bloomling(e.Text) } : e));
        tracking.Firsts.UnionWith(save.Firsts.Select(key => key == "grew:Seedling" ? "grew:Bloomling" : key));
        // A save from before step 5d has no discoveries: the kinds it grew count as found at its start.
        if (save.Discovered != null) foreach (var (kind, age) in save.Discovered) tracking.Discovered[kind] = age;
        else foreach (var kind in save.Grown.Keys.Append(NodeKind.Core)) tracking.Discovered[kind] = 0;
        foreach (var (kind, count) in save.Ended ?? []) tracking.EndedCount[kind] = count;
        // (The playtest log since Nov 4.)
        tracking.Events.AddRange((save.Events ?? []).Select(e => e.Kind == "Seedling" ? e with { Kind = "Bloomling" } : e));
        tracking.Snapshots.AddRange(save.Snapshots ?? []);
        tracking.BloomedIds.UnionWith(save.BloomedIds ?? []);
        foreach (var (id, watch) in save.Bloomlings ?? []) tracking.Bloomlings[id] = watch;
        tracking.StarvingSince = save.StarvingSince;
        // (Crawler types found since step 7f; an older save's crawlers are found as it loads: see Garden.FromSave.)
        foreach (var (kind, age) in save.CrawlersFound ?? []) tracking.CrawlersFound[kind] = age;
        return tracking;
    }

    // A line from before the Bloomling rename (Dec 15) with the new name: "First seedling emerged" reads "First Bloomling
    // emerged".
    static string Bloomling(string text) => text.Replace("seedling", "Bloomling").Replace("Seedling", "Bloomling");

    // ==== EXPORT ==== \\
    // A debug aid (the Developer menu, --export): plain CSV, which any spreadsheet opens. Ages in hours, to chart.

    // Every sample, oldest first, with its tier.
    public string HistoryCsv()
    {
        var csv = new StringBuilder("tier,start_hours,seconds,power,gen_per_s,drain_per_s,genes\n");
        void Tier(string name, IEnumerable<Sample> samples)
        {
            foreach (var s in samples)
                csv.Append(Invariant($"{name},{s.Start / 3600:0.####},{s.Seconds:0.###},{s.Power:0.##},{s.Gen:0.###},{s.Drain:0.###},{s.Genes:0.##}\n"));
        }
        Tier("day", History.Days);
        Tier("hour", History.Hours);
        Tier("minute", History.Minutes);
        return csv.ToString();
    }

    // The lifetime totals, one per row (genes and upgrades bought are the garden's own: see Garden.Genes, Garden.Buy).
    public string TotalsCsv(Garden garden)
    {
        var csv = new StringBuilder("total,value\n");
        void Row(string name, double value) => csv.Append(Invariant($"{name},{value:0.##}\n"));
        Row("age_hours", Age / 3600);
        Row("genes_earned", garden.Genes);
        Row("gene_balance", garden.GeneBalance);
        Row("parts_grown", PartsGrown);
        Row("parts_pruned", Pruned);
        Row("passive_buds", PassiveBuds);
        Row("upgrades_bought", garden.Bought);
        Row("stems_bought", garden.StemsBought);
        Row("generators_bought", garden.GeneratorsBought);
        Row("core_bought", garden.CoreBought);
        Row("parts_now", garden.Nodes.Count);
        Row("most_main_nodes", MostMainNodes);
        Row("wild_flowers_now", garden.WildCount);
        Row("wild_flower_limit", garden.Capacity.WildFlowers);
        Row("kinds_discovered", Discovered.Count);
        Row("wild_flowers_ended", EndedCount.Values.Sum());
        Row("evolutions_chosen", garden.Evolved.Count);
        Row("bloomlings_bloomed", garden.Blooms);
        Row("bloomling_slots", garden.Capacity.Bloomlings);
        Row("hub_genes", garden.HubGenes);
        Row("hub_points_earned", garden.HubPointsEarned);
        Row("hub_levels", garden.HubLevelsBought);
        Row("hub_points_unspent", garden.HubPoints);
        foreach (var path in garden.HubLevels.Where(l => l.Value > 0).OrderBy(l => l.Key.ToString()))
            Row($"hub_level_{path.Key.ToString().ToLowerInvariant()}", path.Value);
        // The wildflowers growing now, by kind.
        foreach (var kind in garden.Nodes.Where(n => n.Spec.IsWild).GroupBy(n => n.Spec.Kind).OrderBy(g => g.Key.ToString()))
            Row($"wild_now_{kind.Key.ToString().ToLowerInvariant()}", kind.Count());
        foreach (var kind in Enum.GetValues<NodeKind>())
            if (Grown.TryGetValue(kind, out var count)) Row($"grown_{kind.ToString().ToLowerInvariant()}", count);
        // The crawlers (step 7f): those alive, born and lost, what their jobs did, and the wisdom.
        var colony = garden.Colony;
        Row("crawlers_now", colony.Crawlers.Count);
        foreach (var kind in Enum.GetValues<CrawlerKind>())
            Row($"crawlers_now_{kind.ToString().ToLowerInvariant()}", colony.Crawlers.Count(c => c.Type.Kind == kind));
        Row("crawlers_born", colony.Born);
        Row("crawlers_bred", colony.Bred);
        Row("crawlers_died", colony.Died);
        foreach (var cause in Enum.GetValues<DeathCause>())
            Row($"crawlers_{cause.ToString().ToLowerInvariant()}", colony.Deaths.GetValueOrDefault(cause));
        Row("berries_eaten", colony.Eaten);
        Row("notes_carried", colony.Researched);
        Row("crawler_genes", colony.GenesCarried);
        Row("watts_carried", colony.Powered);
        Row("crawler_power", colony.PowerCarried);
        Row("dances", colony.Danced);
        Row("dance_power", colony.DancePower);
        Row("tends", colony.Tended);
        Row("blessings", colony.Blessings);
        Row("shaman_buffs", colony.ShamanBuffs);
        Row("executions", colony.Executions);
        Row("wisdom", colony.Wisdom);
        Row("wisdom_earned", colony.WisdomEarned);
        Row("wisdom_spent", colony.Skills.Spent);
        Row("skills_learned", colony.Skills.Bought);
        Row("jobs_learned", colony.Learned.Count);
        return csv.ToString();
    }

    // The playtest log's events, as the journal.
    public string EventsCsv()
    {
        var csv = new StringBuilder("age_hours,day,time,kind,text\n");
        foreach (var e in Events)
            csv.Append(Invariant($"{e.Age / 3600:0.####},{DayOf(e.Age)},{ClockOf(e.Age)},{e.Kind},\"{e.Text.Replace("\"", "\"\"")}\"\n"));
        return csv.ToString();
    }

    // The playtest log's hourly snapshots.
    public string SnapshotsCsv()
    {
        var csv = new StringBuilder("age_hours,genes,gene_balance,hub_genes,hub_points_unspent,parts,main_parts,stems,stem_cap,"
            + "generators,generator_cap,labs,groves,core_links,core_link_cap,wild,wild_limit,lab_fill,stored_power,"
            + "full_gen_per_s,full_drain_per_s,homes,crawlers,crawlers_born,crawlers_died,berries_eaten,crawler_genes,"
            + "crawler_power,wisdom,wisdom_earned,skills_learned\n");
        foreach (var s in Snapshots)
            csv.Append(Invariant($"{s.Age / 3600:0.##},{s.Genes:0},{s.Balance:0},{s.HubGenes:0},{s.HubPoints},{s.Parts},{s.MainParts},")
                + Invariant($"{s.Stems},{s.StemCap},{s.Generators},{s.GeneratorCap},{s.Labs},{s.Groves},{s.CoreLinks},{s.CoreLinkCap},")
                + Invariant($"{s.Wild},{s.WildLimit},{s.LabFill:0.###},{s.Stored:0},{s.FullGen:0.##},{s.FullDrain:0.##},")
                + Invariant($"{s.Homes},{s.Crawlers},{s.Born},{s.Died},{s.Eaten},{s.CrawlerGenes:0},{s.CrawlerPower:0},")
                + Invariant($"{s.Wisdom:0},{s.WisdomEarned:0},{s.Skills}\n"));
        return csv.ToString();
    }

    public string JournalCsv()
    {
        var csv = new StringBuilder("age_hours,day,time,kind,text\n");
        foreach (var e in Journal)
            csv.Append(Invariant($"{e.Age / 3600:0.####},{DayOf(e.Age)},{ClockOf(e.Age)},{e.Kind},\"{e.Text.Replace("\"", "\"\"")}\"\n"));
        return csv.ToString();
    }

    static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    // The Almanac's calendar: the day of the garden's life an age falls on (from Day 1), and the time on that day.
    public static int DayOf(double age) => (int)Math.Floor(age / History.Day) + 1;

    public static string ClockOf(double age)
    {
        int minutes = (int)Math.Floor(age % History.Day / 60);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    // A garden age, short: "0m", "12m", "4h 12m", "3d 4h".
    public static string AgeText(double seconds)
    {
        double minutes = Math.Floor(seconds / 60);
        if (minutes < 60) return $"{minutes:0}m";
        double hours = Math.Floor(minutes / 60);
        if (hours < 24) return $"{hours:0}h {minutes % 60:0}m";
        return $"{Math.Floor(hours / 24):0}d {hours % 24:0}h";
    }
}

// Unlock is the old unlock track's (before step 5b), kept so older journals still read; Purchase is a core link or the
// Hub bought, Tool a shaping tool gained from the garden's size; Discovery a wild flower kind's first appearance, Ended
// a wild flower whose life cycle ended it (step 5d); Chosen and Bloomed an evolution chosen for a Bloomling, and its
// Bloomling bloomed (step 5c); Learned a node of the crawlers' skill map bought (step 7d).
public enum JournalKind { Planted, First, Unlock, Milestone, Purchase, Tool, Discovery, Ended, Chosen, Bloomed, Respec, Learned }

// One moment in the Almanac: when (the garden's age), what sort, and what happened.
public sealed record JournalEntry(double Age, JournalKind Kind, string Text);

// One stretch of the garden's history: from Start (garden age) for Seconds, the stored power (the parts', fruit
// aside, as the garden card's Power) and Gen and Drain (per growth second) on average over it, and the genes that
// reached the core in it.
public readonly record struct Sample(double Start, double Seconds, float Power, float Gen, float Drain, double Genes);

// The four time series, tiered (DESIGN.md, Step 4): a sample a minute for the last day, an hour for the last month, a
// day beyond that. As minutes pass a day old they're rolled up, a whole hour at a time, into one hour's sample, and
// hours a month old into days. Fed once per economy step with sums the step works out anyway, so a three-day catch-up
// costs a few thousand samples and nothing per part.
public sealed class History
{
    public const double Minute = 60, Hour = 3600, Day = 86400;
    public const double MinuteSpan = Day, HourSpan = 30 * Day;

    public readonly List<Sample> Minutes = new(), Hours = new(), Days = new();

    // The minute being gathered: when it started, how long so far, and the time-weighted sums.
    double start, seconds, power, gen, drain, genes;

    // Every sample, oldest first.
    public IEnumerable<Sample> All => Days.Concat(Hours).Concat(Minutes);

    // Genes reached the core (during a step: they count in the minute it closes).
    public void AddGenes(double amount) => genes += amount;

    // One economy step of seconds ending at age, its stored power and rates as they stood. Closes the minute once
    // it's whole, then rolls up what has aged out of the finer tiers.
    public void Record(double age, double dt, float stored, float production, float upkeep)
    {
        if (seconds == 0) start = age - dt;
        seconds += dt;
        power += stored * dt;
        gen += production * dt;
        drain += upkeep * dt;
        if (seconds < Minute - 1e-6) return;
        Minutes.Add(new Sample(start, seconds, (float)(power / seconds), (float)(gen / seconds), (float)(drain / seconds), genes));
        seconds = power = gen = drain = genes = 0;
        RollUp(Minutes, Hours, Hour, age - MinuteSpan);
        RollUp(Hours, Days, Day, age - HourSpan);
    }

    // Folds the oldest samples into the coarser tier, a whole bucket (aligned to the garden's age) at a time, while
    // the bucket ended before keepAfter.
    static void RollUp(List<Sample> from, List<Sample> into, double bucket, double keepAfter)
    {
        int taken = 0;
        while (taken < from.Count)
        {
            double begins = Math.Floor(from[taken].Start / bucket) * bucket;
            if (begins + bucket > keepAfter + 1e-6) break;
            int end = taken;
            while (end < from.Count && from[end].Start < begins + bucket - 1e-6) end++;
            into.Add(Merge(from, taken, end));
            taken = end;
        }
        if (taken > 0) from.RemoveRange(0, taken);
    }

    // Samples [first, end) as one: the levels and rates averaged over their time, the genes summed.
    static Sample Merge(List<Sample> samples, int first, int end)
    {
        double seconds = 0, power = 0, gen = 0, drain = 0, genes = 0;
        for (int i = first; i < end; i++)
        {
            var s = samples[i];
            seconds += s.Seconds;
            power += s.Power * s.Seconds;
            gen += s.Gen * s.Seconds;
            drain += s.Drain * s.Seconds;
            genes += s.Genes;
        }
        return new Sample(samples[first].Start, seconds, (float)(power / seconds), (float)(gen / seconds),
            (float)(drain / seconds), genes);
    }

    public HistorySave ToSave() => new(Minutes.ToList(), Hours.ToList(), Days.ToList(),
        new Sample(start, seconds, (float)power, (float)gen, (float)drain, genes));

    internal void Load(HistorySave save)
    {
        Minutes.AddRange(save.Minutes);
        Hours.AddRange(save.Hours);
        Days.AddRange(save.Days);
        // The minute being gathered is saved with its sums, not its averages.
        (start, seconds, power, gen, drain, genes) = (save.Open.Start, save.Open.Seconds, save.Open.Power, save.Open.Gen,
            save.Open.Drain, save.Open.Genes);
    }
}

// What changed while the player was away (DESIGN.md, Step 4: "While you were away"): taken from the tracking and the
// journal between a Mark made before a catch-up and the garden after it.
// Highlighted are the lines to pick out (the wild flower kinds discovered), by index.
public sealed record AwayNote(double Seconds, IReadOnlyList<string> Lines, IReadOnlyList<int> Highlighted)
{
    // The journal's moments listed at most, the rest left to the Almanac.
    public const int MostMoments = 3;
    // A dip worth a line: stored power that fell below this share of what the garden held as the player left (not of
    // its store, which grows as it does: new parts start empty).
    public const float DipFill = 0.5f;

    public bool Any => Lines.Count > 0;

    public sealed record Mark(double Age, int JournalCount, Dictionary<NodeKind, int> Grown, double Genes, float Power,
        Dictionary<NodeKind, int> Ended, int HubPoints = 0, ColonyMark? Colony = null, bool GenesFull = false,
        bool HubFull = false);

    // The crawlers as the player left (step 7f): born and died so far (by cause), the genes they had carried, the wisdom
    // earned, and whether a skill was affordable then.
    public sealed record ColonyMark(int Born, Dictionary<DeathCause, int> Deaths, double GenesCarried, double WisdomEarned,
        bool SkillAffordable, bool WisdomFull = false);

    public static Mark MarkNow(Garden garden) =>
        new(garden.Tracking.Age, garden.Tracking.Journal.Count, new(garden.Tracking.Grown), garden.Genes,
            garden.Nodes.Where(n => n.HoldsGardenPower).Sum(n => n.Power), new(garden.Tracking.EndedCount),
            garden.HubPointsEarned,
            new(garden.Colony.Born, new(garden.Colony.Deaths), garden.Colony.GenesCarried, garden.Colony.WisdomEarned,
                garden.Colony.SkillAffordable, garden.Colony.Wisdom >= garden.Colony.WisdomCap),
            garden.GeneBalance >= garden.GeneCap, garden.HubPoints >= Tuning.HubPointCap);

    public static AwayNote Since(Garden garden, Mark mark)
    {
        var tracking = garden.Tracking;
        var lines = new List<string>();
        var highlighted = new List<int>();

        // Bloomlings bloomed first (step 5c): "A Bloomling bloomed: Second Path, now a Tendril."
        var bloomed = garden.Evolved.Where(e => e.Bloomed && e.BloomedAt >= mark.Age).OrderBy(e => e.BloomedAt)
            .Select(e => $"{e.Name}, now {Tracking.Article(Name(e.Spec.Becomes)).ToLowerInvariant()} {Name(e.Spec.Becomes)}")
            .ToList();
        if (bloomed.Count > 0) lines.Add($"{(bloomed.Count == 1 ? "A Bloomling" : $"{bloomed.Count} Bloomlings")} bloomed: {string.Join("; ", bloomed)}.");

        var grew = Enum.GetValues<NodeKind>()
            .Select(k => (Kind: k, Count: tracking.Grown.GetValueOrDefault(k) - mark.Grown.GetValueOrDefault(k)))
            .Where(g => g.Count > 0).ToList();
        // The new parts, by kind (fruit not among them), then the fruit, only how many (Jeremy, Nov 3).
        var basic = grew.Where(g => !NodeSpecs.All[g.Kind].IsWild && !NodeSpecs.All[g.Kind].IsFruit).ToList();
        int parts = basic.Sum(g => g.Count);
        if (parts > 0)
        {
            var kinds = basic.Select(g => Count(g.Count, NodeSpecs.All[g.Kind].ProseName)).ToList();
            lines.Add($"{(parts == 1 ? "A new part" : $"{parts} new parts")} grew: {List(kinds)}.");
        }
        int fruit = grew.Where(g => !NodeSpecs.All[g.Kind].IsWild && NodeSpecs.All[g.Kind].IsFruit).Sum(g => g.Count);
        if (fruit > 0) lines.Add(fruit == 1 ? "A fruit grew." : $"{fruit} fruits grew.");

        // The wild flowers that grew (by their names), each kind new to the garden on a line of its own, picked out;
        // then those whose life cycle ended them.
        var wild = grew.Where(g => NodeSpecs.All[g.Kind].IsWild).ToList();
        if (wild.Count > 0)
        {
            var names = wild.Select(g => g.Count == 1 ? $"{Article(g.Kind).ToLowerInvariant()} {Name(g.Kind)}"
                : $"{g.Count} {Name(g.Kind)}s").ToList();
            lines.Add($"Wildflowers grew: {List(names)}.");
        }
        foreach (var entry in tracking.Journal.Skip(mark.JournalCount).Where(e => e.Kind == JournalKind.Discovery))
        {
            highlighted.Add(lines.Count);
            lines.Add($"{entry.Text} (see the Codex).");
        }
        foreach (var kind in Enum.GetValues<NodeKind>())
        {
            int ended = tracking.EndedCount.GetValueOrDefault(kind) - mark.Ended.GetValueOrDefault(kind);
            if (ended <= 0) continue;
            var spec = NodeSpecs.All[kind];
            lines.Add(ended == 1 ? $"{Tracking.Article(spec.Name)} {spec.Name} {Tracking.EndedVerb(spec)}."
                : $"{ended} {spec.Name}s {Tracking.EndedVerb(spec)}.");
        }

        double genes = garden.Genes - mark.Genes;
        if (genes >= 1) lines.Add($"{genes:#,0} genes reached the core.");
        // A cap that filled while away (Jeremy, playtest 3, Dec 12): "Genes reached their limit after 2h 10m."
        if (Filled(garden.GenesFullAt, mark.GenesFull, mark.Age) is { } genesAfter)
            lines.Add($"Genes reached their limit after {genesAfter}.");
        // Hub points earned: "The Hub earned 3 points (5 to spend)."
        int points = garden.HubPointsEarned - mark.HubPoints;
        if (points > 0) lines.Add($"The Hub earned {(points == 1 ? "a point" : $"{points} points")} ({garden.HubPoints} to spend).");
        if (Filled(garden.HubFullAt, mark.HubFull, mark.Age) is { } hubAfter)
            lines.Add($"Hub points reached their limit after {hubAfter}.");
        if (mark.Colony is { } was) CrawlerLines(garden.Colony, was, mark.Age, lines);

        // (Blooms, discoveries and endings have their own lines above.)
        var moments = tracking.Journal.Skip(mark.JournalCount)
            .Where(e => e.Kind is not (JournalKind.Discovery or JournalKind.Ended or JournalKind.Chosen or JournalKind.Bloomed))
            .ToList();
        // Shaping tools gained first (what there's to place now), then firsts and milestones.
        static bool Gained(JournalEntry m) => m.Kind is JournalKind.Tool or JournalKind.Purchase or JournalKind.Unlock;
        var shown = moments.Where(Gained).Concat(moments.Where(m => !Gained(m))).Take(MostMoments).ToList();
        foreach (var m in shown) lines.Add($"{m.Text}.");
        if (moments.Count > shown.Count) lines.Add($"{moments.Count - shown.Count} more in the Almanac.");

        // (The history samples power without the fruit, as Mark does.)
        var during = tracking.History.All.Where(s => s.Start >= mark.Age - 1e-6).ToList();
        if (mark.Power > 0 && during.Count > 0)
        {
            float lowest = during.Min(s => s.Power) / mark.Power;
            if (lowest < DipFill) lines.Add($"Power ran low: down to {lowest * 100:0}% of what it held when you left.");
        }
        return new AwayNote(tracking.Age - mark.Age, lines, highlighted);
    }

    // The crawlers' lines (step 7f; DESIGN.md, Crawlers > Display): births, deaths by cause, the genes they carried, the
    // wisdom they gained, and a skill newly affordable.
    static void CrawlerLines(Colony colony, ColonyMark was, double leftAt, List<string> lines)
    {
        int born = colony.Born - was.Born;
        if (born > 0) lines.Add(born == 1 ? "A crawler was born." : $"{born} crawlers were born.");
        int Lost(DeathCause cause) => colony.Deaths.GetValueOrDefault(cause) - was.Deaths.GetValueOrDefault(cause);
        int starved = Lost(DeathCause.Starved), executed = Lost(DeathCause.Executed), pruned = Lost(DeathCause.Pruned);
        if (starved > 0) lines.Add(starved == 1 ? "A crawler starved." : $"{starved} crawlers starved.");
        if (executed > 0) lines.Add(executed == 1 ? "The Shaman executed a crawler." : $"The Shaman executed {executed} crawlers.");
        // (Away, only a wildflower's end takes a part.)
        if (pruned > 0) lines.Add(pruned == 1 ? "A crawler died with the part it stood on."
            : $"{pruned} crawlers died with the parts they stood on.");
        double genes = colony.GenesCarried - was.GenesCarried;
        if (genes >= 1) lines.Add($"The crawlers carried {genes:#,0} genes to the core.");
        double wisdom = colony.WisdomEarned - was.WisdomEarned;
        if (wisdom >= 1) lines.Add($"The crawlers gained {wisdom:#,0} wisdom.");
        if (Filled(colony.WisdomFullAt, was.WisdomFull, leftAt) is { } wisdomAfter)
            lines.Add($"Wisdom reached its limit after {wisdomAfter}.");
        if (colony.SkillAffordable && !was.SkillAffordable)
            lines.Add("A new skill can be learned: open the skill map from a Home.");
    }

    // How long after the player left a cap filled, if it filled while away (full now, not full then).
    static string? Filled(double? fullAt, bool wasFull, double leftAt) =>
        !wasFull && fullAt is { } at && at >= leftAt - 1e-6 ? Tracking.AgeText(at - leftAt) : null;

    static string Name(NodeKind kind) => NodeSpecs.All[kind].Name;

    static string Article(NodeKind kind) => Tracking.Article(Name(kind));

    static string Count(int n, string name) => n == 1 ? $"1 {name}" : $"{n} {Plural(name)}";

    static string Plural(string name) => name switch
    {
        "leaf" => "leaves",
        "berry" => "berries",
        _ => name + "s",
    };

    static string List(List<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items[..^1]) + " and " + items[^1];
}

public sealed record HistorySave(List<Sample> Minutes, List<Sample> Hours, List<Sample> Days, Sample Open);

// One playtest log event: when (the garden's age), what sort ("Purchase", "Shown", "Bloomling", "Prune", ...), and what.
public sealed record LogEntry(double Age, string Kind, string Text);

// A Bloomling growing, for its bloom's line: when it emerged, the garden's stored power then, and the lowest since.
public sealed record BloomlingWatch(double Since, float Start, float Low);

// The garden as an hour of its age ended: genes, the Hub's, parts, the caps against what's grown (stems and generators
// grown or forming, their wild stand-ins too), the labs' average fill, stored power, and power gen and drain as if full
// (drain above gen: overloaded).
public sealed record Snapshot(double Age, double Genes, double Balance, double HubGenes, int HubPoints, int Parts, int MainParts,
    int Stems, int StemCap, int Generators, int GeneratorCap, int Labs, int Groves, int CoreLinks, int CoreLinkCap, int Wild,
    int WildLimit, float LabFill, float Stored, float FullGen, float FullDrain,
    // (The crawlers since step 7f, absent from older snapshots: Homes and crawlers now, then the colony's lifetime
    // totals, its wisdom balance, and the skill-map nodes bought.)
    int Homes = 0, int Crawlers = 0, int Born = 0, int Died = 0, int Eaten = 0, double CrawlerGenes = 0,
    double CrawlerPower = 0, double Wisdom = 0, double WisdomEarned = 0, int Skills = 0);

// (Events to StarvingSince since Nov 4: the playtest log.)
public sealed record TrackingSave(double Age, Dictionary<NodeKind, int> Grown, int Pruned, int PassiveBuds, int MostParts,
    HistorySave History, List<JournalEntry> Journal, List<string> Firsts, int MostMainNodes = 0,
    Dictionary<NodeKind, double>? Discovered = null, Dictionary<NodeKind, int>? Ended = null, List<LogEntry>? Events = null,
    List<Snapshot>? Snapshots = null, List<int>? BloomedIds = null, Dictionary<int, BloomlingWatch>? Bloomlings = null,
    double? StarvingSince = null, Dictionary<CrawlerKind, double>? CrawlersFound = null)
{
    // (Bloomlings was Seedlings before the Bloomling rename, Dec 15: an older save's is read under its old key.)
    [JsonPropertyName("Seedlings"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, BloomlingWatch>? OldSeedlings { get => null; init { if (value != null) Bloomlings ??= value; } }
}

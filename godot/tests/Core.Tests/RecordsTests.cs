using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceGarden.Core.Tests;

// Step 7f, the crawlers in the records (DESIGN.md, Crawlers > Built in 7f): the journal's firsts and the Codex's crawler
// types, the away note's lines, the playtest log and the export's columns, and the save (still version 9, every field
// optional, so a save from before loads).
public class RecordsTests
{
    // core - a - home, every cap open, nothing growing alone, full of power.
    static Garden Line(out PlantNode home)
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        var a = garden.GrowBranch(garden.Core, NodeKind.Stem)!;
        home = garden.GrowBranch(a, NodeKind.Home)!;
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return garden;
    }

    static void Live(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Colony.Update(Tuning.EconomyStepSeconds);
    }

    static Garden RoundTrip(Garden garden, Func<JsonObject, JsonObject>? edit = null)
    {
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        if (edit != null) json = edit(JsonNode.Parse(json)!.AsObject()).ToJsonString();
        return Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7);
    }

    [Fact]
    public void EachTypesFirstBirthIsAMomentAndACodexEntry()
    {
        var garden = Line(out var home);
        var tracking = garden.Tracking;
        // (The Home's grown crawler is the first.)
        Assert.Single(garden.Colony.Crawlers);
        Assert.Contains(tracking.Journal, e => e.Text == "First crawler born" && e.Kind == JournalKind.First);
        garden.Colony.Spawn(home, CrawlerTypes.Crawler);
        garden.Colony.Grant(Skill.Shaman);
        garden.Colony.Spawn(home, CrawlerTypes.Shaman);
        garden.Colony.Spawn(home, CrawlerTypes.Shaman);
        Assert.Single(tracking.Journal, e => e.Text == "First crawler born");
        Assert.Single(tracking.Journal, e => e.Text == "First Shaman born");
        Assert.Equal([CrawlerKind.Crawler, CrawlerKind.Shaman], tracking.CrawlersFound.Keys.Order());
        Assert.All(CrawlerTypes.All.Values, t => Assert.False(string.IsNullOrWhiteSpace(t.Description)));
    }

    [Fact]
    public void BirthsAndDeathsGoInThePlaytestLog()
    {
        var garden = Line(out var home);
        var colony = garden.Colony;
        var c = colony.Spawn(home, CrawlerTypes.Crawler, preference: CommandKind.Wander);
        colony.Kill(c, DeathCause.Starved);
        var events = garden.Tracking.Events.Where(e => e.Kind == "Crawler").Select(e => e.Text).ToList();
        Assert.Equal(3, events.Count);
        Assert.StartsWith("Born: a crawler", events[0]);
        Assert.Equal("Born: a crawler that loves to Wander at a home, 2 alive", events[1]);
        Assert.Equal("Starved: a crawler that loves to Wander, 1 alive", events[2]);
        Assert.Contains("Crawler,\"Starved: a crawler", garden.Tracking.EventsCsv());
    }

    [Fact]
    public void TheAwayNoteTellsOfBirthsDeathsGenesWisdomAndASkillReady()
    {
        var garden = Line(out var home);
        var colony = garden.Colony;
        var mark = AwayNote.MarkNow(garden);
        colony.Spawn(home, CrawlerTypes.Crawler);
        var gone = colony.Spawn(home, CrawlerTypes.Crawler);
        colony.Kill(gone, DeathCause.Starved);
        colony.GenesCarried += 1234;
        Live(garden, 120); // two crawlers, two minutes: about 4 wisdom
        colony.Wisdom = colony.Skills.NextCost;
        var lines = AwayNote.Since(garden, mark).Lines;
        Assert.Contains("2 crawlers were born.", lines);
        Assert.Contains("A crawler starved.", lines);
        Assert.Contains("The crawlers carried 1,234 genes to the core.", lines);
        Assert.Contains(lines, l => l.StartsWith("The crawlers gained ") && l.EndsWith(" wisdom."));
        Assert.Contains("A new skill can be learned: open the skill map from a Home.", lines);

        // Nothing new: no crawler lines (a skill already affordable as the player left isn't news).
        var again = AwayNote.MarkNow(garden);
        Assert.DoesNotContain(AwayNote.Since(garden, again).Lines, l => l.Contains("crawler") || l.Contains("skill"));
    }

    [Fact]
    public void TheExportHasTheCrawlersInItsTotalsAndHourlyRows()
    {
        var garden = Line(out var home);
        var colony = garden.Colony;
        colony.Spawn(home, CrawlerTypes.Crawler);
        colony.Kill(colony.Crawlers[0], DeathCause.Pruned);
        colony.Eaten = 12;
        colony.WisdomEarned = colony.Wisdom = 500;
        Assert.True(garden.BuySkill(Skill.Research));
        var totals = garden.Tracking.TotalsCsv(garden);
        Assert.Contains("crawlers_now,1\n", totals);
        Assert.Contains("crawlers_born,2\n", totals);
        Assert.Contains("crawlers_pruned,1\n", totals);
        Assert.Contains("berries_eaten,12\n", totals);
        Assert.Contains("wisdom_earned,500\n", totals);
        Assert.Contains(FormattableString.Invariant($"wisdom_spent,{SkillMap.Cost(1):0.##}\n"), totals);
        Assert.Contains("skills_learned,1\n", totals);

        garden.Tracking.Snapshots.Add(garden.SnapshotNow());
        var hourly = garden.Tracking.SnapshotsCsv().Split('\n');
        var header = hourly[0].Split(',');
        var row = hourly[1].Split(',');
        Assert.Equal(header.Length, row.Length);
        string Column(string name) => row[Array.IndexOf(header, name)];
        Assert.Equal("1", Column("homes"));
        Assert.Equal("1", Column("crawlers"));
        Assert.Equal("2", Column("crawlers_born"));
        Assert.Equal("1", Column("crawlers_died"));
        Assert.Equal("12", Column("berries_eaten"));
        Assert.Equal("1", Column("skills_learned"));
    }

    // The round trip: the totals, the types found and the snapshots' crawler columns all come back.
    [Fact]
    public void TheRecordsAreSaved()
    {
        var garden = Line(out var home);
        var colony = garden.Colony;
        colony.Grant(Skill.Elite);
        colony.Spawn(home, CrawlerTypes.Elite);
        var bred = colony.Spawn(home, CrawlerTypes.Crawler);
        colony.Kill(bred, DeathCause.Executed);
        (colony.Bred, colony.Eaten, colony.Researched, colony.GenesCarried) = (1, 30, 4, 200);
        (colony.Powered, colony.PowerCarried, colony.Danced, colony.DancePower) = (5, 500, 6, 60);
        (colony.Tended, colony.Blessings, colony.ShamanBuffs, colony.Executions) = (7, 8, 9, 1);
        garden.Tracking.Snapshots.Add(garden.SnapshotNow());

        var loaded = RoundTrip(garden);
        var l = loaded.Colony;
        Assert.Equal((3, 1, 30, 4, 200.0), (l.Born, l.Bred, l.Eaten, l.Researched, l.GenesCarried));
        Assert.Equal((5, 500.0, 6, 60.0), (l.Powered, l.PowerCarried, l.Danced, l.DancePower));
        Assert.Equal((7, 8, 9, 1), (l.Tended, l.Blessings, l.ShamanBuffs, l.Executions));
        Assert.Equal(1, l.Deaths[DeathCause.Executed]);
        Assert.Equal(garden.Tracking.CrawlersFound, loaded.Tracking.CrawlersFound);
        Assert.Equal(garden.Tracking.Snapshots, loaded.Tracking.Snapshots);
        Assert.Equal(2, loaded.Tracking.Snapshots[0].Crawlers);
        Assert.Equal(garden.Tracking.TotalsCsv(garden), loaded.Tracking.TotalsCsv(loaded));
    }

    // A save from before step 7f (no totals, no types found, snapshots without the crawler columns) loads: its crawlers'
    // types count as found, with no new journal moment, and the old snapshots read as no crawlers.
    [Fact]
    public void ASaveFromBeforeTheRecordsLoads()
    {
        var garden = Line(out var home);
        garden.Colony.Grant(Skill.Shaman);
        garden.Colony.Spawn(home, CrawlerTypes.Shaman);
        garden.Tracking.Snapshots.Add(garden.SnapshotNow());
        var crawlerColumns = new[] { "Homes", "Crawlers", "Born", "Died", "Eaten", "CrawlerGenes", "CrawlerPower", "Wisdom",
            "WisdomEarned", "Skills" };
        var loaded = RoundTrip(garden, save =>
        {
            save.Remove("CrawlerTotals");
            var tracking = save["Tracking"]!.AsObject();
            tracking.Remove("CrawlersFound");
            foreach (var snapshot in tracking["Snapshots"]!.AsArray())
                foreach (var column in crawlerColumns) snapshot!.AsObject().Remove(column);
            // (Its journal had no "First ... born" moments: they're new in 7f.)
            var journal = tracking["Journal"]!.AsArray();
            foreach (var entry in journal.Where(e => e!["Text"]!.GetValue<string>().EndsWith(" born")).ToList()) journal.Remove(entry);
            return save;
        });
        Assert.Equal(2, loaded.Colony.Crawlers.Count);
        Assert.Equal(0, loaded.Colony.Born);
        Assert.Equal([CrawlerKind.Crawler, CrawlerKind.Shaman], loaded.Tracking.CrawlersFound.Keys.Order());
        Assert.DoesNotContain(loaded.Tracking.Journal, e => e.Text.EndsWith(" born"));
        Assert.Equal(0, loaded.Tracking.Snapshots[0].Crawlers);
        Assert.Contains("homes,crawlers", loaded.Tracking.SnapshotsCsv());
        // It goes on as any garden: the next birth of a type it had isn't a first.
        loaded.Colony.Spawn(loaded.Core, CrawlerTypes.Crawler);
        Assert.DoesNotContain(loaded.Tracking.Journal, e => e.Text.EndsWith(" born"));
    }
}

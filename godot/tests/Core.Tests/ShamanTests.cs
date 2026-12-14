using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7e, the Shaman and the Elite (Jeremy, Dec 10; DESIGN.md, Crawlers > Built in 7e): the types appear once
// their nodes are owned, the Elite's stats and its boosts, the Shaman's Bless, Buff and Execute, and Tend Refresh.
public class ShamanTests
{
    // core - a - b - lab, two stems and a lab, every cap open, nothing growing alone, full of power.
    static Garden Line(out PlantNode a, out PlantNode b, out PlantNode lab)
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        a = garden.GrowBranch(garden.Core, NodeKind.Stem)!;
        b = garden.GrowBranch(a, NodeKind.Stem)!;
        lab = garden.GrowBranch(b, NodeKind.Lab)!;
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return garden;
    }

    static Garden Line() => Line(out _, out _, out _);

    static void Live(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Colony.Update(Tuning.EconomyStepSeconds);
    }

    // Holds a crawler still (standing a long time), so it neither walks nor eats.
    static void Hold(Colony colony, Crawler c)
    {
        colony.SetCommand(c, CommandKind.Ponder);
        c.Plan.Clear();
        c.Phase = null;
        colony.Stand(c, 1000, null);
    }

    [Fact]
    public void TheTypesAppearOnceTheirNodesAreOwnedUpToTheirCount()
    {
        var garden = Line();
        var colony = garden.Colony;
        Assert.Same(CrawlerTypes.Crawler, colony.NextType());
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Elite);
        var kinds = Enumerable.Range(0, 60).Select(_ => colony.NextType().Kind).ToHashSet();
        Assert.Equal([CrawlerKind.Crawler, CrawlerKind.Elite, CrawlerKind.Shaman], kinds.OrderBy(k => k));
        colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        colony.Spawn(garden.Core, CrawlerTypes.Elite);
        // One of each at most: the next is a base crawler, and no dice are rolled for it.
        var before = colony.Dice.Next();
        Assert.Same(CrawlerTypes.Crawler, colony.NextType());
        colony.Grant(Skill.ExtraShaman);
        Assert.Equal(2, colony.MaxCount(CrawlerTypes.Shaman));
        Assert.Contains(CrawlerKind.Shaman, Enumerable.Range(0, 60).Select(_ => colony.NextType().Kind));
        Assert.DoesNotContain(CrawlerKind.Elite, Enumerable.Range(0, 60).Select(_ => colony.NextType().Kind));
        colony.Grant(Skill.ExtraElite);
        Assert.Equal(2, colony.MaxCount(CrawlerTypes.Elite));
        // Born at a Home or by breeding, a child is one of those available.
        var born = Enumerable.Range(0, 30).Select(_ => colony.Spawn(garden.Core).Type.Kind).ToList();
        Assert.Equal(2, born.Count(k => k == CrawlerKind.Shaman) + 1);
        Assert.Equal(2, born.Count(k => k == CrawlerKind.Elite) + 1);
    }

    [Fact]
    public void TheEliteIsStrongerAndNeverBreeds()
    {
        var garden = Line();
        var colony = garden.Colony;
        colony.Grant(Skill.Elite);
        foreach (var job in new[] { Skill.Breed, Skill.Research, Skill.Tend }) colony.Grant(job);
        var elite = colony.Spawn(garden.Core, CrawlerTypes.Elite);
        Assert.Equal(1.5, elite.Health, 9);
        Assert.Equal(Tuning.CrawlerSpeed * 1.5, elite.Speed, 9);
        Assert.DoesNotContain(CommandKind.Breed, colony.CommandsOf(elite.Type));
        Assert.Contains(CommandKind.Research, colony.CommandsOf(elite.Type));
        Assert.DoesNotContain(CommandKind.Breed, colony.PreferencesOf(elite.Type));
        Assert.Contains(CommandKind.Breed, colony.CommandsOf(CrawlerTypes.Crawler));
        // Hungry at 75% of the base rate.
        Hold(colony, elite);
        Live(garden, 7.5);
        Assert.Equal(1.5 - 7.5 * Tuning.CrawlerDrainPerSecond * 0.75, elite.Health, 6);
        // Elite Speed and Elite Health: its own +50% each, with Sturdy and Speed on top.
        colony.Grant(Skill.EliteSpeed);
        Assert.Equal(Tuning.CrawlerSpeed * 2.25, elite.Speed, 9);
        colony.Grant(Skill.EliteHealth);
        Assert.Equal(2.25, colony.MaxHealth(elite.Type), 9);
        colony.Grant(Skill.Sturdy1);
        colony.Grant(Skill.Speed1);
        Assert.Equal(2.25 * 1.15, colony.MaxHealth(elite.Type), 9);
        Assert.Equal(Tuning.CrawlerSpeed * 2.25 * 1.1, elite.Speed, 9);
        Assert.Equal(1.15, colony.MaxHealth(CrawlerTypes.Crawler), 9);
        Assert.Equal(Tuning.CrawlerSpeed * 1.1, colony.Spawn(garden.Core, CrawlerTypes.Crawler).Speed, 9);
    }

    [Fact]
    public void TheShamanHasItsOwnCommands()
    {
        var garden = Line();
        var colony = garden.Colony;
        colony.Grant(Skill.Research);
        colony.Grant(Skill.Shaman);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        Assert.Equal(Tuning.CrawlerSpeed * 0.7, shaman.Speed, 9);
        Assert.Equal([CommandKind.Wander, CommandKind.Idle, CommandKind.Eat, CommandKind.Frustrated, CommandKind.Starving, CommandKind.Bless],
            colony.CommandsOf(shaman.Type));
        Assert.Equal([CommandKind.Wander, CommandKind.Bless], colony.PreferencesOf(shaman.Type));
        colony.Grant(Skill.Buff);
        colony.Grant(Skill.Execute);
        Assert.Equal([CommandKind.Buff, CommandKind.Execute], colony.CommandsOf(shaman.Type).TakeLast(2));
        Assert.Equal([CommandKind.Wander, CommandKind.Bless, CommandKind.Buff], colony.PreferencesOf(shaman.Type));
        Hold(colony, shaman);
        Live(garden, 7.5);
        Assert.Equal(1 - 7.5 * Tuning.CrawlerDrainPerSecond * 0.65, shaman.Health, 6);
    }

    // Bless weighs 60 while an unblessed crawler stands on the Shaman's part or the next one; the cast takes 2 s, and
    // the crawler is then 25% faster for 30 s (35% with Bless II).
    [Fact]
    public void BlessSpeedsUpACrawlerNearby()
    {
        var garden = Line(out var a, out var b, out _);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman, preference: CommandKind.Wander);
        var bless = Command.All[CommandKind.Bless];
        Assert.Equal(0, bless.Weight(shaman, colony));
        var far = colony.Spawn(b, CrawlerTypes.Crawler);
        Hold(colony, far);
        Assert.Equal(0, bless.Weight(shaman, colony)); // 2 links away
        var near = colony.Spawn(a, CrawlerTypes.Crawler);
        Hold(colony, near);
        Assert.Equal(60, bless.Weight(shaman, colony));
        shaman.Preference = CommandKind.Bless;
        Assert.Equal(180, bless.Weight(shaman, colony));

        colony.SetCommand(shaman, CommandKind.Bless);
        Live(garden, 1.875);
        Assert.Equal(0, near.Blessed);
        Live(garden, 0.375);
        Assert.InRange(near.Blessed, 29.5, 30);
        Assert.Equal(Tuning.CrawlerSpeed * 1.25, near.Speed, 9);
        Assert.Equal(0, far.Blessed);
        Assert.Equal(1, colony.Blessings);
        Assert.Equal(0, bless.Weight(shaman, colony)); // blessed now
        Live(garden, 30);
        Assert.Equal(0, near.Blessed);
        Assert.Equal(Tuning.CrawlerSpeed, near.Speed, 9);
        colony.Grant(Skill.Bless2);
        Assert.Equal(0.35, colony.BlessBonus, 9);
    }

    // Buff weighs by the links to the nearest part that takes a buff without one: 60 within a link, 40 at 2, 20 at 3.
    [Fact]
    public void BuffWalksToAPartAndBuffsIt()
    {
        var garden = Line(out var a, out var b, out var lab);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Buff);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman, preference: CommandKind.Wander);
        var buff = Command.All[CommandKind.Buff];
        garden.Core.Buff = 30; // (the core takes buffs too)
        Assert.Equal(20, buff.Weight(shaman, colony));
        shaman.At = a;
        Assert.Equal(40, buff.Weight(shaman, colony));
        shaman.At = b;
        Assert.Equal(60, buff.Weight(shaman, colony));
        shaman.At = lab;
        Assert.Equal(60, buff.Weight(shaman, colony));
        lab.Buff = 10;
        Assert.Equal(0, buff.Weight(shaman, colony));
        lab.Buff = 4;
        Assert.Equal(60, buff.Weight(shaman, colony));

        lab.Buff = 0;
        shaman.At = garden.Core;
        colony.SetCommand(shaman, CommandKind.Buff);
        Live(garden, 3 / shaman.Speed + Tuning.ShamanCastSeconds + 0.5);
        Assert.Same(lab, shaman.At);
        Assert.Equal(Tuning.BuffSeconds, lab.Buff, 3);
        Assert.Equal(1, colony.ShamanBuffs);
    }

    // Execute: the player flags a crawler (final); the Shaman follows it, it finishes its job and then waits to be
    // executed (Jeremy, playtest 3, Dec 14), and dies Executed.
    [Fact]
    public void TheShamanSeeksAndExecutesAFlaggedCrawler()
    {
        var garden = Line(out _, out var b, out _);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        var victim = colony.Spawn(b, CrawlerTypes.Crawler);
        Hold(colony, victim);
        Assert.False(colony.CanFlag(victim)); // not before Execute
        colony.Grant(Skill.Execute);
        Assert.True(colony.CanFlag(shaman)); // a Shaman too (it executes itself: playtest 3, Dec 14)
        var execute = Command.All[CommandKind.Execute];
        Assert.Equal(0, execute.Weight(shaman, colony));
        Assert.True(garden.FlagCrawler(victim));
        Assert.False(colony.CanFlag(victim)); // final
        Assert.Equal(100, execute.Weight(shaman, colony));

        colony.SetCommand(shaman, CommandKind.Execute);
        Assert.Equal(CommandKind.Ponder, victim.Command); // it carries on with its job
        Assert.Same(victim, shaman.Victim);
        Assert.Equal(0, execute.Weight(colony.Spawn(garden.Core, CrawlerTypes.Shaman), colony)); // no other Shaman goes
        Live(garden, 2 / shaman.Speed + 3);
        Assert.Same(b, shaman.At); // it came, and waits on the victim's part
        Assert.False(victim.Dead);
        Assert.Equal(CommandKind.Ponder, victim.Command);

        // Its job done, it takes GetExecuted (red) and waits where it is.
        victim.Plan.Clear();
        victim.Phase = null;
        colony.Stand(victim, 0.1, null);
        Live(garden, 0.2);
        Assert.Equal(CommandKind.GetExecuted, victim.Command);
        Assert.True(colony.ExecutionerNear(victim));
        Live(garden, Tuning.ShamanCastSeconds + Tuning.ExecuteWaitSeconds + 1.5);
        Assert.True(victim.Dead);
        Assert.Equal(DeathCause.Executed, victim.Cause);
        Assert.Equal(1, colony.Executions);
        Assert.Equal(1, colony.Deaths[DeathCause.Executed]);
        Assert.False(colony.Hungry); // (an execution isn't starving)
    }

    // A mark can be taken back until a Shaman starts the job (Jeremy, playtest 3, Dec 14).
    [Fact]
    public void AMarkCanBeTakenBackUntilTheShamanStarts()
    {
        var garden = Line(out _, out var b, out _);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Execute);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        Hold(colony, shaman);
        var victim = colony.Spawn(b, CrawlerTypes.Crawler);
        Hold(colony, victim);
        Assert.False(colony.CanUnflag(victim)); // not marked
        Assert.True(garden.FlagCrawler(victim));
        Assert.True(colony.CanUnflag(victim));
        Assert.True(garden.UnflagCrawler(victim));
        Assert.False(victim.Flagged);
        Assert.Equal(0, Command.All[CommandKind.Execute].Weight(shaman, colony));

        Assert.True(garden.FlagCrawler(victim));
        colony.SetCommand(shaman, CommandKind.Execute);
        Assert.Same(victim, shaman.Victim);
        Assert.False(colony.CanUnflag(victim)); // the Shaman has started
        Assert.False(garden.UnflagCrawler(victim));
        Assert.True(victim.Flagged);

        // A marked Shaman: until it takes Get Executed itself.
        var other = colony.Spawn(b, CrawlerTypes.Shaman);
        Hold(colony, other);
        Assert.True(garden.FlagCrawler(other));
        Assert.True(colony.CanUnflag(other));
        colony.SetCommand(other, CommandKind.GetExecuted);
        Assert.False(colony.CanUnflag(other));
    }

    // A Shaman that turns to anything else (or dies) lets its victim go, and another may seek it.
    [Fact]
    public void AVictimIsLetGoIfItsShamanStops()
    {
        var garden = Line(out _, out var b, out _);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Execute);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        var victim = colony.Spawn(b, CrawlerTypes.Crawler);
        garden.FlagCrawler(victim);
        colony.SetCommand(shaman, CommandKind.Execute);
        victim.Plan.Clear(); // (its job ends: its next pick)
        victim.Phase = null;
        Live(garden, 0.1);
        Assert.Equal(CommandKind.GetExecuted, victim.Command);
        Hold(colony, shaman);
        Live(garden, 1.5);
        Assert.NotEqual(CommandKind.GetExecuted, victim.Command);
        Assert.False(victim.Dead);
        Assert.True(victim.Flagged);
        Assert.Equal(100, Command.All[CommandKind.Execute].Weight(shaman, colony));
    }

    // A flagged Shaman (Jeremy, playtest 3, Dec 14): no other Shaman seeks it; its job done, it turns red (GetExecuted),
    // takes the cast's time and dies Executed by its own hand.
    [Fact]
    public void AFlaggedShamanExecutesItself()
    {
        var garden = Line(out _, out var b, out _);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Execute);
        var other = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        Hold(colony, other);
        var shaman = colony.Spawn(b, CrawlerTypes.Shaman);
        Hold(colony, shaman);
        Assert.True(colony.CanFlag(shaman));
        Assert.True(garden.FlagCrawler(shaman));
        Assert.Equal(0, Command.All[CommandKind.Execute].Weight(other, colony)); // no Shaman seeks it
        Live(garden, 1);
        Assert.Equal(CommandKind.Ponder, shaman.Command); // its job first

        shaman.Plan.Clear();
        shaman.Phase = null;
        Live(garden, 0.1);
        Assert.Equal(CommandKind.GetExecuted, shaman.Command);
        Assert.True(colony.ExecutionerNear(shaman)); // it trembles
        Assert.Equal("Sepuku", CommandLook.Action(shaman));
        Live(garden, Tuning.ShamanCastSeconds + 0.5);
        Assert.True(shaman.Dead);
        Assert.Equal(DeathCause.Executed, shaman.Cause);
        Assert.Equal(1, colony.Executions);
        Assert.Same(b, shaman.At);
    }

    // The victim trembles only while its Shaman is within 2 links (Jeremy, playtest 3, Dec 14).
    [Fact]
    public void TheExecutionerIsNearWithinTwoLinks()
    {
        var garden = Line(out var a, out _, out var lab);
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Execute);
        var shaman = colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        var victim = colony.Spawn(lab, CrawlerTypes.Crawler);
        Hold(colony, victim);
        garden.FlagCrawler(victim);
        Assert.False(colony.ExecutionerNear(victim)); // no Shaman after it yet
        colony.SetCommand(shaman, CommandKind.Execute);
        Hold(colony, shaman);
        shaman.Victim = victim; // (held, but still after it)
        Assert.False(colony.ExecutionerNear(victim)); // 3 links
        shaman.At = a;
        Assert.True(colony.ExecutionerNear(victim)); // 2 links
    }

    [Fact]
    public void TheShamanAndTheEliteAndTheFlagAreSaved()
    {
        var garden = Line();
        var colony = garden.Colony;
        colony.Grant(Skill.Shaman);
        colony.Grant(Skill.Elite);
        colony.Grant(Skill.EliteSpeed);
        colony.Grant(Skill.Execute);
        colony.Spawn(garden.Core, CrawlerTypes.Shaman);
        var elite = colony.Spawn(garden.Core, CrawlerTypes.Elite);
        garden.FlagCrawler(elite);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7).Colony;
        Assert.Equal([CrawlerKind.Shaman, CrawlerKind.Elite], loaded.Crawlers.Select(c => c.Type.Kind));
        var loadedChief = loaded.Crawlers[1];
        Assert.True(loadedChief.Flagged);
        Assert.Equal(Tuning.CrawlerSpeed * 2.25, loadedChief.Speed, 9);
        Assert.Same(CrawlerTypes.Crawler, loaded.NextType()); // both at their count
    }

    // Tend Refresh: an Ember (or a Comet Bloom) becomes a Tend target, and its whole life clock stops while it's tended.
    [Fact]
    public void TendRefreshPausesAnEmbersClock()
    {
        var garden = Line(out var a, out _, out _);
        garden.Capacity = garden.Capacity with { WildFlowers = 3 };
        var ember = garden.GrowBranch(a, NodeKind.Ember) ?? throw new InvalidOperationException("no room for an Ember");
        ember.Power = ember.Store;
        var colony = garden.Colony;
        colony.Grant(Skill.Tend);
        var tender = colony.Spawn(ember, CrawlerTypes.Crawler);
        // Without Tend Refresh it goes to a grove, and there's none: Frustrated.
        colony.SetCommand(tender, CommandKind.Tend);
        Assert.Equal(CommandKind.Frustrated, tender.Command);
        colony.Grant(Skill.TendRefresh);
        colony.SetCommand(tender, CommandKind.Tend);
        Assert.Equal(CommandKind.Tend, tender.Command);
        garden.Grow(Tuning.EconomyStepSeconds); // (the tend begins in the crawlers' half of this step)
        double life = ember.Life;
        garden.Grow(Tuning.EconomyStepSeconds * 4);
        Assert.True(ember.Tending > 0);
        Assert.Equal(life, ember.Life, 9);
        ember.Tending = 0;
        tender.Plan.Clear();
        Hold(colony, tender);
        garden.Grow(Tuning.EconomyStepSeconds * 4);
        Assert.Equal(life + Tuning.EconomyStepSeconds * 4, ember.Life, 6);
    }

    // The Chieftain became the Elite (Jeremy, Dec 10): a save holding the old names loads them as the new.
    [Fact]
    public void ASaveWithTheChieftainsOldNamesLoads()
    {
        var garden = Line();
        garden.Colony.Grant(Skill.Elite);
        garden.Colony.Grant(Skill.EliteSpeed);
        garden.Colony.Spawn(garden.Core, CrawlerTypes.Elite);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options)
            .Replace("\"EliteSpeed\"", "\"ChiefSpeed\"").Replace("\"Elite\"", "\"Chieftain\"");
        Assert.Contains("\"Chieftain\"", json);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7).Colony;
        Assert.True(loaded.Owns(Skill.Elite));
        Assert.True(loaded.Owns(Skill.EliteSpeed));
        Assert.Equal(CrawlerKind.Elite, loaded.Crawlers.Single().Type.Kind);
    }
}

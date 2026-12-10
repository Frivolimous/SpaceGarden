using System.Text.Json;

namespace SpaceGarden.Core.Tests;

// Step 7d, what the skill map's nodes do (Jeremy, Dec 10; DESIGN.md, Crawlers > Built in 7d (the skill effects)): the
// job nodes teach their jobs and the boosts raise their numbers (a chain's levels add on the base). The 7e nodes teach
// none of the colony's jobs: theirs are the Shaman's (ShamanTests).
public class SkillEffectsTests
{
    // core - a - b, two stems, every cap open, nothing growing alone, full of power.
    static Garden Line(out PlantNode a, out PlantNode b)
    {
        var garden = Garden.New(Layout.Radial, 7);
        garden.PassiveGrowth = false;
        garden.Capacity = Capacity.Unlimited;
        garden.CoreBought = Tuning.HomeStep + 1;
        a = garden.GrowBranch(garden.Core, NodeKind.Stem)!;
        b = garden.GrowBranch(a, NodeKind.Stem)!;
        foreach (var n in garden.Nodes) n.Power = n.Store;
        return garden;
    }

    static Garden Line() => Line(out _, out _);

    static void Live(Garden garden, double seconds)
    {
        for (double t = 0; t < seconds - 1e-9; t += Tuning.EconomyStepSeconds) garden.Colony.Update(Tuning.EconomyStepSeconds);
    }

    [Fact]
    public void AJobNodeTeachesItsJob()
    {
        var garden = Line();
        garden.Colony.Wisdom = 1e6;
        Assert.True(garden.BuySkill(Skill.Breed));
        Assert.Equal([CommandKind.Breed], garden.Colony.Learned);
        foreach (var (node, job) in new[] { (Skill.Research, CommandKind.Research), (Skill.Ponder, CommandKind.Ponder),
                     (Skill.Power, CommandKind.Power), (Skill.Dance, CommandKind.Dance), (Skill.Tend, CommandKind.Tend) })
        {
            garden.Colony.Grant(node);
            Assert.Contains(job, garden.Colony.Learned);
        }
        Assert.Equal(6, garden.Colony.Learned.Count);
        // The 7e nodes teach none of the colony's jobs (the Shaman's are its own).
        foreach (var node in new[] { Skill.Shaman, Skill.Buff, Skill.Execute, Skill.Chieftain, Skill.TendRefresh })
            garden.Colony.Grant(node);
        Assert.Equal(6, garden.Colony.Learned.Count);
        Assert.Null(Colony.JobOf(Skill.Shaman));
    }

    [Fact]
    public void TheBoostsAddUpAlongTheirChains()
    {
        var colony = Line().Colony;
        Assert.Equal(0.1, colony.NoteRatio, 9);
        Assert.Equal(0.5, colony.PonderWisdomPerMinute, 9);
        Assert.Equal(0.3, colony.ChargeBonusNow, 6);
        Assert.Equal(0.5, colony.DanceShareNow, 9);
        Assert.Equal(2, colony.TendBoost, 6);
        Assert.Equal(1, colony.BaseWisdomPerMinute, 9);
        Assert.Equal(1, colony.SturdyScale, 9);
        Assert.Equal(1, colony.SpeedScale, 9);
        Assert.Equal(0.0065, colony.EatRatio, 9);
        Assert.Equal(1, colony.LongevityScale, 9);
        foreach (var node in new[] { Skill.Research2, Skill.Ponder2, Skill.Power2, Skill.Dance2, Skill.Tend2, Skill.Wisdom,
                     Skill.Sturdy1, Skill.Speed1, Skill.Eating1, Skill.Longevity1 })
            colony.Grant(node);
        Assert.Equal(0.115, colony.NoteRatio, 9); // +15%
        Assert.Equal(0.7, colony.PonderWisdomPerMinute, 9); // +40%
        Assert.Equal(0.35, colony.ChargeBonusNow, 6); // +5 points
        Assert.Equal(0.75, colony.DanceShareNow, 9); // +25 points
        Assert.Equal(2.25, colony.TendBoost, 6);
        Assert.Equal(1.2, colony.BaseWisdomPerMinute, 9); // Wisdom+
        Assert.Equal(1.15, colony.SturdyScale, 9);
        Assert.Equal(1.1, colony.SpeedScale, 9);
        Assert.Equal(0.75, 100 * colony.EatRatio, 9); // a full Berry: 65 + 10 health points
        Assert.Equal(0.9, colony.LongevityScale, 9);
        foreach (var node in new[] { Skill.Research3, Skill.Ponder3, Skill.Power3, Skill.Dance3, Skill.Tend3,
                     Skill.Sturdy2, Skill.Sturdy3, Skill.Speed2, Skill.Speed3, Skill.Eating2, Skill.Eating3, Skill.Longevity2, Skill.Longevity3 })
            colony.Grant(node);
        Assert.Equal(0.13, colony.NoteRatio, 9); // added, not compounded
        Assert.Equal(0.9, colony.PonderWisdomPerMinute, 9);
        Assert.Equal(0.4, colony.ChargeBonusNow, 6);
        Assert.Equal(1, colony.DanceShareNow, 9);
        Assert.Equal(2.5, colony.TendBoost, 6);
        Assert.Equal(1.45, colony.SturdyScale, 9);
        Assert.Equal(1.3, colony.SpeedScale, 9);
        Assert.Equal(0.95, 100 * colony.EatRatio, 9);
        Assert.Equal(0.7, colony.LongevityScale, 9);
    }

    // Idle to Ponder: Wander and Idle weigh 5 less, Ponder 10 more (before a love's ×3).
    [Fact]
    public void IdleToPonderMovesTheWeights()
    {
        var garden = Line();
        var colony = garden.Colony;
        colony.Learn(CommandKind.Ponder);
        var crawler = colony.Spawn(garden.Core, preference: CommandKind.Ponder);
        double W(CommandKind kind) => Command.All[kind].Weight(crawler, colony);
        Assert.Equal((10, 10, 30), (W(CommandKind.Wander), W(CommandKind.Idle), W(CommandKind.Ponder)));
        colony.Grant(Skill.IdleToPonder);
        Assert.Equal((5, 5, 60), (W(CommandKind.Wander), W(CommandKind.Idle), W(CommandKind.Ponder)));
    }

    // Wisdom+ raises every living crawler's wisdom; Ponder II raises what pondering adds.
    [Fact]
    public void WisdomPlusAndPonderRaiseTheWisdomEarned()
    {
        var garden = Line();
        var colony = garden.Colony;
        colony.Spawn(garden.Core, health: 1);
        colony.Grant(Skill.Wisdom);
        Assert.Equal(1.2, colony.WisdomPerMinute, 9);
        double before = colony.WisdomEarned;
        Live(garden, 60);
        Assert.Equal(before + 1.2, colony.WisdomEarned, 6);
    }

    // Sturdy raises full health: a newborn's, and the shares it eats below (half) and breeds past (1.6; 1.25 with
    // Breed II) are of it.
    [Fact]
    public void SturdyRaisesFullHealthAndTheThresholdsWithIt()
    {
        var garden = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core);
        Assert.Equal(1, crawler.Health);
        Assert.Equal(0.5, colony.EatBelow(crawler), 9);
        Assert.Equal(1.6, colony.BreedAbove(crawler), 9);
        colony.Grant(Skill.Sturdy1);
        Assert.Equal(1.15, colony.Spawn(garden.Core).Health, 9);
        Assert.Equal(0.575, colony.EatBelow(crawler), 9);
        Assert.Equal(1.84, colony.BreedAbove(crawler), 9);
        colony.Grant(Skill.Breed2);
        Assert.Equal(1.25 * 1.15, colony.BreedAbove(crawler), 9);
        // A crawler between the old and new hunger eats now.
        crawler.Health = 0.55;
        Assert.Equal(CommandKind.Eat, colony.Pick(crawler));
    }

    // Only a Breed breeds (Jeremy, Dec 10): a crawler past the line by eating doesn't, even with Breed learned; one
    // whose Breed ends past it does, once. The line is 1.6 of full health, 1.25 with Breed II.
    [Fact]
    public void OnlyTheBreedJobBreeds()
    {
        var garden = Line(out var a, out var b);
        var colony = garden.Colony;
        colony.Grant(Skill.Breed);
        var crawler = colony.Spawn(garden.Core, health: 1.7);
        Live(garden, 2);
        Assert.Equal(0, colony.Bred); // past the line, but not breeding
        var home = garden.GrowBranch(b, NodeKind.Home)!;
        home.Power = home.Store;
        for (int i = 0; i < 3; i++) garden.GrowFruit(home)!.Power = 100;
        crawler.Health = 1.2;
        colony.SetCommand(crawler, CommandKind.Breed);
        for (int i = 0; i < 200 && colony.Bred == 0; i++) colony.Update(Tuning.EconomyStepSeconds);
        Assert.Equal(1, colony.Bred);
        Assert.InRange(crawler.Health, 0.8, 0.95); // (1.2 + 0.65, less the walk, halved)
        Live(garden, 2);
        Assert.Equal(1, colony.Bred); // one child a Breed
        colony.Grant(Skill.Breed2);
        Assert.Equal(1.25, colony.BreedAbove(crawler), 9);
    }

    // Speed: every crawler, alive or born later, and a loaded one.
    [Fact]
    public void SpeedRaisesEveryCrawlersSpeed()
    {
        var garden = Line();
        var colony = garden.Colony;
        var crawler = colony.Spawn(garden.Core);
        Assert.Equal(Tuning.CrawlerSpeed, crawler.Speed, 9);
        colony.Grant(Skill.Speed1);
        Assert.Equal(Tuning.CrawlerSpeed * 1.1, crawler.Speed, 9);
        Assert.Equal(Tuning.CrawlerSpeed * 1.1, colony.Spawn(garden.Core).Speed, 9);
        colony.Grant(Skill.Speed2);
        var json = JsonSerializer.Serialize(garden.ToSave(), SaveJson.Options);
        var loaded = Garden.FromSave(JsonSerializer.Deserialize<GardenSave>(json, SaveJson.Options)!, 7);
        Assert.All(loaded.Colony.Crawlers, c => Assert.Equal(Tuning.CrawlerSpeed * 1.2, c.Speed, 9));
    }

    // Longevity slows the drain; Eating adds to a Berry's health; the food supply's demand follows both.
    [Fact]
    public void LongevityAndEatingChangeTheDrainAndTheMeal()
    {
        var garden = Line();
        var colony = garden.Colony;
        double need = colony.BerriesNeeded;
        var crawler = colony.Spawn(garden.Core, health: 1);
        colony.Grant(Skill.Longevity1);
        // (Busy standing, so it neither eats nor walks.)
        colony.SetCommand(crawler, CommandKind.Ponder);
        crawler.Plan.Clear();
        colony.Stand(crawler, 100, null);
        Live(garden, 9.75); // 26 steps
        Assert.Equal(1 - 9.75 * Tuning.CrawlerDrainPerSecond * 0.9, crawler.Health, 6);
        Assert.Equal(need * 0.9, colony.BerriesNeeded, 9);
        colony.Grant(Skill.Eating1);
        Assert.Equal(need * 0.9 * 0.65 / 0.75, colony.BerriesNeeded, 9);
    }

    // The boosts reach their jobs: a tended grove takes the colony's boost, a charge its bonus.
    [Fact]
    public void TendAndPowerBoostsReachThePartsTheyTouch()
    {
        var garden = Line(out var a, out var b);
        var colony = garden.Colony;
        colony.Grant(Skill.Tend);
        colony.Grant(Skill.Tend2);
        var grove = garden.GrowBranch(b, NodeKind.Grove)!;
        grove.Power = grove.Store;
        var crawler = colony.Spawn(grove);
        colony.SetCommand(crawler, CommandKind.Tend);
        Live(garden, 1);
        Assert.True(grove.Tending > 0);
        Assert.Equal(2.25f, grove.TendBoost);
    }
}

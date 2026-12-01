namespace SpaceGarden.Core.Tests;

// The tutorial's checklists (Jeremy's plan, Dec 1): the soft one on Wait for Genes and Next steps after the tutorial.
public class ChecklistTests
{
    // A garden at a tutorial step: the core, its first stem and a second one (as the tutorial leaves it), room to grow.
    static (Garden Garden, PlantNode Stem) At(TutorialStep step)
    {
        var garden = Garden.New(Layout.Radial, seed: 7);
        garden.PassiveGrowth = false;
        garden.Capacity = new Capacity(20, 4, 3);
        var stem = garden.GrowBranch(garden.Core, NodeKind.Stem)!;
        var second = garden.GrowBranch(stem, NodeKind.Stem)!;
        garden.GrowBranch(second, NodeKind.Lab);
        garden.StartTutorial(step);
        return (garden, second);
    }

    [Fact]
    public void EveryParentIsListedBeforeItsChildAndSharesItsList()
    {
        foreach (var entry in Checklist.All)
        {
            if (entry.Parent is not { } parent) continue;
            var parentEntry = Checklist.Of(parent);
            Assert.True(Array.IndexOf(Checklist.All, parentEntry) < Array.IndexOf(Checklist.All, entry), $"{entry.Item}");
            Assert.True(parentEntry.List.HasFlag(entry.List), $"{entry.Item}");
        }
        Assert.Equal(Enum.GetValues<ChecklistItem>().Length, Checklist.All.Length);
    }

    [Fact]
    public void NothingTicksBeforeWaitForGenes()
    {
        var (garden, stem) = At(TutorialStep.Genes);
        garden.GrowBranch(stem, NodeKind.Stem);
        garden.AdvanceTutorial();
        Assert.Empty(garden.Ticked);
    }

    [Fact]
    public void AChildTicksOnlyAfterItsParentEachWithItsPopupInTurn()
    {
        var (garden, stem) = At(TutorialStep.Wait);
        garden.GrowBranch(stem, NodeKind.Generator); // done before its parent
        garden.AdvanceTutorial();
        Assert.DoesNotContain(ChecklistItem.Generator, garden.Ticked);
        Assert.NotNull(garden.GrowBranch(garden.Nodes[1], NodeKind.Stem)); // the third stem, off the first
        garden.AdvanceTutorial();
        Assert.Equal([ChecklistItem.AnotherStem, ChecklistItem.Generator], garden.Ticked);
        Assert.Equal(ChecklistItem.AnotherStem, garden.Popup);
        garden.DismissPopup();
        Assert.Equal(ChecklistItem.Generator, garden.Popup);
        garden.DismissPopup();
        Assert.Null(garden.Popup);
    }

    [Fact]
    public void TheGardenInfoAndAlmanacTickWhenOpenedWithNoPopup()
    {
        var (garden, _) = At(TutorialStep.Wait);
        garden.ActChecklist(ChecklistItem.Almanac);
        garden.AdvanceTutorial();
        Assert.Equal([ChecklistItem.Almanac], garden.Ticked);
        Assert.Null(garden.Popup);
    }

    [Fact]
    public void TheFirstExpansionTicksAsTheStepMovesOn()
    {
        var (garden, _) = At(TutorialStep.Wait);
        garden.GeneBalance = garden.Next(Track.Stems)!.Cost;
        garden.AdvanceTutorial();
        Assert.Contains(ChecklistItem.FirstExpansion, garden.Ticked);
        Assert.Equal(TutorialStep.Research, garden.Tutorial); // soft: it moves on whatever else is done
    }

    [Fact]
    public void NextStepsItemsWaitForNextStepsThenTickAtOnce()
    {
        var (garden, stem) = At(TutorialStep.Research);
        var third = garden.GrowBranch(stem, NodeKind.Stem)!;
        var fourth = garden.GrowBranch(third, NodeKind.Stem)!;
        garden.GrowBranch(fourth, NodeKind.Stem); // a fifth
        garden.AdvanceTutorial();
        Assert.DoesNotContain(ChecklistItem.FifthStem, garden.Ticked); // not on the soft list
        garden.StemsBought = 1;
        garden.AdvanceTutorial(); // Research's stem upgrade bought: Next steps
        Assert.Equal(TutorialStep.Done, garden.Tutorial);
        Assert.Contains(ChecklistItem.FifthStem, garden.Ticked);
    }

    [Fact]
    public void NextStepsGivesWayToTheFarewellOnceAllIsTickedAndTheLastPopupClosed()
    {
        var (garden, _) = At(TutorialStep.Done);
        var all = Checklist.All.Where(e => e.List.HasFlag(ChecklistList.Next)).Select(e => e.Item).ToList();
        garden = Garden.FromSave(garden.ToSave() with { Checklist = new ChecklistSave(all, [], [ChecklistItem.Evolved]) });
        garden.AdvanceTutorial();
        Assert.Equal(TutorialStep.Done, garden.Tutorial); // the last popup still showing
        garden.DismissPopup();
        garden.AdvanceTutorial();
        Assert.Equal(TutorialStep.Farewell, garden.Tutorial);
        Assert.True(garden.ActTutorial(TutorialStep.Farewell)); // its OK
        Assert.Null(garden.Tutorial);
    }

    [Fact]
    public void ItsTicksActsAndPopupsAreSaved()
    {
        var (garden, stem) = At(TutorialStep.Wait);
        garden.ActChecklist(ChecklistItem.GardenInfo);
        garden.ChecklistCollapsed = true;
        garden.GrowBranch(stem, NodeKind.Stem);
        garden.AdvanceTutorial();
        var loaded = Garden.FromSave(garden.ToSave());
        Assert.Equal(garden.Ticked, loaded.Ticked);
        Assert.Equal(garden.Popup, loaded.Popup);
        Assert.True(loaded.ChecklistCollapsed);
        Assert.Empty(Garden.FromSave(garden.ToSave() with { Checklist = null }).Ticked); // an older save: none
    }
}

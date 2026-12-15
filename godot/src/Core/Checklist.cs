namespace SpaceGarden.Core;

// The tutorial's checklists (Jeremy's plan, Dec 1): a soft one on Wait for Genes, things the player could try while
// the genes come in (the step still moves on once the first upgrade is affordable, done or not), and Next steps, the
// panel that replaced the send-off, with the basics to explore after the tutorial. Each item is a check on the garden
// (or the player's act: the garden info and the Almanac opened, Ambient mode tried), so one already done ticks at once. An item ticks only
// once its parent has, and shows only then; an item with a popup brings one when it ticks (the item's name, a part's
// icon, its text, and OK), queued, one at a time. The words are all here, so they're easy to change.
// (Saves hold the items by name, so items can be added anywhere.)
public enum ChecklistItem
{
    AnotherStem, FourStems, ThreeLabs, Generator, GardenInfo, Almanac, EightFruit, FirstExpansion,
    FifthStem, SixthStem, SecondGenerator, Wildflowers, Wildflower, CoreLink, Bloomlings, Bloomling, Evolution, Evolved, Ambient,
}

// Which list an item is on: the soft one (Wait for Genes), Next steps, or both.
[Flags]
public enum ChecklistList { Soft = 1, Next = 2, Both = Soft | Next }

// One item: its name in the list, its parent (it shows and ticks once that has), its list, the part its popup shows,
// its popup's text (none: no popup), and whether it's listed at the top level all the same (not under its parent).
public sealed record ChecklistEntry(ChecklistItem Item, string Name, ChecklistItem? Parent, ChecklistList List,
    NodeKind Icon, string? Popup, bool Top = false);

public static class Checklist
{
    // In the order they're listed (a child under its parent).
    public static readonly ChecklistEntry[] All =
    [
        new(ChecklistItem.AnotherStem, "Grow another stem", null, ChecklistList.Both, NodeKind.Stem,
            "Stems give you space to grow more flowers."),
        new(ChecklistItem.FourStems, "Grow a total of 4 stems", ChecklistItem.AnotherStem, ChecklistList.Both, NodeKind.Stem,
            "4 stems is your limit. Upgrade your stem capacity by collecting more genes in your core."),
        new(ChecklistItem.ThreeLabs, "Grow a total of 3 labs", ChecklistItem.AnotherStem, ChecklistList.Both, NodeKind.Lab,
            "Labs make genes that let you expand your garden."),
        new(ChecklistItem.Generator, "Grow a generator", ChecklistItem.AnotherStem, ChecklistList.Both, NodeKind.Generator,
            "The more power your flowers have, the more they produce."),
        new(ChecklistItem.GardenInfo, "Check the garden info", null, ChecklistList.Both, NodeKind.Core,
            "Garden info gives you an overview of your entire garden."),
        new(ChecklistItem.Almanac, "Open the Almanac to learn more", null, ChecklistList.Both, NodeKind.Core, null),
        new(ChecklistItem.Ambient, "Try Ambient mode", null, ChecklistList.Both, NodeKind.Core,
            "Space Garden keeps growing while you work. Ambient mode lets it sit quietly on your desktop."), // (Dec 1)
        new(ChecklistItem.EightFruit, "Wait for 10 fruit to grow", null, ChecklistList.Both, NodeKind.Grove,
            "Groves produce growth motes that make your new buds grow faster and produce enhancing fruits on each of your stems and flowers."),
        new(ChecklistItem.FirstExpansion, "Wait for your first expansion to become available", null, ChecklistList.Soft,
            NodeKind.Core, null),
        new(ChecklistItem.FifthStem, "Grow your 5th stem (prune a flower if you need the space)", null, ChecklistList.Next,
            NodeKind.Stem, "Pruning is free, it only costs the time it takes to grow new buds."),
        new(ChecklistItem.SixthStem, "Expand and grow a 6th stem", ChecklistItem.FifthStem, ChecklistList.Next, NodeKind.Stem,
            "If you haven't done it yet, get your second generator before expanding further. A small, powered garden is stronger than a big withering one."),
        new(ChecklistItem.SecondGenerator, "Expand and grow a second generator", null, ChecklistList.Next, NodeKind.Generator,
            "If you don't have enough generators your garden will wither and produce less genes, growth and power."),
        new(ChecklistItem.Wildflowers, "Unlock wildflowers in Expansions", null, ChecklistList.Next, NodeKind.Amplifier,
            "Every new bud has a chance to grow as a random powerful Wildflower. Manual growth always selects a wildflower of the type you selected, automatic growth (started by growth motes) can also become special white wildflowers."),
        new(ChecklistItem.Wildflower, "Grow a wildflower", ChecklistItem.Wildflowers, ChecklistList.Next, NodeKind.Amplifier,
            "Amazing! Your first wildflower grew! If you like it, keep it. If you don't, prune it and another random wildflower will appear later."),
        new(ChecklistItem.CoreLink, "Upgrade your core links in Expansions", ChecklistItem.Wildflowers, ChecklistList.Next,
            NodeKind.Core, null, Top: true),
        new(ChecklistItem.Bloomlings, "Unlock Bloomlings in Expansions", ChecklistItem.CoreLink, ChecklistList.Next,
            NodeKind.Bloomling, "Amazing! Now grow a Bloomling in place of a normal flower.", Top: true), // (Top: Jeremy, Dec 1)
        new(ChecklistItem.Bloomling, "Grow a Bloomling", ChecklistItem.Bloomlings, ChecklistList.Next, NodeKind.Bloomling,
            "You just grew your first Bloomling! Select one of the offered powers to evolve your garden."),
        new(ChecklistItem.Evolution, "Select a Bloomling evolution", ChecklistItem.Bloomling, ChecklistList.Next,
            NodeKind.Bloomling,
            "Wait for your Bloomling to power up. Once it reaches full power, your evolution will become permanently active."),
        new(ChecklistItem.Evolved, "Wait for your Bloomling to evolve", ChecklistItem.Evolution, ChecklistList.Next,
            NodeKind.Bloomling, "When Bloomlings evolve, they turn into a wildflower and apply their evolution to your entire garden."),
    ];

    public static ChecklistEntry Of(ChecklistItem item) => All.First(e => e.Item == item);

    // The list the step shows: the soft one on Wait for Genes, Next steps on the last step; none otherwise.
    public static ChecklistList? ListAt(TutorialStep? step) => step switch
    {
        TutorialStep.Wait => ChecklistList.Soft,
        TutorialStep.Done => ChecklistList.Next,
        _ => null,
    };

    // Whether the checklists are running: from Wait for Genes on (the items tick while Expansions is first bought too).
    public static bool Running(TutorialStep? step) => step >= TutorialStep.Wait;

    // How deep an item sits (0: at the top).
    public static int Depth(ChecklistItem item) => Of(item) is { Parent: { } parent, Top: false } ? Depth(parent) + 1 : 0;

    // Whether the garden has done it (the player's acts, the garden info and the Almanac opened, are in acted).
    public static bool Done(Garden garden, ChecklistItem item, IReadOnlySet<ChecklistItem> acted) => item switch
    {
        ChecklistItem.AnotherStem => Count(garden, NodeKind.Stem) >= 3, // (the first stem and the tutorial's, and one more)
        ChecklistItem.FourStems => Count(garden, NodeKind.Stem) >= 4,
        ChecklistItem.ThreeLabs => Count(garden, NodeKind.Lab) >= 3,
        ChecklistItem.Generator => Count(garden, NodeKind.Generator) >= 1,
        ChecklistItem.GardenInfo or ChecklistItem.Almanac or ChecklistItem.Ambient => acted.Contains(item),
        ChecklistItem.EightFruit => garden.Nodes.Count(n => n.Spec.IsFruit) >= 10, // (10 since Dec 1; the name is the save's)
        ChecklistItem.FirstExpansion => garden.Next(Track.Stems) is { } stem && garden.GeneBalance >= stem.Cost
            || garden.StemsBought > 0 || garden.GeneratorsBought > 0 || garden.CoreBought > 0,
        ChecklistItem.FifthStem => Count(garden, NodeKind.Stem) >= 5,
        ChecklistItem.SixthStem => Count(garden, NodeKind.Stem) >= 6,
        ChecklistItem.SecondGenerator => Count(garden, NodeKind.Generator) >= 2,
        ChecklistItem.Wildflowers => Bought(garden, UpgradeKind.WildFlower),
        ChecklistItem.Wildflower => garden.Tracking.Discovered.Keys.Any(k => NodeSpecs.All[k].IsWild),
        ChecklistItem.CoreLink => Bought(garden, UpgradeKind.CoreLink),
        ChecklistItem.Bloomlings => Bought(garden, UpgradeKind.Bloomling),
        ChecklistItem.Bloomling => garden.Nodes.Any(n => n.IsBloomling) || garden.Evolved.Count > 0,
        ChecklistItem.Evolution => garden.Evolved.Count > 0,
        _ => garden.Evolved.Any(e => e.Bloomed), // Evolved
    };

    // Parts of the kind out in the garden (a wild stand-in counts; buds don't).
    static int Count(Garden garden, NodeKind kind) => garden.Nodes.Count(n => Garden.IsBudOf(n.Spec.Kind, kind));

    // Whether the core track's first upgrade of this kind is bought.
    static bool Bought(Garden garden, UpgradeKind kind) =>
        Array.FindIndex(Tuning.CoreCosts, c => c.Kind == kind) is var at and >= 0 && garden.CoreBought > at;
}

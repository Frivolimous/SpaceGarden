namespace SpaceGarden.Core;

// The Almanac's Basics page (Jeremy, Dec 3): the garden's general rules, one topic each, in Jeremy's words, flat text.
// Every topic shows from the start. The step counts come from Tuning, so the page can't drift from the rules.
public static class Basics
{
    public static readonly IReadOnlyList<(string Title, string Text)> Topics =
    [
        ("Structure",
            "Your garden has one Core that pumps power through your garden, Stems (green) that have 2+ links and Flowers with a specific output such as power, genes or growth.\n"
            + "You have a limit to the amount of stems your garden can have, which limits the size of your garden."),
        ("Power",
            "Every part has a maximum power fill where it has maximum output. A part's output (power, genes, growth or transfer) is proportional to how full it is: half fill, half output. "
            + "Power comes from your Core and Generator (yellow) flowers. You have a limit to the amount of generators your garden can have. Manage your generator count carefully or your garden will wither."),
        ("Motes",
            "Motes are little particles that flow through your garden. There are 3 kinds of motes: Genes (purple) which allow you to unlock new expansions, Growth (orange) which spawns fruits and helps new buds grow faster, and Buffs (white) which increase the effectiveness of buffed flowers. "
            + $"They move in a random walk, choosing a path at random to wander the garden until they either reach their destination or take {Tuning.BlobMaxHops} steps (buff motes only take {Tuning.BufferReach} steps)."),
        ("Growing your garden",
            "You can manually grow your garden by selecting an open stem. Growth motes that hit a part with an open link have a chance of spawning a new random stem or flower. "
            + "Stem and flower buds form slowly on their own or faster with the help of growth motes, while fruit only grow through growth motes."),
        ("Fruit",
            "Smaller shapes that hang off of stems or flowers are called Fruit. On stems, leaves reduce the power drain while on Flowers, other kinds of fruit increase the part's output."),
        ("Genes and Expansions",
            "Genes that reach your core can be spent to increase your stem or generator slots, give you new wildflowers or Bloomlings or unlock other more advanced mechanics. "
            + "Because gene motes wander randomly at each fork, placing labs as close as possible to your core gives your genes the highest chance of reaching your core."),
        ("Wildflowers",
            "While a wildflower slot is free, each new bud has a chance to grow wild. A bud you plant can become a wildflower of the selected kind. "
            + "A bud started by a growth mote can become any kind, including special white wildflowers that can't be grown otherwise."),
        ("Pruning",
            "Whenever you want to reorganize your garden you can prune freely. Pruning frees any used slot, including wildflower slots. "
            + "If you get a wildflower you don't like, you can \"reroll\" the type or location by pruning and waiting for another flower to grow instead."),
        ("Bloomlings and evolutions",
            "Plant your Bloomling in your garden then select an evolution type. Once your Bloomling's power fills the evolution will be permanently active, even if you prune the resulting wildflower. "
            + "Be careful when planting your Bloomling! It requires a lot of power and a poorly placed Bloomling might wither an entire branch of your garden."),
    ];
}

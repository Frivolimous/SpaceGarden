namespace SpaceGarden.Core.Tests;

// Drag to scroll (the Almanac): a small move is still a click; past the threshold the page follows the pointer.
public class DragScrollTests
{
    // (The Codex's other change of Dec 1, its sections, beside it.)
    [Fact]
    public void Codex_sections_split_the_parts_into_structure_and_flowers()
    {
        CodexSection Of(NodeKind kind) => NodeSpecs.SectionOf(NodeSpecs.All[kind]);
        foreach (var kind in new[] { NodeKind.Core, NodeKind.Stem, NodeKind.Bloomling, NodeKind.Hub })
            Assert.Equal(CodexSection.Structure, Of(kind));
        foreach (var kind in new[] { NodeKind.Grove, NodeKind.Lab, NodeKind.Generator, NodeKind.Home })
            Assert.Equal(CodexSection.Flowers, Of(kind));
        foreach (var spec in NodeSpecs.All.Values.Where(s => s.IsWild))
            Assert.Equal(CodexSection.Wildflowers, Of(spec.Kind));
        foreach (var spec in NodeSpecs.All.Values.Where(s => s.IsFruit))
            Assert.Equal(CodexSection.Fruit, Of(spec.Kind));
        // Every kind is one of those named above.
        var named = new HashSet<NodeKind> { NodeKind.Core, NodeKind.Stem, NodeKind.Bloomling, NodeKind.Hub, NodeKind.Grove, NodeKind.Lab, NodeKind.Generator, NodeKind.Home };
        Assert.All(NodeSpecs.All.Values, s => Assert.True(s.IsWild || s.IsFruit || named.Contains(s.Kind), s.Kind.ToString()));
    }

    [Fact]
    public void A_press_that_barely_moves_is_a_click()
    {
        var drag = new DragScroll(6);
        drag.Press(100, 40);
        Assert.Null(drag.Move(104));
        Assert.Null(drag.Move(95));
        Assert.False(drag.Dragging);
        Assert.True(drag.Release());
    }

    [Fact]
    public void Past_the_threshold_the_page_follows_the_pointer()
    {
        var drag = new DragScroll(6);
        drag.Press(100, 40);
        Assert.Equal(20, drag.Move(120)); // dragged down: the page shows what is further up
        Assert.True(drag.Dragging);
        Assert.Equal(70, drag.Move(70)); // dragged up: further down
        Assert.False(drag.Release()); // not a click
    }

    [Fact]
    public void Once_a_drag_it_stays_one_even_back_within_the_threshold()
    {
        var drag = new DragScroll(6);
        drag.Press(100, 40);
        drag.Move(130);
        Assert.Equal(38, drag.Move(102));
        Assert.True(drag.Dragging);
        Assert.False(drag.Release());
    }

    [Fact]
    public void Stopped_at_the_end_it_turns_back_at_once()
    {
        var drag = new DragScroll(6);
        drag.Press(100, 10);
        Assert.Equal(-40, drag.Move(150)); // past the top: the page stops at 0
        drag.Stopped(150, 0);
        Assert.Equal(5, drag.Move(145));
        Assert.True(drag.Dragging);
    }

    [Fact]
    public void Nothing_moves_without_a_press_and_a_new_press_starts_afresh()
    {
        var drag = new DragScroll(6);
        Assert.Null(drag.Move(300));
        Assert.False(drag.Release());
        drag.Press(10, 0);
        drag.Move(50);
        drag.Release();
        drag.Press(200, 100);
        Assert.False(drag.Dragging);
        Assert.Null(drag.Move(203));
    }
}

// The evolutions' effect lines, in the Codex's words (Jeremy, Dec 2).
public class EvolutionTextTests
{
    static string Text(EvolutionKind kind, int level = 1) => Evolutions.All[kind].Effect.At(level).Text;

    [Fact]
    public void Effect_lines_read_as_agreed()
    {
        Assert.Equal("Core makes ×2 power, sends it ×2 faster and holds ×1.5 more", Text(EvolutionKind.BuildYourCore));
        Assert.Equal("+1 core link, core sends power ×2 faster", Text(EvolutionKind.SecondPath));
        Assert.Equal("Stems send power ×2 faster and hold ×2 more", Text(EvolutionKind.LongStemmed));
        Assert.Equal("Motes avoid dead-end branches 50% of the time (always at II)", Text(EvolutionKind.SmartParticles));
        Assert.Equal("Motes always avoid dead-end branches", Text(EvolutionKind.SmartParticles, 2));
        Assert.Equal("Labs' gene motes carry ×1.5 genes, labs drain ×1.5 power", Text(EvolutionKind.RapidEvolution));
        Assert.Equal("+2 generator slots, generators send power ×2 faster", Text(EvolutionKind.MorePower));
        Assert.Equal("All generators, wild ones too, make ×2 power", Text(EvolutionKind.PulsarPower));
        Assert.Equal("+2 wildflower slots, wildflower output +25%", Text(EvolutionKind.WildBloom));
        Assert.Equal("Buffs from the Buffer Flower and Glow Fruit give +50% output", Text(EvolutionKind.ResonantFrequency));
        // Higher levels give the totals.
        Assert.Equal("Core makes ×3 power, sends it ×3 faster and holds ×2 more", Text(EvolutionKind.BuildYourCore, 2));
        Assert.Equal("Buffs from the Buffer Flower and Glow Fruit give +100% output", Text(EvolutionKind.ResonantFrequency, 2));
    }
}

// The Basics page (Jeremy, Dec 3): flat text, and its numbers the rules' own.
public class BasicsTests
{
    [Fact]
    public void Topics_are_flat_text_with_the_rules_numbers()
    {
        Assert.Equal(9, Basics.Topics.Count);
        Assert.Equal(Basics.Topics.Count, Basics.Topics.Select(t => t.Title).Distinct().Count());
        foreach (var (title, text) in Basics.Topics)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), title);
            Assert.DoesNotContain("*", text);
            Assert.DoesNotContain("[", text); // no bbcode
            Assert.DoesNotContain("  ", text);
        }
        string motes = Basics.Topics.Single(t => t.Title == "Motes").Text;
        Assert.Contains($"take {Tuning.BlobMaxHops} steps", motes);
        Assert.Contains($"only take {Tuning.BufferReach} steps", motes);
    }
}

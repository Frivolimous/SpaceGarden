namespace SpaceGarden.Core.Tests;

// Drag to scroll (the Almanac): a small move is still a click; past the threshold the page follows the pointer.
public class DragScrollTests
{
    // (The Codex's other change of Dec 1, its sections, beside it.)
    [Fact]
    public void Codex_sections_split_the_parts_into_structure_and_flowers()
    {
        CodexSection Of(NodeKind kind) => NodeSpecs.SectionOf(NodeSpecs.All[kind]);
        foreach (var kind in new[] { NodeKind.Core, NodeKind.Stem, NodeKind.Seedling, NodeKind.Hub })
            Assert.Equal(CodexSection.Structure, Of(kind));
        foreach (var kind in new[] { NodeKind.Grove, NodeKind.Lab, NodeKind.Generator })
            Assert.Equal(CodexSection.Flowers, Of(kind));
        foreach (var spec in NodeSpecs.All.Values.Where(s => s.IsWild))
            Assert.Equal(CodexSection.Wildflowers, Of(spec.Kind));
        foreach (var spec in NodeSpecs.All.Values.Where(s => s.IsFruit))
            Assert.Equal(CodexSection.Fruit, Of(spec.Kind));
        // Every kind is one of those named above.
        var named = new HashSet<NodeKind> { NodeKind.Core, NodeKind.Stem, NodeKind.Seedling, NodeKind.Hub, NodeKind.Grove, NodeKind.Lab, NodeKind.Generator };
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

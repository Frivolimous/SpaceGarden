using Godot;

namespace SpaceGarden;

// The Crawlers window (Jeremy, Dec 4): the Crawlers view's list in a window of its own, as the Mote paths window, open
// while that view is on, dragged by its header, its ✕ ending the view. Its note counts the crawlers. The first time
// beside the info panel, then where it was left.
public partial class CrawlersWindow : FloatingWindow
{
    CrawlerList list = null!;

    // Hovering a row (the crawler, or none as the pointer leaves); tapping one.
    public event Action<Crawler?>? Hovered;
    public event Action<Crawler>? Picked;
    // Its header's skill-map button (7d; DESIGN.md: the map opens from the Wisdom header or a Home's card).
    public event Action? SkillMapPressed;

    // The crawler selected now (its row lit).
    public Crawler? Selected { set => list.Selected = value; }

    public CrawlersWindow() : base("Crawlers", "Close (ends the Crawlers view)") { }

    // (The list carries its own padding, as the cards do; built again at a new text size.)
    protected override void BuildPage()
    {
        PadBody(0, 0, 0, 0);
        list = new CrawlerList();
        list.Hovered += c => Hovered?.Invoke(c);
        list.Picked += c => Picked?.Invoke(c);
        Column.AddChild(list);
        HeaderButton(WindowGlyph.SkillMap, "Skill map: spend wisdom").Pressed += () => SkillMapPressed?.Invoke();
        list.SetShown(IsOpen);
    }

    protected override void Opened() => list.SetShown(true);

    // Every frame (pointer and screen in the layer's units): placed, and its rows brought up to date.
    public void Update(Garden garden, Vector2 pointer, Vector2 screen, double delta)
    {
        list.SetShown(IsOpen);
        Place(pointer, screen, GetCombinedMinimumSize());
        if (!IsOpen || !Visible) return;
        Fill(garden, delta);
    }

    // Its rows filled before it opens, so it is measured at its size (to set it down beside the info panel).
    public void Prime(Garden garden)
    {
        list.SetShown(true);
        list.RefreshNow();
        Fill(garden, 0);
    }

    void Fill(Garden garden, double delta)
    {
        int count = garden.Colony.Crawlers.Count;
        // (Wisdom since 7d: the balance and its rate now, as DESIGN.md's Display has it.)
        var colony = garden.Colony;
        Note.Text = (count == 1 ? "1 live" : $"{count} live")
            + $"  ·  Wisdom: {OfCap(colony.Wisdom, colony.WisdomCap)} (+{colony.WisdomPerMinute:0.#}/min)";
        NoteFull(colony.Wisdom >= colony.WisdomCap ? UiStyle.KindInk(NodeKind.Home) : null);
        list.Update(garden, delta);
    }
}

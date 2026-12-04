using Godot;

namespace SpaceGarden;

// The Mote paths window (Jeremy, Dec 4, from the beta): open while the Mote paths view is on, a window of its own,
// dragged by its header, its ✕ ending the view. Its rows are a headless card's (Card.ShowMotes: genes, growth and buffs
// made, used, the share used and what Amplifiers add). The first time beside the info panel, then where it was left.
public partial class MotePathsWindow : FloatingWindow
{
    Card card = null!;

    public MotePathsWindow() : base("Mote paths", "Close (ends the Mote paths view)") { }

    // (The card carries its own padding.)
    protected override void BuildPage()
    {
        PadBody(0, 0, 0, 0);
        card = new Card(headless: true);
        card.Inline();
        Column.AddChild(card);
        card.ShowMotes();
    }

    protected override void Opened() => card.RefreshNow();

    public void RefreshNow() => card.RefreshNow();

    // Every frame (pointer and screen in the layer's units): placed, and its rows brought up to date.
    public void Update(Garden garden, double growthSpeed, Vector2 pointer, Vector2 screen, double delta)
    {
        Place(pointer, screen, GetCombinedMinimumSize());
        if (!IsOpen || !Visible) return;
        card.Update(garden, growthSpeed, delta);
    }
}

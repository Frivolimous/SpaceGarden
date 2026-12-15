using Godot;

namespace SpaceGarden;

// A Bloomling's choice (DESIGN.md, Tending commands: "Select evolution"): once it has taken in 200, tapping it opens a
// half ring of round buttons under it (over it if there's no room below), in the core menu's look, one for each
// evolution it offers, each showing the shape of the flower it blooms into, in its role hue. The one under the pointer
// shows a small card beside the ring: its name, what it does, and the wildflower it blooms into. A pick chooses it;
// another tap, a tap elsewhere or Escape closes it (the widget sees to those).
public partial class EvolutionMenu : Control
{
    public event Action<EvolutionKind>? Picked;

    const float Gap = 12; // between the Bloomling's edge and the slots' inner edge
    const float Step = 44; // degrees between neighbouring slots

    readonly List<EvolutionButton> buttons = new();
    PanelContainer card = null!;
    Label name = null!, does = null!, becomes = null!;
    Tween? fade;

    public bool IsOpen { get; private set; }
    // Whether it opened over the Bloomling (no room below): its toolbar goes below it then.
    public bool Above { get; private set; }
    public PlantNode? Bloomling { get; private set; }
    // Dev aid (--tap=bloomling): the slot whose card shows as if the pointer were on it, for a screenshot.
    public int? Labelled;

    public EvolutionMenu()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        Build();
    }

    // At a new text size: its card made again, and its slots too if it's open.
    public void Restyle(Garden garden)
    {
        foreach (var b in buttons) b.QueueFree();
        buttons.Clear();
        RemoveChild(card);
        card.QueueFree();
        Build();
        if (IsOpen && Bloomling != null) Open(garden, Bloomling);
    }

    void Build()
    {
        var style = UiStyle.Panel(); // (ui-style.md 3.5)
        card = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        card.AddThemeStyleboxOverride("panel", style);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        card.AddChild(column);
        Label Line(LabelSettings settings)
        {
            var label = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = settings };
            column.AddChild(label);
            return label;
        }
        name = Line(UiStyle.FontTitle(UiStyle.Text));
        does = Line(UiStyle.FontBody());
        becomes = Line(UiStyle.FontSmall());
        AddChild(card);
    }

    // Opens on a Bloomling waiting for its choice, with a slot for each evolution it offers.
    public void Open(Garden garden, PlantNode bloomling)
    {
        Bloomling = bloomling;
        foreach (var b in buttons) b.QueueFree();
        buttons.Clear();
        foreach (var kind in bloomling.Offers ?? [])
        {
            var button = new EvolutionButton(kind, garden.Taken(kind) + 1);
            button.Pressed += () => Picked?.Invoke(kind);
            buttons.Add(button);
            AddChild(button);
        }
        MoveChild(card, -1);
        if (IsOpen) return;
        IsOpen = true;
        if (!Visible) Modulate = Colors.Transparent;
        Visible = true;
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 1);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Bloomling = null;
        Labelled = null;
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 0);
        fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // Whether the pointer is on one of its slots (in its layer's units).
    public bool Over(Vector2 point) => IsOpen && buttons.Any(b => b.GetGlobalRect().Grow(2).HasPoint(point));

    // Lays the slots out round the Bloomling, below it if they fit there, and shows the card of the one under the
    // pointer.
    public void Follow(Vector2 at, float radius, Vector2 viewport)
    {
        int n = buttons.Count;
        // (At the text size: the discs and their spacing grow with it; the Bloomling's own size is the plant's.)
        float s = UiStyle.Scale;
        float slot = EvolutionButton.Radius * s, apart = 8 * s;
        float ring = Mathf.Max(radius + Gap * s + slot, n > 1 ? (slot + 3 * s) / Mathf.Sin(Mathf.DegToRad(Step) / 2) : 0);
        // Below if the slots and the card beyond them fit there.
        bool above = Above = at.Y + ring + slot + apart + card.GetCombinedMinimumSize().Y + apart > viewport.Y;
        float sign = above ? -1 : 1;
        for (int i = 0; i < n; i++)
        {
            float degrees = 90 + (n - 1) * Step / 2 - i * Step;
            var spot = at + new Vector2(Mathf.Cos(Mathf.DegToRad(degrees)), sign * Mathf.Sin(Mathf.DegToRad(degrees))) * ring;
            var size = buttons[i].CustomMinimumSize;
            buttons[i].Position = (spot - size / 2).Clamp(new Vector2(4, 4), viewport - size - new Vector2(4, 4));
            buttons[i].Size = size;
        }

        var hovered = buttons.FirstOrDefault(b => b.Hover)
            ?? (Labelled is { } l && l < buttons.Count ? buttons[l] : null);
        card.Visible = hovered != null;
        if (hovered == null) return;
        var spec = Evolutions.All[hovered.Kind];
        name.Text = Evolutions.Name(hovered.Kind, hovered.Level);
        name.LabelSettings.FontColor = UiStyle.KindInk(GardenView.Rgb(spec.Rgb));
        does.Text = spec.Effect.At(hovered.Level).Text; // in all, at that level (a repeat adds level I's again)
        string flower = NodeSpecs.All[spec.Becomes].Name;
        becomes.Text = $"Blooms into {Tracking.Article(flower).ToLowerInvariant()} {flower}"
            + (spec.Unlocks && hovered.Level == 1 ? $"; {flower}s can then grow wild" : "");
        var cardSize = card.GetCombinedMinimumSize();
        // Beyond the ring, on the far side from the Bloomling, under the hovered disc but clear of them all: its edge 8
        // px beyond the farthest disc (the middle one, on a ring of three).
        var centre = hovered.Position + hovered.Size / 2;
        float far = above ? buttons.Min(b => b.Position.Y + b.Size.Y / 2) - slot - apart - cardSize.Y
            : buttons.Max(b => b.Position.Y + b.Size.Y / 2) + slot + apart;
        var place = new Vector2(centre.X - cardSize.X / 2, far);
        card.Position = place.Clamp(new Vector2(4, 4), viewport - cardSize - new Vector2(4, 4));
        card.Size = cardSize;
    }
}

// One evolution's slot: a disc in the core menu's look, the shape of its flower in its role hue.
public partial class EvolutionButton : Control
{
    public event Action? Pressed;
    public readonly EvolutionKind Kind;
    public readonly int Level;
    public bool Hover { get; private set; }

    public const float Radius = 18;

    public EvolutionButton(EvolutionKind kind, int level)
    {
        Kind = kind;
        Level = level;
        CustomMinimumSize = new Vector2(UiStyle.Px(Radius * 2 + 2), UiStyle.Px(Radius * 2 + 2));
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { Hover = true; QueueRedraw(); };
        MouseExited += () => { Hover = false; QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        AcceptEvent();
        Pressed?.Invoke();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        var spec = Evolutions.All[Kind];
        var hue = GardenView.Rgb(spec.Rgb);
        // Its kind's border, ink @ 0.60 (ui-style.md 3.5); full under the pointer.
        UiStyle.DrawDisc(this, c, Radius, UiStyle.KindInk(hue) with { A = Hover ? 1 : 0.60f }, Hover ? ToolButton.Stroke : 1);
        ToolButton.DrawShape(this, c, NodeSpecs.All[spec.Becomes].Shape, 9, hue);
        // A repeat's level, small in the corner.
        UiStyle.ResetScale(this); // (sized already)
        if (Level > 1)
            DrawString(UiStyle.SemiBold, c + new Vector2(7, 15) * UiStyle.Scale, Level == 2 ? "II" : Level == 3 ? "III" : $"{Level}",
                HorizontalAlignment.Left, -1, UiStyle.SizeLabel, UiStyle.TextDim);
    }
}

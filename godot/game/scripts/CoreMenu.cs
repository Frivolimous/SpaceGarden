using Godot;

namespace SpaceGarden;

// The core's menu (DESIGN.md, Information display): a half ring of round buttons under the core (over it if there's
// no room below), so the space above stays clear for the core's toolbar and the shaping bar. Each slot's name shows
// in a chip beyond it while the pointer is on it. Slots are spread evenly round the half ring and it widens as more join
// (Research joined in step 5b). It fades in and out; the widget opens it on a tap of the core and closes it on
// another, a tap anywhere else, Escape or a pick.
public partial class CoreMenu : Control
{
    public event Action<Tool>? Picked;

    // The slots, in order round the ring from left to right.
    static readonly (Tool Tool, string Label)[] Slots =
    [
        (Tool.Info, "Garden info"), (Tool.Almanac, "Almanac"), (Tool.Research, "Expansions"), (Tool.Build, "Tending mode"),
        (Tool.Ambient, $"Ambient ({Hotkey.Name})"), (Tool.Minimise, "Minimize"), (Tool.Settings, "Settings"),
    ];

    const float Gap = 14; // between the core's edge and the slots' inner edge
    const float Spread = 150; // the most of the half ring the slots fill, in degrees
    const float MaxStep = 36; // degrees between neighbouring slots, at most

    readonly List<ToolButton> buttons = new();
    PanelContainer chip = null!;
    Label label = null!;
    Tween? fade;

    public bool IsOpen { get; private set; }

    // Dev aid (--coremenu=NAME): a slot whose name shows as if the pointer were on it, for a screenshot.
    public Tool? Labelled;

    // Whether it opened over the core (no room below).
    public bool Above { get; private set; }

    public CoreMenu()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        Build();
    }

    // At a new text size: its discs and chip made again (the widget lights, dots and beckons them every frame).
    public void Restyle()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        buttons.Clear();
        Build();
    }

    void Build()
    {
        foreach (var (tool, _) in Slots)
        {
            var button = new ToolButton(tool, disc: true);
            button.Pressed += () => Picked?.Invoke(tool);
            buttons.Add(button);
            AddChild(button);
        }
        // The slot's name under the pointer: a chip, just beyond its disc (ui-style.md 3.5).
        label = new Label { MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontSmallStrong(UiStyle.Text) };
        chip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        chip.AddThemeStyleboxOverride("panel", UiStyle.Chip());
        chip.AddChild(label);
        AddChild(chip);
    }

    public void Open()
    {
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
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 0);
        fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // A slot that switches something on (Info, Build) is lit while it's on.
    public void SetActive(Tool tool, bool on)
    {
        foreach (var button in buttons)
            if (button.Tool == tool) button.Active = on;
    }

    // An alert: a small red dot on a slot whose panel has something waiting (Research, an upgrade affordable).
    public void SetDot(Tool tool, bool on)
    {
        foreach (var button in buttons)
            if (button.Tool == tool) button.Dot = on;
    }

    // A slot the tutorial holds back for now (Build, Research): greyed, and a tap does nothing.
    public void SetEnabled(Tool tool, bool on)
    {
        foreach (var button in buttons)
            if (button.Tool == tool) button.Enabled = on;
    }

    // The tutorial's beckon on a slot (or none).
    public void SetBeckon(Tool? tool)
    {
        foreach (var button in buttons) button.Beckon = button.Tool == tool;
    }

    // Where its slots are while it's open (in the menu's layer's units), to keep the cards clear of it.
    public Rect2? Extent()
    {
        if (!IsOpen) return null;
        var rect = buttons[0].GetGlobalRect();
        foreach (var button in buttons) rect = rect.Merge(button.GetGlobalRect());
        return rect;
    }

    // Whether the pointer is on one of its slots (in the menu's layer's units).
    public bool Over(Vector2 point) => IsOpen && buttons.Any(b => b.GetGlobalRect().Grow(2).HasPoint(point));

    // Lays the slots out round the core, below it if they fit there, and shows the name of the one under the pointer.
    public void Follow(Vector2 core, float coreRadius, Vector2 viewport)
    {
        int n = buttons.Count;
        float step = n > 1 ? Mathf.Min(MaxStep, Spread / (n - 1)) : 0;
        // (At the text size: the discs, and the ring round the core, grow with it; the core's own size is the plant's.)
        float s = UiStyle.Scale;
        float slot = ToolButton.DiscRadius * s, old = OldSlot * s;
        // Far enough out that neighbouring slots don't touch: the ring the 16 px discs had, out by the 2 px they grew
        // (ui-style.md change 9: the same angles).
        float ring = Mathf.Max(coreRadius + Gap * s + old, n > 1 ? (old + 3 * s) / Mathf.Sin(Mathf.DegToRad(step) / 2) : 0)
            + (slot - old);
        Above = core.Y + ring + slot + 24 * s > viewport.Y;
        float sign = Above ? -1 : 1;
        for (int i = 0; i < n; i++)
        {
            // From the left round the bottom to the right (or round the top, if above).
            float degrees = 90 + (n - 1) * step / 2 - i * step;
            var at = core + new Vector2(Mathf.Cos(Mathf.DegToRad(degrees)), sign * Mathf.Sin(Mathf.DegToRad(degrees))) * ring;
            var size = buttons[i].CustomMinimumSize;
            buttons[i].Position = (at - size / 2).Clamp(new Vector2(4, 4), viewport - size - new Vector2(4, 4));
            buttons[i].Size = size;
        }

        var hovered = buttons.FirstOrDefault(b => b.Hover) ?? buttons.FirstOrDefault(b => b.Tool == Labelled);
        chip.Visible = hovered != null;
        if (hovered == null) return;
        label.Text = Slots[buttons.IndexOf(hovered)].Label;
        var chipSize = chip.GetCombinedMinimumSize();
        var centre = hovered.Position + hovered.Size / 2;
        // Centred on the line from the core through the disc, its near edge ChipGap beyond the disc's outer edge.
        var outward = (centre - core).Normalized();
        float reach = Mathf.Abs(outward.X) * chipSize.X / 2 + Mathf.Abs(outward.Y) * chipSize.Y / 2;
        var spot = centre + outward * (slot + UiStyle.ChipGap + reach) - chipSize / 2;
        chip.Position = spot.Clamp(new Vector2(4, 4), viewport - chipSize - new Vector2(4, 4));
        chip.Size = chipSize;
    }

    const float OldSlot = 16; // the discs' radius before they grew to the evolution menu's (the ring keeps its angles)
}

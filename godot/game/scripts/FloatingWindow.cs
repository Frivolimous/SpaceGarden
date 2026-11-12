using Godot;

namespace SpaceGarden;

// A window of its own over the desktop (the Almanac, the Research panel): a header with its title, a short note beside
// it and a ✕, moved by dragging the header. Only its slot in the core's menu or its ✕ opens and closes it: it stays
// open whatever else happens (clicks elsewhere, the focus going, Escape), out of sight only while the garden isn't
// Active (nothing but the core takes clicks then), and keeps its place until the garden quits.
public partial class FloatingWindow : PanelContainer
{
    public event Action? CloseRequested;

    protected static readonly Color Ink = UiStyle.Text, Dim = UiStyle.TextDim;
    protected static readonly Color Tint = UiStyle.Accent;

    // Its page, under the header; and the note beside its title.
    protected readonly VBoxContainer Column;
    protected readonly Label Note;
    readonly HBoxContainer Bar;
    Tween? fade;
    Vector2? grab; // while the header is held: where on the window the pointer took it
    bool away;

    public bool IsOpen { get; private set; }

    // Whether it has been set down yet (later it opens where it was left).
    public bool Placed { get; private set; }

    // Being moved: it takes the pointer even off its edge.
    public virtual bool Dragging => grab != null;

    public FloatingWindow(string title, string closeTip)
    {
        MouseFilter = MouseFilterEnum.Stop; // a click on it stays on it, and the wheel scrolls it
        Visible = false;
        var style = UiStyle.Panel();
        style.ContentMarginTop = 4;
        style.ContentMarginBottom = 2;
        AddThemeStyleboxOverride("panel", style);
        Column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        Column.AddThemeConstantOverride("separation", 4);
        AddChild(Column);

        // The header: its title and note, to drag it by, and the ✕.
        var bar = Bar = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Move };
        bar.AddThemeConstantOverride("separation", 10);
        Column.AddChild(bar);
        bar.AddChild(new Label
        {
            Text = title,
            MouseFilter = MouseFilterEnum.Ignore,
            LabelSettings = UiStyle.FontTitle(Tint),
        });
        Note = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            LabelSettings = UiStyle.FontSmall(Dim),
        };
        bar.AddChild(Note);
        var close = new WindowControl(WindowGlyph.Close) { TooltipText = closeTip };
        close.Pressed += () => CloseRequested?.Invoke();
        bar.AddChild(close);
        bar.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
            grab = bar.GetGlobalRect().Position + press.Position - Position;
            AcceptEvent();
        };
    }

    // A small drawn control in the header, before the close (the Expansions panel's minimise).
    protected WindowControl HeaderButton(WindowGlyph glyph, string tip)
    {
        var button = new WindowControl(glyph) { TooltipText = tip };
        Bar.AddChild(button);
        Bar.MoveChild(button, Bar.GetChildCount() - 2);
        return button;
    }

    // Opens it, set down at spot the first time (later it opens where it was left).
    public void Open(Vector2 spot)
    {
        if (IsOpen) return;
        IsOpen = true;
        if (!Placed) Position = spot;
        Placed = true;
        Opened();
        if (away) return;
        FadeIn();
    }

    // Just opened: a chance to refresh its page.
    protected virtual void Opened() { }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        LetGo();
        FadeOut();
    }

    // Out of sight while the garden isn't Active, and back as it was after.
    public void SetAway(bool value)
    {
        if (value == away) return;
        away = value;
        LetGo();
        if (!IsOpen) return;
        if (away) FadeOut();
        else FadeIn();
    }

    // The pointer let go of whatever it held on the window.
    protected virtual void LetGo() => grab = null;

    void FadeIn()
    {
        if (!Visible) Modulate = Colors.Transparent;
        Visible = true;
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 1);
    }

    void FadeOut()
    {
        fade?.Kill();
        fade = UiStyle.Fade(this, this, 0);
        fade.TweenCallback(Callable.From(() => Visible = false));
    }

    // Whether the pointer is on it (in its layer's units).
    public bool Catches(Vector2 point) => Visible && IsOpen && GetGlobalRect().HasPoint(point);

    // Every frame: follows the pointer while its header is held (polled, as the widget polls the pointer: no events
    // arrive while clicks fall through), and keeps it on the screen at this size (or the screen's, if smaller).
    protected void Place(Vector2 pointer, Vector2 screen, Vector2 size)
    {
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) LetGo();
        if (grab is { } offset) Position = pointer - offset;
        var room = (screen - new Vector2(8, 8)).Max(CustomMinimumSize);
        Size = size.Min(room);
        Position = Position.Clamp(new Vector2(4, 4), (screen - Size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
    }
}

// A small button that asks before it acts (Jeremy, Nov 3: "delete -> confirm delete"): the first click turns it into
// its Confirm text, in red, for ConfirmSeconds; a second click in that time fires Confirmed; otherwise it goes back.
public partial class ConfirmButton : Button
{
    public event Action? Confirmed;

    const double ConfirmSeconds = 3;
    static readonly Color Calm = UiStyle.TextDim, Alarm = UiStyle.Danger;

    readonly string label, confirm;
    double armed;

    // (An empty label draws a small bin instead, as the Almanac's Delete: Jeremy, Nov 3.)
    public ConfirmButton(string label, string confirm, string tooltip)
    {
        this.label = label;
        this.confirm = confirm;
        Text = label;
        if (label == "") CustomMinimumSize = new Vector2(22, 20);
        TooltipText = tooltip;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        UiStyle.ButtonFont(this, true, UiStyle.SizeSmall);
        Paint(Calm);
        Pressed += () =>
        {
            if (armed > 0)
            {
                Disarm();
                Confirmed?.Invoke();
                return;
            }
            armed = ConfirmSeconds;
            Text = this.confirm;
            Paint(Alarm);
        };
    }

    // As a quiet button: a faint rounded outline, a touch brighter under the pointer (the Hub's Reset levels).
    public void Outlined()
    {
        Flat = false;
        StyleBoxFlat Box(Color border, Color back)
        {
            var box = new StyleBoxFlat
            {
                BgColor = back, BorderColor = border, AntiAliasing = true,
                ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 2, ContentMarginBottom = 3,
            };
            box.SetBorderWidthAll(1);
            box.SetCornerRadiusAll(UiStyle.RadiusPill);
            return box;
        }
        AddThemeStyleboxOverride("normal", Box(UiStyle.Edge, Colors.Transparent));
        AddThemeStyleboxOverride("hover", Box(UiStyle.TextFaint, UiStyle.HoverFill));
        AddThemeStyleboxOverride("pressed", Box(UiStyle.TextFaint, UiStyle.PressFill));
    }

    void Paint(Color colour)
    {
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
            AddThemeColorOverride(state, state == "font_color" ? colour : colour.Lightened(0.25f));
    }

    void Disarm()
    {
        armed = 0;
        Text = label;
        Paint(Calm);
    }

    public override void _Process(double delta)
    {
        if (armed > 0 && (armed -= delta) <= 0) Disarm();
        if (label == "") QueueRedraw(); // (the bin brightens under the pointer)
    }

    // The bin, while it isn't asking: a lid with a handle over a tapering can with two ribs.
    public override void _Draw()
    {
        if (label != "" || armed > 0) return;
        var c = Size / 2;
        var ink = IsHovered() ? Alarm : Calm;
        DrawLine(c + new Vector2(-5.5f, -4), c + new Vector2(5.5f, -4), ink, 1.4f, true);
        DrawLine(c + new Vector2(-1.5f, -5.5f), c + new Vector2(1.5f, -5.5f), ink, 1.4f, true);
        DrawPolyline([c + new Vector2(-4, -3), c + new Vector2(-3.2f, 5), c + new Vector2(3.2f, 5), c + new Vector2(4, -3)], ink, 1.3f, true);
        DrawLine(c + new Vector2(-1.2f, -1), c + new Vector2(-1, 3.5f), ink, 1, true);
        DrawLine(c + new Vector2(1.2f, -1), c + new Vector2(1, 3.5f), ink, 1, true);
    }
}

public enum WindowGlyph { Close, Minimise, Restore }

// A window's control, drawn rather than typed (ui-style.md 2.6): close two 10 px diagonals, minimise a 10 px line at
// the middle, restore a 10 × 8 rectangle; TextDim, Text under the pointer on a HoverFill circle, in a 24 px button.
public partial class WindowControl : Control
{
    public event Action? Pressed;

    const float Size24 = 24, HoverRadius = 12, Half = 5; // half of the 10 px strokes

    WindowGlyph glyph;
    bool hover;

    public WindowGlyph Glyph
    {
        get => glyph;
        set { glyph = value; QueueRedraw(); }
    }

    public WindowControl(WindowGlyph glyph)
    {
        this.glyph = glyph;
        CustomMinimumSize = new Vector2(Size24, Size24);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => { hover = true; QueueRedraw(); };
        MouseExited += () => { hover = false; QueueRedraw(); };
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
        if (hover) DrawCircle(c, HoverRadius, UiStyle.HoverFill);
        var ink = hover ? UiStyle.Text : UiStyle.TextDim;
        const float w = ToolButton.Stroke;
        switch (glyph)
        {
            case WindowGlyph.Close:
                DrawLine(c + new Vector2(-Half, -Half), c + new Vector2(Half, Half), ink, w, true);
                DrawLine(c + new Vector2(Half, -Half), c + new Vector2(-Half, Half), ink, w, true);
                break;
            case WindowGlyph.Minimise:
                DrawLine(c + new Vector2(-Half, 0), c + new Vector2(Half, 0), ink, w, true);
                break;
            case WindowGlyph.Restore: // 10 × 8, corners radius 1.5
                DrawRounded(this, new Rect2(c - new Vector2(Half, 4), new Vector2(2 * Half, 8)), 1.5f, ink, w);
                break;
        }
    }

    // A rounded rectangle's outline: four sides and four quarter arcs.
    public static void DrawRounded(CanvasItem on, Rect2 r, float radius, Color ink, float width)
    {
        var (a, b) = (r.Position, r.End);
        on.DrawLine(new(a.X + radius, a.Y), new(b.X - radius, a.Y), ink, width, true);
        on.DrawLine(new(a.X + radius, b.Y), new(b.X - radius, b.Y), ink, width, true);
        on.DrawLine(new(a.X, a.Y + radius), new(a.X, b.Y - radius), ink, width, true);
        on.DrawLine(new(b.X, a.Y + radius), new(b.X, b.Y - radius), ink, width, true);
        on.DrawArc(new(a.X + radius, a.Y + radius), radius, Mathf.Pi, Mathf.Pi * 1.5f, 6, ink, width, true);
        on.DrawArc(new(b.X - radius, a.Y + radius), radius, Mathf.Pi * 1.5f, Mathf.Tau, 6, ink, width, true);
        on.DrawArc(new(b.X - radius, b.Y - radius), radius, 0, Mathf.Pi / 2, 6, ink, width, true);
        on.DrawArc(new(a.X + radius, b.Y - radius), radius, Mathf.Pi / 2, Mathf.Pi, 6, ink, width, true);
    }
}

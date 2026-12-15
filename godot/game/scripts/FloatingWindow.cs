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
    protected VBoxContainer Column = null!;
    protected Label Note = null!;

    // A balance at its cap (Jeremy, playtest 3, Dec 12): the header's note in what waits's alert colour (genes,
    // Hub points, wisdom), else its usual dim.
    protected void NoteFull(Color? full) => Note.LabelSettings.FontColor = full ?? Dim;

    // A spend screen's gauge (Jeremy, playtest 3, Dec 14: "gauges on each spend screen to show current/max"): a bar
    // across the window under its header, in place of the divider, filled to the balance's share of its cap in its
    // colour (in steps for a small whole cap, as Hub points). Shown from the first call.
    protected void NoteGauge(double value, double cap, Color ink)
    {
        gauge.Visible = true;
        divider.Visible = false;
        gauge.Set(value, cap, ink);
    }

    // "1,600 / 4,500": a balance and its cap.
    protected static string OfCap(double value, double cap) => $"{UiStyle.Num(Math.Floor(value))} / {UiStyle.Num(Math.Floor(cap))}";
    HBoxContainer Bar = null!;
    readonly string title, closeTip;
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
        this.title = title;
        this.closeTip = closeTip;
        MouseFilter = MouseFilterEnum.Stop; // a click on it stays on it, and the wheel scrolls it
        Theme = UiStyle.Theme; // (its scrollbar and tooltips: a CanvasLayer keeps the root's theme from it)
        Visible = false;
        Build();
    }

    // At a new text size: the chrome and the page built again, where it was; what it showed comes back (Restyled).
    public void Restyle()
    {
        LetGo();
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        Build();
        Restyled();
        Size = Vector2.Zero; // (shrinks to fit)
    }

    // The page's own, under the header (a subclass's: built here, and again at a new text size).
    protected virtual void BuildPage() { }

    // Just built again at a new text size: a chance to show again what it showed.
    protected virtual void Restyled() { }

    void Build()
    {
        // (ui-style.md 3.7: the panel has no margin of its own; the header and the body carry theirs.)
        var style = UiStyle.Panel();
        style.ContentMarginLeft = style.ContentMarginRight = style.ContentMarginTop = style.ContentMarginBottom = 0;
        AddThemeStyleboxOverride("panel", style);
        frame = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeConstantOverride("separation", 0);
        AddChild(frame);

        // The header: its title and note, to drag it by, and the ✕.
        var bar = Bar = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeConstantOverride("separation", 0);
        var header = UiStyle.Padded(bar, HeaderLeft, 0, HeaderRight, 0);
        header.MouseFilter = MouseFilterEnum.Stop;
        header.MouseDefaultCursorShape = CursorShape.Move;
        header.CustomMinimumSize = new Vector2(0, HeaderHeight);
        frame.AddChild(header);
        bar.AddChild(new Label
        {
            Text = title,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            LabelSettings = UiStyle.FontTitle(Tint),
        });
        Note = NoteLabel(UiStyle.FontSmall(Dim));
        Note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        notes = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        notes.AddThemeConstantOverride("separation", NoteGap);
        notes.AddChild(Note);
        // (On the title's baseline: both sit at the header's middle, so the smaller text drops by the difference.)
        var title16 = UiStyle.SemiBold;
        var note11 = UiStyle.Medium;
        float drop = (title16.GetAscent(UiStyle.SizeTitle) - title16.GetHeight(UiStyle.SizeTitle) / 2)
            - (note11.GetAscent(UiStyle.SizeSmall) - note11.GetHeight(UiStyle.SizeSmall) / 2);
        int shift = Mathf.RoundToInt(2 * drop);
        var noteBox = UiStyle.Padded(notes, TitleGap, Math.Max(shift, 0), ControlsGap, Math.Max(-shift, 0));
        noteBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bar.AddChild(noteBox);
        var close = new WindowControl(WindowGlyph.Close) { TooltipText = closeTip };
        close.Pressed += () => CloseRequested?.Invoke();
        bar.AddChild(close);
        header.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
            grab = header.GetGlobalRect().Position + press.Position - Position;
            AcceptEvent();
        };

        // A divider across the window, then the page in its padding.
        frame.AddChild(gauge = new HeaderGauge { Visible = false });
        frame.AddChild(divider = UiStyle.Divider());
        Column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill };
        Column.AddThemeConstantOverride("separation", BodyGap);
        body = UiStyle.Padded(Column, BodyPad, BodyPad, BodyPad, BodyPad);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        frame.AddChild(body);

        Overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(Overlay);
        BuildPage();
    }

    // The window's measures (ui-style.md 2.2, 3.7), at the text size.
    public static int HeaderHeight => UiStyle.Px(36);
    public static int HeaderLeft => UiStyle.Px(12);
    public static int HeaderRight => UiStyle.Px(6);
    public static int BodyPad => UiStyle.Px(12);
    public static int BodyGap => UiStyle.Px(8);
    static int TitleGap => UiStyle.Px(10);
    static int NoteGap => UiStyle.Px(6);
    static int ControlsGap => UiStyle.Px(8);

    VBoxContainer frame = null!;
    HBoxContainer notes = null!;
    ColorRect divider = null!;
    HeaderGauge gauge = null!;
    MarginContainer body = null!;
    // Over the whole window, outside its layout: for what sits on a corner (the Almanac's grip).
    protected Control Overlay = null!;

    static Label NoteLabel(LabelSettings settings) => new()
    {
        MouseFilter = MouseFilterEnum.Ignore,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        LabelSettings = settings,
    };

    // A second note after the first, on the same line (the Expansions panel's rate after its balance).
    protected Label AddNote(LabelSettings settings)
    {
        var label = NoteLabel(settings);
        notes.AddChild(label);
        return label;
    }

    // A row of tabs, between the header and the divider (the selected tab's line lies on the divider).
    protected void AddTabs(Control row)
    {
        frame.AddChild(row);
        frame.MoveChild(row, divider.GetIndex());
    }

    // The page's padding, where it isn't BodyPad all round (a scrolling page keeps its bar near the edge).
    protected void PadBody(int left, int top, int right, int bottom)
    {
        body.AddThemeConstantOverride("margin_left", left);
        body.AddThemeConstantOverride("margin_top", top);
        body.AddThemeConstantOverride("margin_right", right);
        body.AddThemeConstantOverride("margin_bottom", bottom);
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
    // (It keeps 4 px from the screen's sides and ScreenGap from its top and bottom, so a window never runs off it, its
    // header always on the screen even when dragged.)
    protected void Place(Vector2 pointer, Vector2 screen, Vector2 size)
    {
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) LetGo();
        if (grab is { } offset) Position = pointer - offset;
        var room = (screen - new Vector2(8, 2 * ScreenGap)).Max(CustomMinimumSize);
        Size = size.Min(room);
        var edge = new Vector2(4, ScreenGap);
        Position = Position.Clamp(edge, (screen - Size - edge).Max(edge)).Floor(); // (whole pixels, so its edges hold still)
    }

    // The least room kept clear above and below a window: its height is at most the screen's less twice this.
    public const float ScreenGap = 12;

    // The most a window can be high on a screen this size.
    public static float MaxHeight(Vector2 screen) => screen.Y - 2 * ScreenGap;
}

// A small button that asks before it acts (Jeremy, Nov 3: "delete -> confirm delete"): Quiet at rest (ui-style.md
// 3.6); the first click turns it into its Confirm text in the Armed look for ConfirmSeconds; a second click in that
// time fires Confirmed; otherwise it goes back.
public partial class ConfirmButton : Button
{
    public event Action? Confirmed;
    // Whether to ignore a press (the Almanac's: let go after a drag that scrolled its page).
    public Func<bool>? Ignore;

    const double ConfirmSeconds = 3;
    static float BinSize => UiStyle.Px(24);

    // What an empty label draws instead: a bin (the Almanac's Delete) or a cross (the Crawlers list's Execute).
    public enum Glyph { Bin, Cross }

    readonly string label, confirm;
    readonly Glyph glyph;
    double armed;
    // The glyph drawn in Danger, still (a crawler already marked for Execute).
    public bool Lit
    {
        get => lit;
        set { if (lit != value) { lit = value; QueueRedraw(); } }
    }
    bool lit;

    // (An empty label draws a small bin instead, as the Almanac's Delete: Jeremy, Nov 3; or a cross, as Execute.)
    // (Asks false: no confirm step, the first click fires Confirmed: the Crawlers list's Execute, Jeremy, playtest 3,
    // Dec 14, so it never widens into a word.)
    public ConfirmButton(string label, string confirm, string tooltip, Glyph glyph = Glyph.Bin, bool asks = true)
    {
        this.label = label;
        this.glyph = glyph;
        this.confirm = confirm;
        TooltipText = tooltip;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Disarm();
        MouseEntered += QueueRedraw; // (the bin reddens under the pointer)
        MouseExited += QueueRedraw;
        Pressed += () =>
        {
            if (Ignore?.Invoke() == true) return;
            if (armed > 0 || !asks)
            {
                Disarm();
                Confirmed?.Invoke();
                return;
            }
            armed = ConfirmSeconds;
            Text = this.confirm;
            UiStyle.Style(this, UiStyle.ButtonKind.Armed);
        };
    }

    void Disarm()
    {
        armed = 0;
        Text = label;
        UiStyle.Style(this, UiStyle.ButtonKind.Quiet);
        if (label != "") return;
        // The bin: no box, only the drawing.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        CustomMinimumSize = new Vector2(BinSize, BinSize);
        Size = CustomMinimumSize; // (back from the wider Armed pill)
    }

    public override void _Process(double delta)
    {
        if (armed > 0 && (armed -= delta) <= 0) Disarm();
    }

    // Its tooltip in the one look, wrapped (ui-style.md 3.11).
    public override GodotObject _MakeCustomTooltip(string forText) => UiStyle.Tooltip(forText);

    // The bin, while it isn't asking: a lid with a handle over a tapering can with two ribs. Faint, Danger under the
    // pointer (ui-style.md 3.10).
    public override void _Draw()
    {
        if (label != "" || armed > 0) return;
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        var ink = IsHovered() || lit ? UiStyle.Danger : UiStyle.TextFaint;
        if (glyph == Glyph.Cross)
        {
            // A cross: two strokes corner to corner (Execute; Jeremy, playtest 3, Dec 14).
            DrawLine(c + new Vector2(-4, -4), c + new Vector2(4, 4), ink, 1.6f, true);
            DrawLine(c + new Vector2(-4, 4), c + new Vector2(4, -4), ink, 1.6f, true);
            return;
        }
        DrawLine(c + new Vector2(-5.5f, -4), c + new Vector2(5.5f, -4), ink, 1.4f, true);
        DrawLine(c + new Vector2(-1.5f, -5.5f), c + new Vector2(1.5f, -5.5f), ink, 1.4f, true);
        DrawPolyline([c + new Vector2(-4, -3), c + new Vector2(-3.2f, 5), c + new Vector2(3.2f, 5), c + new Vector2(4, -3)], ink, 1.3f, true);
        DrawLine(c + new Vector2(-1.2f, -1), c + new Vector2(-1, 3.5f), ink, 1, true);
        DrawLine(c + new Vector2(1.2f, -1), c + new Vector2(1, 3.5f), ink, 1, true);
    }
}

// A window's tab (ui-style.md 3.7): its name with no box, Text over a 2 px Accent line as wide as the name while it's
// the page showing, TextDim otherwise; under the pointer, Text on a HoverFill ground.
public partial class WindowTab : Button
{
    public static int Height => UiStyle.Px(30);
    public static int Pad => UiStyle.Px(10);
    public static int Line => UiStyle.Px(2);

    public WindowTab(string name, ButtonGroup group)
    {
        Text = name;
        ToggleMode = true;
        ButtonGroup = group;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        CustomMinimumSize = new Vector2(0, Height);
        var empty = new StyleBoxEmpty { ContentMarginLeft = Pad, ContentMarginRight = Pad };
        var hover = new StyleBoxFlat { BgColor = UiStyle.HoverFill, ContentMarginLeft = Pad, ContentMarginRight = Pad, AntiAliasing = true };
        hover.SetCornerRadiusAll(UiStyle.RadiusInner);
        foreach (var state in new[] { "normal", "pressed", "hover_pressed", "focus" }) AddThemeStyleboxOverride(state, empty);
        AddThemeStyleboxOverride("hover", hover);
        UiStyle.ButtonFont(this, true, UiStyle.SizeBody);
        AddThemeColorOverride("font_color", UiStyle.TextDim);
        foreach (var state in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            AddThemeColorOverride(state, UiStyle.Text);
    }

    public override void _Draw()
    {
        if (ButtonPressed)
            DrawRect(new Rect2(Pad, Size.Y - Line, Size.X - 2 * Pad, Line), UiStyle.Accent);
    }
}

// A panel whose tooltip is in the one look, wrapped (ui-style.md 3.11): the Hub's rows.
public partial class TipPanel : PanelContainer
{
    public override GodotObject _MakeCustomTooltip(string forText) => UiStyle.Tooltip(forText);
}

public enum WindowGlyph { Close, Minimise, Restore, SkillMap }

// A window's control, drawn rather than typed (ui-style.md 2.6): close two 10 px diagonals, minimise a 10 px line at
// the middle, restore a 10 × 8 rectangle, the skill map its toolbar icon (the Crawlers window's); TextDim, Text under
// the pointer on a HoverFill circle, in a 24 px button.
public partial class WindowControl : Control
{
    public event Action? Pressed;

    const float Size24 = 24, HoverRadius = 12, Half = 5; // half of the 10 px strokes (at 100%: drawn at the text size)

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
        CustomMinimumSize = new Vector2(UiStyle.Px(Size24), UiStyle.Px(Size24));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => { hover = true; QueueRedraw(); };
        MouseExited += () => { hover = false; QueueRedraw(); };
    }

    public override GodotObject _MakeCustomTooltip(string forText) => UiStyle.Tooltip(forText);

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
            case WindowGlyph.SkillMap:
                ToolButton.DrawSkillMap(this, c, ink, w);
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

// A question in the garden's own look (ui-style.md 3.14), in place of a native dialog with an OS title bar: a Panel()
// 320 wide, centred on the screen, a title, a line of body, then Cancel (Quiet) and the answer (Neutral, 28 high: a
// red one was too jarring, Jeremy, Nov 13), right-aligned, 8 px apart. Cancel, Escape or the answer close it; it fades in and out as the windows do.
public partial class ConfirmPanel : PanelContainer
{
    public event Action? Confirmed;

    public static float Width => UiStyle.Px(320);

    public bool IsOpen { get; private set; }
    Tween? fade;
    readonly string title, body, answer;

    public ConfirmPanel(string title, string body, string answer)
    {
        (this.title, this.body, this.answer) = (title, body, answer);
        MouseFilter = MouseFilterEnum.Stop; // takes clicks while open, like any window
        Theme = UiStyle.Theme;
        Visible = false;
        Build();
    }

    // At a new text size: built again (the widget centres it again, if open).
    public void Restyle()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        Build();
        Size = Vector2.Zero;
    }

    void Build()
    {
        AddThemeStyleboxOverride("panel", UiStyle.Panel());
        CustomMinimumSize = new Vector2(Width, 0);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", UiStyle.Space2);
        AddChild(column);
        column.AddChild(new Label { Text = title, MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontTitle() });
        column.AddChild(new Label
        {
            Text = body, MouseFilter = MouseFilterEnum.Ignore, LabelSettings = UiStyle.FontBody(),
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Width - UiStyle.Px(24), 0),
        });
        var buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", UiStyle.Space2);
        column.AddChild(UiStyle.Padded(buttons, 0, UiStyle.Space1, 0, 0));
        var cancel = Button("Cancel", UiStyle.ButtonKind.Quiet);
        cancel.Pressed += Close;
        buttons.AddChild(cancel);
        var yes = Button(answer, UiStyle.ButtonKind.Neutral);
        yes.Pressed += () =>
        {
            Close();
            Confirmed?.Invoke();
        };
        buttons.AddChild(yes);
    }

    static Button Button(string text, UiStyle.ButtonKind kind)
    {
        var button = new Button
        {
            Text = text, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        UiStyle.Style(button, kind);
        return button;
    }

    // Opens it in the middle of a screen this size (in its layer's units).
    public void Open(Vector2 screen)
    {
        IsOpen = true;
        GetParent()?.MoveChild(this, -1); // over everything else in its layer
        var size = GetCombinedMinimumSize();
        Size = size;
        Position = ((screen - size) / 2).Round();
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

    // Whether the pointer is on it (in its layer's units).
    public bool Catches(Vector2 point) => IsOpen && GetGlobalRect().HasPoint(point);

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || e is not InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }) return;
        GetViewport().SetInputAsHandled();
        Close();
    }
}

// The bar under a spend screen's header (FloatingWindow.NoteGauge): its track, and the share filled, in steps for a
// whole cap of 12 or less.
public partial class HeaderGauge : Control
{
    double value, cap;
    Color ink;

    public HeaderGauge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, Mathf.Max(2, UiStyle.Px(3)));
    }

    public void Set(double value, double cap, Color ink)
    {
        if (value == this.value && cap == this.cap && ink == this.ink) return;
        (this.value, this.cap, this.ink) = (value, cap, ink);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = Size;
        double share = cap > 0 ? Math.Clamp(value / cap, 0, 1) : 0;
        if (cap > 0 && cap <= 12 && cap % 1 == 0)
        {
            int steps = (int)cap;
            float gap = Mathf.Max(1, UiStyle.Px(2));
            float w = (size.X - gap * (steps - 1)) / steps;
            for (int i = 0; i < steps; i++)
            {
                var rect = new Rect2(i * (w + gap), 0, w, size.Y);
                DrawRect(rect, i < Math.Floor(value) ? ink : UiStyle.Track);
            }
            return;
        }
        DrawRect(new Rect2(Vector2.Zero, size), UiStyle.Track);
        if (share > 0) DrawRect(new Rect2(0, 0, (float)(size.X * share), size.Y), ink);
    }
}

using Godot;
using Num = System.Numerics;

namespace SpaceGarden;

// The desktop overlay: a borderless, transparent, always-on-top window over the whole work area of the screen (all
// of it but the taskbar), so the plant seems to live on the desktop itself. It only catches the mouse over the plant
// and its toolbar; everywhere else clicks fall through to whatever is underneath. The window never moves or resizes.
//
// The plant is drawn at a fixed scale (the Size setting times the screen's DPI) with the garden's units as logical
// pixels from the window's top-left corner, so a part's place in the garden is its place on the desktop. The
// screen's edges are the garden's borders.
//
// Resting the pointer on a part rings it, and nothing more. Tapping it (a click without a drag) selects it, opens its
// toolbar and shows its card. The selection stays (ringed, its card open) after the toolbar closes, until the part is
// tapped again, another is tapped, it's pruned, a click lands off the plant, or Escape. Tapping the core also opens
// its menu (CoreMenu) under it, with its toolbar (its buds) above it: Info and Build switch the garden's card (shown
// above the part's while tending) and build mode on and off, Almanac and Research open or close the journal's window
// and the upgrade tracks' panel, and the rest pick Ambient, Minimised or the settings.
// Dragging a part pulls it to the pointer by its weight and the links drag the rest after it; letting go keeps the
// momentum. Right-click opens the settings. It drops to a low frame rate when nothing's happening.
//
// Display modes (DESIGN.md, Tending commands): Active, the default, shows it at full opacity with its controls (the
// toolbar, the card, the core's menu); Ambient fades the whole window and lets every click fall through but on the
// core, which brightens under the pointer and wakes the garden (Active, with the core's menu open) on a tap; Minimised
// minimises the window (to the taskbar) and stops the garden as if the screen were locked, catching up on return.
// The hotkey (Hotkey.Name) toggles Active and Ambient, and brings a minimised garden back; so does its taskbar
// button or a click on the tray icon (whose right-click menu is the settings). Minimising the window any other way
// (Win+D, say) counts as Minimised too.
public enum DisplayMode { Active, Ambient, Minimised }

public partial class Widget : Node
{
    // Idle it draws at the Idle frame rate from the menu (30 fps by default); while anything's happening, at the
    // monitor's rate (no cap, vsync holds it there). It counts as settled once no part has moved more than
    // SettledSpeed a tick for SettleSeconds. Idle pacing is Godot's low-processor mode (it sleeps between frames)
    // rather than the max_fps cap, which spends CPU between frames to keep its timing: 4.5% of a core instead of
    // 7-9% for an empty garden at 30 fps. The idle cost is mostly per frame, so it scales with the idle rate.
    public static readonly int[] IdleRates = [15, 20, 30, 60];
    int idleFps = 30;
    bool idling, hidden;
    const int HiddenSleepUsec = 250_000; // 4 wake-ups a second while the garden can't be seen
    const float SettledSpeed = 0.45f; // idle sway peaks at 0.2-0.4 (bigger plants higher); a fling is 0.5+ for 2 s
    const double SettleSeconds = 1;
    const float DragThreshold = 4;
    const float HoverSlop = 5;
    const double LeaveDelay = 1.5;
    const float RegionMargin = 14; // the passthrough region's margin where click-through isn't supported

    public static readonly float[] Sizes = [0.5f, 0.75f, 1f, 1.25f];

    // How long the window takes to fade in, at launch and back from the tray.
    const float FadeSeconds = UiStyle.MotionSlow;

    // Active (0) to Ambient (1): the opacity and the size ease together over MotionMode, sine in-out, round the screen
    // corner nearest the core as a change of Size does, so the garden keeps its place relative to that corner
    // (ui-style.md 2.7: the one place the garden itself scales). It runs once and stops.
    float modeBlend;
    float ModeEase => (1 - Mathf.Cos(Mathf.Pi * modeBlend)) / 2;

    // Ambient mode's own settings (Jeremy, Nov 3; the Settings menu's Ambient submenu, saved): its opacity, its size
    // as a share of the garden's Size, and its idle frame rate.
    public static readonly float[] AmbientOpacities = [0.25f, 0.4f, 0.55f, 0.7f, 0.85f, 1f];
    public static readonly float[] AmbientScales = [0.5f, 0.75f, 1f];
    public float AmbientOpacity { get; private set; } = 0.55f;
    public float AmbientScale { get; private set; } = 1;
    // Ambient idles at 20 fps by default (Nov 15): it is faded and out of the way, and idle cost is mostly per frame.
    public const int AmbientIdleDefault = 20;
    public int AmbientIdleFps { get; private set; } = AmbientIdleDefault;

    // Sets them (any not among the menu's choices is left as it was), applying the size at once if in Ambient.
    public void SetAmbient(float opacity, float scale, int idleFps)
    {
        if (AmbientOpacities.Any(o => Mathf.IsEqualApprox(o, opacity))) AmbientOpacity = opacity;
        if (IdleRates.Contains(idleFps)) AmbientIdleFps = idleFps;
        if (AmbientScales.Any(s => Mathf.IsEqualApprox(s, scale))) Rescale(() => AmbientScale = scale);
        if (idling) OS.LowProcessorUsageModeSleepUsec = 1_000_000 / IdleRate;
        CheckMenu();
    }

    // The idle frame rate now: Ambient's own while in it.
    int IdleRate => Mode == DisplayMode.Ambient ? AmbientIdleFps : idleFps;

    // The settings (right-click, the core menu's Settings, the tray icon's right-click), and in debug builds their
    // Developer submenu.
    enum MenuId
    {
        AlwaysOnTop, Speed1, Speed60, Speed3600, Reset, Quit, FruitBorrows, Export, Size0 = 100, Idle0 = 200,
        AmbientOpacity0 = 300, AmbientScale0 = 400, AmbientIdle0 = 500, TextSize0 = 600,
    }

    public int IdleFps
    {
        get => idleFps;
        set
        {
            idleFps = value;
            OS.LowProcessorUsageModeSleepUsec = 1_000_000 / IdleRate; // takes effect at once if idling
            CheckMenu();
        }
    }

    // EXPERIMENT: the cheaper fruit physics (Garden.FruitBorrowsPush), switchable from the menu to compare the feel.
    bool fruitBorrowsPush = true;

    readonly Main main;
    readonly PopupMenu menu = new();
    readonly PopupMenu devMenu = new();
    readonly PopupMenu ambientMenu = new();
    // "New garden…" asks first, in the garden's own look (ui-style.md 3.14; it was a native dialog).
    readonly ConfirmPanel confirmNew = new("New garden", "Start a new garden? This one can't be brought back.", "Start a new garden");
    // Cancelling or changing a forming bud takes a second tap of the same button (Jeremy, Nov 3: its growth is lost):
    // the first shows a hint over the toolbar ("Tap again to cancel"). It goes with the toolbar, or another pick.
    readonly PanelContainer askPill = new() { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    readonly Label askText = new() { MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
    Action? askAction;
    PlantNode? askFor;
    Tool? askTool;
    bool askFrames; // a bud's question frames the Forming line (the growth it would lose); a prune's doesn't
    // The opening's tutorial (see Tutorial in Core; Jeremy's script, Nov 3): a small panel, Active only, with a header
    // ("Getting started" and a dot a step), the step's title with its part's mark, its text, and Continue where the step
    // waits for it. It sits under where the parts' info panel opens, beside the plant, clear of the toolbars; dragged
    // by hand, it stays where it was left. A new step brightens it for a moment. The next thing to touch is beckoned:
    // a gold ring breathing around a part, a bud button, a menu slot or a shaping tool, or a frame around a card's
    // Forming line or Research's Buy, and a gold arrow from the panel points at it (Dec 1: see PointArrow). The core's
    // step shows a small picture of the core. What the step holds back is greyed (see Garden.TutorialAllows).
    readonly PanelContainer tutorialPanel = new() { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Move, Visible = false };
    // (Its insides are made in BuildTutorial, again at a new text size.)
    Label tutorialTitle = null!;
    RichTextLabel tutorialText = null!;
    TutorialMark tutorialMark = null!;
    Button tutorialContinue = null!;
    TutorialDots tutorialDots = null!;
    TutorialPicture tutorialPicture = null!; // (the core, on its step)
    readonly TutorialArrow tutorialArrow = new();
    // Next steps' header (Dec 1): its count of items done and the chevron that minimizes it to the header alone.
    Label tutorialHeading = null!, tutorialCount = null!;
    ChecklistChevron tutorialChevron = null!;
    Control tutorialDivider = null!, tutorialWordsBox = null!, tutorialTitleRow = null!;
    Vector2? tutorialPressAt; // where a press on the panel began (a click on the minimized strip, not a drag, opens it)
    VBoxContainer tutorialChecklist = null!; // (the step's checklist: see ShowChecklist)
    // A checklist item's popup, when it ticks (see ShowPopup): over the windows, one at a time.
    readonly PanelContainer checkPopup = new() { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Move, Visible = false };
    Vector2? popupGrab, popupAt; // held: where on the popup the pointer took it; and where it was left, once dragged
    const float TutorialFlashSeconds = 1.2f;
    static float TutorialWidth => UiStyle.Px(260);
    static float TutorialGap => UiStyle.Px(8);
    float tutorialFlash;
    float infoHeight = 150; // the info panel's last height, so the tutorial keeps clear of it while it's closed
    Vector2? tutorialGrab, tutorialAt; // held: where on the panel the pointer took it; and where it is
    bool tutorialMoved;
    readonly Toolbar toolbar = new();
    readonly CanvasLayer toolbarLayer = new() { Layer = 10 };
    readonly Card partCard = new(), gardenCard = new();
    // The Mote paths window (Jeremy, Dec 4): open while that view is on; its ✕ ends the view.
    readonly MotePathsWindow motesWindow = new();
    bool motesPending; // switched on: the window opens beside the info panel once that is set down
    readonly VBoxContainer cards = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    // The cards share one panel (Jeremy, Nov 3), dragged anywhere on it; once moved it stays where it was left.
    readonly PanelContainer info = new() { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Move };
    readonly ColorRect infoDivider = new() { Color = UiStyle.EdgeSoft, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore };
    // The Crawlers view's window (step 7c; Jeremy, Dec 4: popped out of the info panel), open while that view is on.
    readonly CrawlersWindow crawlersWindow = new();
    bool crawlersPending; // switched on: the Crawlers window opens beside the info panel once that is set down
    Crawler? listHover; // the crawler whose row is under the pointer
    Vector2? infoGrab; // while held: where on the panel the pointer took it
    // Build mode's Move garden handle: while it's held, the whole garden follows the pointer (gardenGrab: where the
    // pointer was, in garden units, updated as it moves).
    Num.Vector2? gardenGrab;
    bool infoMoved;
    bool gardenInfo; // the core menu's Info is on: the garden's card shows above the part's (see ShowGardenCard)
    readonly Almanac almanac = new(); // its own window, open until its slot or ✕ closes it (see SetAlmanac)
    readonly ResearchPanel research = new(); // its own window too (see SetResearch)
    readonly HubPanel hubPanel = new(); // the Hub's, opened from its toolbar (see Use)
    readonly SkillMapPanel skillMap = new(); // the crawlers' skill map (7d), from a Home's toolbar or the Crawlers window
    readonly UndoPill undo = new();
    readonly CoreMenu coreMenu = new();
    readonly EvolutionMenu evolutionMenu = new(); // a Bloomling's choice (see Tap)
    readonly StatusIndicator tray = new();
    readonly ShapingBar shapingBar = new();

    public DisplayMode Mode { get; private set; } = DisplayMode.Active;

    // Build mode (DESIGN.md, Shaping the garden), within Active: a dark backdrop round the plant, the shaping bar to
    // place tools, and the tools themselves to take hold of. Dragging a tool's body moves it, its knob or ends turn
    // and stretch it, a tap opens its toolbar (Remove), and dragging one onto the bar puts it away. A part dragged
    // and let go over a pot or trellis is tied to it. Outside build mode the tools show faintly and the pointer
    // passes through them.
    public bool Building { get; private set; }
    const float ShapingFaint = 0.45f; // the tools' opacity while tending, outside build mode
    ShapingTool? movingTool;
    ShapingHandle movingHandle;
    Num.Vector2 moveOffset;
    bool toolTap, fromBar; // the press on it hasn't moved yet (a tap); it was just taken off the bar
    Vector2? barAt; // where the shaping bar was set down (centred above it), this time in build mode
    Vector2 movePointer, moveStart; // where the pointer is, and was when it took the tool (viewport pixels)
    bool moveReleased;
    PlantNode? movingPart; // the potted part pressed to take its pot, if that's how it was taken
    // The whole window's (see ClickThrough.Opacity). It starts at 0 and fades in, at launch and back from the tray, so
    // the frames before the garden is drawn (the window's first, a stale one from before it hid) never show.
    float opacity = 0;
    bool undoPlaced;
    // Where the card was set down as it opened (its top corner on the side it's on), kept while it's open.
    Vector2? cardAnchor;
    bool cardOnLeft;

    public float Dpi { get; private set; } = 1;
    float plantScale = 0.75f;

    Vector2I dragStartMouse;
    PlantNode? pressNode;
    PlantNode? selected;
    Crawler? selectedCrawler; // a crawler tapped (in the garden or the list): its card shows (step 7c)
    const float CrawlerSlop = 2; // how far off a crawler's body a tap still takes it (garden units: they sit on parts)
    bool selectedWasChoosing; // the selected part was a Bloomling waiting for its choice, last frame
    // Dev aids for --screenshot runs (see DevFlags): open a card, the core's menu, Ambient with the pointer on the core.
    bool devFlagsDone, devCoreHover, devTapped;
    bool pressed, dragging;
    double leaveTime, regionTimer, activeTime;

    public Widget(Main main) => this.main = main;

    Garden Garden => main.Garden;

    // Screen pixels per garden unit: the Size, times Ambient's own share of it while in Ambient.
    float Scale => Dpi * ViewScale;
    float ViewScale => plantScale * Mathf.Lerp(1, AmbientScale, ModeEase);

    public float PlantScale
    {
        get => plantScale;
        set
        {
            Rescale(() => plantScale = value);
            CheckMenu();
        }
    }

    // Changes the scale (by change) round the screen corner nearest the core (Jeremy, Nov 9): that corner stays put and
    // every distance from it grows or shrinks by the change, the core's, the parts' and the tools' alike; grown, what
    // ends up off the screen is pulled back onto it (Garden.Rescale). A change of display mode eases the same way.
    void Rescale(Action change)
    {
        float before = Scale;
        var screen = (Vector2)GetWindow().Size;
        var corner = Garden.NearestCorner(ToSim(GardenView.V(Garden.Core.Position) * before), ToSim(screen));
        change();
        ApplyTransform(); // (the new borders first, for the pull back inside)
        Garden.Rescale(corner, before, Scale);
    }

    public override void _Ready()
    {
        var window = GetWindow();
        window.Borderless = true;
        window.AlwaysOnTop = true;
        window.Transparent = true;
        GetViewport().TransparentBg = true;
        // The one theme (ui-style.md 3.11): Inter for anything not styled by hand, the Settings menu and tooltips. Also
        // the fallback font, for controls a CanvasLayer keeps from the root's theme.
        var theme = UiStyle.Theme;
        GetTree().Root.Theme = theme;
        UiStyle.ThemeTooltips(ThemeDB.GetDefaultTheme()); // (every tooltip, wherever its control sits)
        ThemeDB.FallbackFont = UiStyle.Medium;
        ThemeDB.FallbackFontSize = UiStyle.SizeBody;
        foreach (var popup in new[] { menu, ambientMenu, devMenu })
        {
            popup.Theme = theme;
            popup.Transparent = true;
            popup.TransparentBg = true;
        }

        toolbarLayer.AddChild(toolbar);
        AddChild(toolbarLayer);
        toolbar.Used += Use;
        toolbarLayer.AddChild(undo);
        undo.Pressed += UndoPrune;
        cards.AddThemeConstantOverride("separation", 0);
        gardenCard.Inline();
        partCard.Inline();
        cards.AddChild(gardenCard);
        cards.AddChild(infoDivider);
        cards.AddChild(partCard);
        StyleInfo();
        info.TooltipText = "";
        info.AddChild(cards);
        info.Visible = false;
        info.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
            infoGrab = press.Position;
            info.AcceptEvent();
        };
        toolbarLayer.AddChild(info);
        toolbarLayer.AddChild(motesWindow);
        motesWindow.CloseRequested += () =>
        {
            gardenCard.SetView(HeatView.None);
            ShowView(HeatView.None);
        };
        toolbarLayer.AddChild(crawlersWindow);
        crawlersWindow.CloseRequested += () =>
        {
            gardenCard.SetView(HeatView.None);
            ShowView(HeatView.None);
        };
        crawlersWindow.Hovered += c => listHover = c;
        // Tapped in the list: selected, and a pulse goes out from it in the garden so it can be found (Jeremy, playtest 3, Dec 13).
        crawlersWindow.Picked += c =>
        {
            SelectCrawler(c);
            main.View.PulseCrawler(c);
        };
        crawlersWindow.SkillMapPressed += ToggleSkillMap;
        toolbarLayer.AddChild(almanac);
        toolbarLayer.AddChild(research);
        toolbarLayer.AddChild(hubPanel);
        toolbarLayer.AddChild(skillMap);
        skillMap.CloseRequested += () => skillMap.Close();
        skillMap.BuyPressed += BuySkill;
        toolbarLayer.AddChild(coreMenu); // over the windows, so its names show over them
        almanac.CloseRequested += () => SetAlmanac(false);
        research.CloseRequested += () => SetResearch(false);
        research.BuyPressed += Buy;
        hubPanel.CloseRequested += () => hubPanel.Close();
        hubPanel.BuyPressed += BuyHubLevel;
        hubPanel.RespecPressed += () =>
        {
            if (!Garden.RespecHub()) return;
            hubPanel.RefreshNow();
            partCard.RefreshNow();
            gardenCard.RefreshNow();
            motesWindow.RefreshNow();
        };
        almanac.RespecPressed += evolution =>
        {
            if (!Garden.Respec(evolution)) return;
            partCard.RefreshNow();
            gardenCard.RefreshNow();
            motesWindow.RefreshNow();
        };
        coreMenu.Picked += PickFromCoreMenu;
        toolbarLayer.AddChild(evolutionMenu);
        evolutionMenu.Picked += ChooseEvolution;
        toolbar.CanGrow = (node, kind) => Garden.CanSproutFrom(node, kind);
        toolbar.CanChange = (node, kind) => Garden.CanChangeBud(node, kind);
        toolbar.Allows = (action, kind) => Garden.TutorialAllows(action, kind);
        toolbar.HubPanelOpen = () => hubPanel.IsOpen;
        toolbar.SkillMapOpen = () => skillMap.IsOpen;
        toolbar.Offered = kind => kind switch
        {
            NodeKind.Bloomling => Garden.FreeBloomlingSlots > 0,
            NodeKind.Hub => Garden.CanPlantHub,
            NodeKind.Home => Garden.HomeUnlocked, // (from the core track's Home Node, step 7a)
            _ => true,
        };
        toolbarLayer.AddChild(shapingBar);
        shapingBar.Started += TakeFromBar;
        shapingBar.Done += () => SetBuilding(false);
        shapingBar.MoveStarted += () =>
        {
            if (Garden.TutorialAllows(TutorialAction.MoveGarden)) gardenGrab = ToSim(ToWorld(PointerInViewport()));
        };
        // The special views, switched on the Garden card (Jeremy, Dec 3: from Build mode's bar); they end as it closes.
        gardenCard.ViewPicked += ShowView;
        // A click anywhere off the plant lands in another window, which takes the focus: close the toolbar, the
        // core's menu and the card then (but not for the garden's own settings or dialog).
        window.FocusExited += () =>
        {
            if (menu.Visible || devMenu.Visible || confirmNew.IsOpen) return;
            toolbar.HideAway();
            coreMenu.Close();
            evolutionMenu.Close();
            Select(null);
        };

        menu.AddSeparator("SIZE");
        for (int i = 0; i < Sizes.Length; i++) menu.AddRadioCheckItem($"{Sizes[i] * 100:0}%", (int)MenuId.Size0 + i);
        // The UI's text and chrome, not the plant (ui-style.md 2.1.1).
        menu.AddSeparator("TEXT SIZE");
        for (int i = 0; i < UiStyle.Scales.Length; i++)
            menu.AddRadioCheckItem($"{UiStyle.Scales[i] * 100:0}%{(i == 0 ? " (default)" : "")}", (int)MenuId.TextSize0 + i);
        menu.AddSeparator("IDLE FRAME RATE");
        for (int i = 0; i < IdleRates.Length; i++)
            menu.AddRadioCheckItem($"{IdleRates[i]} fps{(IdleRates[i] == 30 ? " (default)" : "")}", (int)MenuId.Idle0 + i);
        // Ambient mode's own opacity, size (a share of Size) and idle frame rate.
        ambientMenu.AddSeparator("OPACITY");
        for (int i = 0; i < AmbientOpacities.Length; i++)
            ambientMenu.AddRadioCheckItem($"{AmbientOpacities[i] * 100:0}%{(i == 2 ? " (default)" : "")}", (int)MenuId.AmbientOpacity0 + i);
        ambientMenu.AddSeparator("SIZE");
        for (int i = 0; i < AmbientScales.Length; i++)
            ambientMenu.AddRadioCheckItem($"{AmbientScales[i] * 100:0}% of Size{(AmbientScales[i] == 1 ? " (default)" : "")}", (int)MenuId.AmbientScale0 + i);
        ambientMenu.AddSeparator("IDLE FRAME RATE");
        for (int i = 0; i < IdleRates.Length; i++)
            ambientMenu.AddRadioCheckItem($"{IdleRates[i]} fps{(IdleRates[i] == AmbientIdleDefault ? " (default)" : "")}", (int)MenuId.AmbientIdle0 + i);
        ambientMenu.IdPressed += OnMenu;
        menu.AddSeparator();
        menu.AddSubmenuNodeItem("Ambient", ambientMenu);
        menu.AddSeparator();
        // For testers too: the tracking (history, totals, journal) as CSV files to send with feedback.
        menu.AddItem("Export logs", (int)MenuId.Export);
        menu.AddItem("New garden…", (int)MenuId.Reset);
        // Developer settings, only in debug builds (running from the project, not an export).
        if (OS.IsDebugBuild())
        {
            devMenu.AddCheckItem("Always on top", (int)MenuId.AlwaysOnTop);
            devMenu.AddSeparator("GROWTH SPEED");
            devMenu.AddRadioCheckItem("Real time (1x)", (int)MenuId.Speed1);
            devMenu.AddRadioCheckItem("Fast (60x)", (int)MenuId.Speed60);
            devMenu.AddRadioCheckItem("Very fast (3600x)", (int)MenuId.Speed3600);
            devMenu.AddSeparator("PHYSICS");
            devMenu.AddCheckItem("Fruit borrows its parent's push (cheaper)", (int)MenuId.FruitBorrows);
            devMenu.IdPressed += OnMenu;
            menu.AddSubmenuNodeItem("Developer", devMenu);
        }
        menu.AddItem("Quit", (int)MenuId.Quit);
        menu.IdPressed += OnMenu;
        AddChild(menu);

        confirmNew.Confirmed += () =>
        {
            toolbar.HideAway();
            coreMenu.Close();
            evolutionMenu.Close();
            Select(null);
            main.NewGarden();
        };
        toolbarLayer.AddChild(confirmNew); // (last: over the windows)
        askPill.AddChild(askText);
        StyleAsk();
        toolbarLayer.AddChild(askPill);
        tutorialPanel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
            if (button.Pressed)
            {
                tutorialGrab = button.Position;
                tutorialPressAt = PointerInViewport();
            }
            // A click (not a drag) on minimized Next steps opens it again.
            else if (Garden.Tutorial == TutorialStep.Done && Garden.ChecklistCollapsed && tutorialPressAt is { } at
                && at.DistanceTo(PointerInViewport()) < 4)
                Garden.ChecklistCollapsed = false;
            tutorialPanel.AcceptEvent();
        };
        BuildTutorial();
        toolbarLayer.AddChild(tutorialArrow); // (under the panel, over the windows: it may point into one)
        toolbarLayer.AddChild(tutorialPanel);
        checkPopup.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
            popupGrab = press.Position;
            checkPopup.AcceptEvent();
        };
        toolbarLayer.AddChild(checkPopup);

        tray.Icon = TrayIcon();
        tray.Tooltip = $"Space Garden: click to show or hide, right-click for settings. {Hotkey.Name} to wake the garden.";
        tray.Pressed += (button, position) =>
        {
            if (button == (long)MouseButton.Left) SetMode(Mode == DisplayMode.Minimised ? DisplayMode.Active : DisplayMode.Minimised);
            else if (button == (long)MouseButton.Right) OpenSettings(position);
        };
        AddChild(tray);
        Hotkey.Register();
        ClickThrough.Opacity(opacity);
        ClickThrough.Set(false); // (layered at once, so the window is see-through until it fades in)
    }

    // The cards' shared panel: no padding of its own (each card has its own).
    void StyleInfo()
    {
        var infoStyle = UiStyle.Panel();
        infoStyle.ContentMarginLeft = infoStyle.ContentMarginRight = infoStyle.ContentMarginTop = infoStyle.ContentMarginBottom = 0;
        info.AddThemeStyleboxOverride("panel", infoStyle);
    }

    // The question waiting for a second tap: a chip in the Armed look (ui-style.md 3.3).
    void StyleAsk()
    {
        askPill.AddThemeStyleboxOverride("panel", UiStyle.ArmedChip());
        askText.LabelSettings = UiStyle.FontSmallStrong(UiStyle.Danger);
        askPill.Size = Vector2.Zero;
    }

    // The tutorial's panel (ui-style.md 3.12), its insides made anew (and again at a new text size).
    void BuildTutorial()
    {
        foreach (var child in tutorialPanel.GetChildren())
        {
            tutorialPanel.RemoveChild(child);
            child.QueueFree();
        }
        tutorialTitle = new() { LabelSettings = UiStyle.FontTitle(UiStyle.Text), MouseFilter = Control.MouseFilterEnum.Ignore };
        tutorialText = TutorialRich(UiStyle.SizeBody);
        tutorialMark = new();
        tutorialContinue = new() { Text = "Continue", FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        tutorialDots = new();
        tutorialPicture = new();
        var tutorialStyle = UiStyle.Panel();
        tutorialStyle.BorderColor = UiStyle.Accent with { A = 0.50f }; // the one coloured edge: it asks for attention
        tutorialPanel.AddThemeStyleboxOverride("panel", tutorialStyle);
        var tutorialColumn = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tutorialColumn.AddThemeConstantOverride("separation", UiStyle.Space2);
        var tutorialHeader = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tutorialHeader.AddThemeConstantOverride("separation", UiStyle.Px(6));
        tutorialHeading = UiStyle.SectionLabel(new Label
        {
            Text = "Getting started", MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        }, UiStyle.Accent);
        tutorialHeader.AddChild(tutorialHeading);
        tutorialHeader.AddChild(tutorialDots);
        tutorialCount = UiStyle.SectionLabel(new Label { MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center });
        tutorialHeader.AddChild(tutorialCount);
        tutorialChevron = new ChecklistChevron();
        tutorialChevron.Pressed += () =>
        {
            Garden.ChecklistCollapsed = !Garden.ChecklistCollapsed;
            tutorialPanel.Size = Vector2.Zero;
        };
        tutorialHeader.AddChild(tutorialChevron);
        tutorialColumn.AddChild(tutorialHeader);
        tutorialDivider = UiStyle.Divider();
        tutorialColumn.AddChild(tutorialDivider);
        var tutorialWords = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tutorialWords.AddThemeConstantOverride("separation", UiStyle.Space1);
        var titleRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        titleRow.AddThemeConstantOverride("separation", UiStyle.Px(6));
        titleRow.AddChild(tutorialTitle);
        titleRow.AddChild(tutorialMark);
        tutorialTitleRow = titleRow;
        tutorialWords.AddChild(titleRow);
        tutorialWords.AddChild(tutorialPicture);
        tutorialWords.AddChild(tutorialText);
        tutorialChecklist = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tutorialChecklist.AddThemeConstantOverride("separation", UiStyle.Space1);
        tutorialWords.AddChild(tutorialChecklist);
        tutorialColumn.AddChild(tutorialWords);
        tutorialWordsBox = tutorialWords;
        UiStyle.Style(tutorialContinue, UiStyle.ButtonKind.Primary); // (ui-style.md 3.6: the Accent Primary)
        tutorialContinue.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        tutorialContinue.Pressed += () =>
        {
            if (Garden.Tutorial is { } step) Garden.ActTutorial(step);
            tutorialFlash = TutorialFlashSeconds;
        };
        tutorialColumn.AddChild(tutorialContinue);
        tutorialPanel.AddChild(tutorialColumn);
        tutorialPanel.Size = Vector2.Zero;
        shownStep = null; // (its words are set again)
        checklistShown = null; // (and its checklist)
    }

    // The Text size setting (ui-style.md 2.1.1): the theme takes it at once (UiStyle.SetScale), and every surface built
    // by hand here is built again at it, where it was and showing what it showed. Notes already showing keep their
    // size until they fade.
    public float TextScale
    {
        get => UiStyle.Scale;
        set
        {
            if (UiStyle.SetScale(value)) Restyle();
            CheckMenu();
        }
    }

    void Restyle()
    {
        toolbar.Restyle();
        shapingBar.Restyle();
        barAt = null; // (set down again over the backdrop)
        partCard.Restyle();
        gardenCard.Restyle();
        crawlersWindow.Restyle();
        motesWindow.Restyle();
        StyleInfo();
        info.Size = Vector2.Zero;
        almanac.Restyle();
        research.Restyle();
        hubPanel.Restyle();
        skillMap.Restyle();
        coreMenu.Restyle();
        evolutionMenu.Restyle(Garden);
        undo.Restyle();
        StyleAsk();
        BuildTutorial();
        popupShown = null; // (a popup showing is made again too)
        confirmNew.Restyle();
        if (confirmNew.IsOpen) confirmNew.Open(GetViewport().GetVisibleRect().Size / Dpi);
        foreach (var popup in new[] { menu, ambientMenu, devMenu }) popup.ResetSize(); // (the theme changed under it)
    }

    public override void _ExitTree() => Hotkey.Unregister();

    // The icon's tray layout (art/icon/icon-tray.svg: the core, a stem with a side node, the lab) at 32 px, for
    // high-DPI trays; Windows scales it down at 100%. Embedded in the assembly (SpaceGarden.csproj), so it needs no
    // Godot import.
    static ImageTexture TrayIcon()
    {
        using var stream = typeof(Widget).Assembly.GetManifestResourceStream("tray-32.png")!;
        using var bytes = new System.IO.MemoryStream();
        stream.CopyTo(bytes);
        var image = new Image();
        image.LoadPngFromBuffer(bytes.ToArray());
        return ImageTexture.CreateFromImage(image);
    }

    // Switches display mode. Leaving Active puts its controls away and lets go of anything held.
    public void SetMode(DisplayMode mode)
    {
        if (mode == Mode) return;
        bool fromTray = Mode == DisplayMode.Minimised;
        Mode = mode;
        if (mode == DisplayMode.Ambient) Garden.ActChecklist(ChecklistItem.Ambient); // (Try Ambient mode)
        // (Ambient has a size of its own. Between Active and Ambient it eases in StepMode; into or out of Minimised,
        // unseen, it's set at once.)
        if (mode == DisplayMode.Minimised || fromTray) Rescale(() => modeBlend = mode == DisplayMode.Ambient ? 1 : 0);
        if (idling) OS.LowProcessorUsageModeSleepUsec = 1_000_000 / IdleRate; // (and an idle rate)
        almanac.SetAway(mode != DisplayMode.Active); // only the core takes clicks outside Active
        research.SetAway(mode != DisplayMode.Active);
        hubPanel.SetAway(mode != DisplayMode.Active);
        motesWindow.SetAway(mode != DisplayMode.Active);
        crawlersWindow.SetAway(mode != DisplayMode.Active);
        skillMap.SetAway(mode != DisplayMode.Active); // (missed at first; Jeremy, playtest 3, Dec 14)
        if (mode != DisplayMode.Active)
        {
            SetBuilding(false);
            toolbar.HideAway();
            coreMenu.Close();
            evolutionMenu.Close();
            Select(null);
            menu.Hide();
            if (Garden.Held != null) Garden.LetGo();
            pressed = dragging = false;
            pressNode = null;
        }
        // On Windows the widget has no taskbar button (see TrayOnly), so Minimise hides it and the tray icon (or the
        // hotkey) brings it back. Elsewhere, a real minimise, so the taskbar button brings it back (see FollowWindow).
        var window = GetWindow();
        if (TrayOnly.Supported)
        {
            if (fromTray) // back from the tray: fades in from nothing
            {
                opacity = 0;
                ClickThrough.Opacity(0);
            }
            TrayOnly.Hide(mode == DisplayMode.Minimised);
        }
        if (mode == DisplayMode.Minimised && !TrayOnly.Supported) window.Mode = Window.ModeEnum.Minimized;
        else if (mode != DisplayMode.Minimised && window.Mode == Window.ModeEnum.Minimized)
        {
            window.Mode = Window.ModeEnum.Windowed;
            CoverScreen(plantScale);
        }
        undoPlaced = false;
        undo.RefreshNow();
        activeTime = SettleSeconds; // full frame rate for the fade
        main.CheckVisibilityNow();
        CheckMenu();
    }

    // Into or out of build mode (only from Active). Leaving puts down any tool being carried.
    public void SetBuilding(bool on)
    {
        if (on && Mode != DisplayMode.Active) return;
        if (on == Building) return;
        Building = on;
        barAt = null;
        shapingBar.Appear(on);
        if (!on) gardenGrab = null;
        if (toolbar.TargetTool != null) toolbar.HideAway(); // a part's (the core's, under its menu) stays
        movingTool = null;
        fromBar = false;
        activeTime = SettleSeconds;
        CheckMenu();
    }

    // A tool pressed on the bar: a new one at the pointer, carried until let go (see MoveTool).
    void TakeFromBar(ShapingKind kind)
    {
        if (!Garden.TutorialAllows(TutorialAction.Shaping, shaping: kind)) return;
        var at = ToSim(ToWorld(PointerInViewport()));
        if (Garden.Place(kind, at) is not { } tool) return;
        StartMoving(tool, ShapingHandle.Body, at);
        fromBar = true;
    }

    void StartMoving(ShapingTool tool, ShapingHandle handle, Num.Vector2 at)
    {
        movingTool = tool;
        movingHandle = handle;
        moveOffset = tool.Position - at;
        toolTap = true;
        movePointer = moveStart = PointerInViewport();
        moveReleased = false;
        movingPart = null;
    }

    // A held tool follows the pointer as the window's own mouse events give it, so the button's release and where it
    // happened arrive in order (polling the pointer could see it move on before the release).
    public override void _Input(InputEvent e)
    {
        if (movingTool == null) return;
        if (e is InputEventMouseMotion motion) movePointer = motion.Position;
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } up)
        {
            movePointer = up.Position;
            moveReleased = true;
        }
    }

    // Each frame a tool is held: once the pointer has moved, its body follows, or its knob or end. Let go, a tap
    // opens its toolbar, a new one tapped off the bar is set down just under it, one dragged onto the bar is put
    // away, and an empty pot dropped on a part plants it.
    void MoveTool()
    {
        var tool = movingTool!;
        var at = ToSim(ToWorld(movePointer));
        if (toolTap && movePointer.DistanceTo(moveStart) > DragThreshold * Dpi)
        {
            toolTap = false;
            toolbar.HideAway();
        }
        if (!toolTap)
            switch (movingHandle)
            {
                case ShapingHandle.Body: tool.Position = at + moveOffset; break;
                case ShapingHandle.Turn when tool.Kind == ShapingKind.Sway: tool.DialTo(at); break;
                case ShapingHandle.Turn: tool.TurnTo(at); break;
                default: tool.MoveEnd(movingHandle, at); break;
            }
        if (!moveReleased && Input.IsMouseButtonPressed(MouseButton.Left)) return;

        movingTool = null;
        if (toolTap && fromBar)
            tool.Position = ToSim(ToWorld((shapingBar.Position + new Vector2(shapingBar.Size.X / 2, shapingBar.Size.Y + 40)) * Dpi));
        else if (toolTap && movingPart is { } part) Tap(part);
        else if (toolTap)
        {
            if (toolbar.TargetTool == tool) toolbar.HideAway();
            else toolbar.ShowFor(tool);
        }
        else if (shapingBar.Visible && shapingBar.GetRect().Grow(4).HasPoint(movePointer / Dpi)) Garden.Remove(tool);
        else if (movingHandle == ShapingHandle.Body && PotFor(tool) is { } under) Garden.Tie(under, tool); // an empty pot dropped on a part plants it
        fromBar = false;
    }

    // The part an empty pot let go here would plant, if the tutorial allows it (Tending Mode: the core alone).
    PlantNode? PotFor(ShapingTool pot) =>
        pot.Kind == ShapingKind.Pot && Garden.Potted(pot) == null && Garden.NodeAt(pot.Position, HoverSlop) is { } node
            && Garden.TutorialAllows(TutorialAction.Tie, node.Spec.Kind) ? node : null;

    // In build mode, a tool's handle under the pointer (a pot's knob, a trellis's end): these come before the parts,
    // as a pot's knob sits where its branch grows.
    (ShapingTool Tool, ShapingHandle Handle)? HandleAt(Num.Vector2 at) =>
        Building && Garden.ShapingAt(at, HoverSlop) is { } hit && hit.Handle != ShapingHandle.Body ? hit : null;

    // The pot or trellis a part dragged in build mode would be tied to if let go here (a well holds nothing).
    ShapingTool? DropTarget(Num.Vector2 at) =>
        Building && Garden.ShapingAt(at, HoverSlop) is { } hit && hit.Tool.Kind is not (ShapingKind.Well or ShapingKind.Sway) ? hit.Tool : null;

    void UndoPrune()
    {
        if (!Tuning.UndoPruneOn || Garden.UndoPrune() is not { } back) return;
        main.View.Restored(back); // growing back in, but not new: no pops or glints
        toolbar.HideAway();
        undo.RefreshNow();
        partCard.RefreshNow();
        gardenCard.RefreshNow();
        motesWindow.RefreshNow();
        activeTime = SettleSeconds;
    }

    // Covers the work area of the main screen. A window covering the whole monitor would be taken by Windows for a
    // fullscreen app (hiding the taskbar, holding back notifications), so with an auto-hiding taskbar it stops a
    // pixel short.
    public void CoverScreen(float scale)
    {
        var window = GetWindow();
        Dpi = Mathf.Clamp(Mathf.Round(DisplayServer.ScreenGetDpi() / 96f * 4) / 4, 1, 3);
        plantScale = scale;
        menu.ContentScaleFactor = devMenu.ContentScaleFactor = ambientMenu.ContentScaleFactor = Dpi;
        toolbarLayer.Scale = new Vector2(Dpi, Dpi);
        var usable = DisplayServer.ScreenGetUsableRect();
        if (usable == new Rect2I(DisplayServer.ScreenGetPosition(), DisplayServer.ScreenGetSize()))
            usable.Size -= new Vector2I(0, 1);
        // Dev aid (--screenheight=N): a shorter screen, the overlay only N px high from the work area's top (a small
        // laptop's), to see the windows fit it.
        if (DevArgs.All.FirstOrDefault(a => a.StartsWith("--screenheight=")) is { } high)
            usable.Size = new Vector2I(usable.Size.X, Math.Min(usable.Size.Y, int.Parse(high["--screenheight=".Length..])));
        window.Position = usable.Position;
        window.Size = usable.Size;
        ApplyTransform();
        CheckMenu();
    }

    void ApplyTransform()
    {
        GetViewport().CanvasTransform = Transform2D.Identity.Scaled(new Vector2(Scale, Scale));
        var size = (Vector2)GetWindow().Size / Scale;
        Garden.Borders = (Num.Vector2.Zero, ToSim(size));
    }

    // Where a new plant is set down: towards the bottom right, with room all round for it to spread (an upright
    // one stands on the taskbar).
    public Num.Vector2 HomeSpot()
    {
        var size = (Vector2)GetWindow().Size;
        if (Garden.Planted)
            return ToSim(new Vector2(size.X - 260 * Dpi, size.Y - 2 * Dpi) / Scale - new Vector2(0, NodeSpecs.All[NodeKind.Core].Radius));
        return ToSim(new Vector2(size.X - 320 * Dpi, size.Y - 300 * Dpi) / Scale);
    }

    // A garden whose core isn't on this screen (another monitor, another resolution) is brought home.
    public void KeepOnScreen()
    {
        var (min, max) = Garden.Borders!.Value;
        var core = Garden.Core.Position;
        if (core.X < min.X || core.Y < min.Y || core.X > max.X || core.Y > max.Y)
            Garden.Translate(HomeSpot() - core);
    }

    // ==== EVERY FRAME ==== \\

    // Eases the display mode's size (and with it the opacity) a step toward Active or Ambient, round the nearest screen
    // corner; whether
    // it is still on its way. (A long frame, the first after an idle sleep, counts as a short one, so the ease shows.)
    bool StepMode(double delta)
    {
        float target = Mode == DisplayMode.Ambient ? 1 : 0;
        if (modeBlend == target) return false;
        float step = (float)Math.Min(delta, 1 / 30.0) / UiStyle.MotionMode;
        Rescale(() => modeBlend = Mathf.MoveToward(modeBlend, target, step));
        return true;
    }

    public override void _Process(double delta)
    {
        Garden.FruitBorrowsPush = fruitBorrowsPush; // every frame, so it carries over to a new garden too
        FollowWindow();
        TrayOnly.Keep();
        TrayTest();
        if (Hotkey.TakePress()) SetMode(Mode == DisplayMode.Active ? DisplayMode.Ambient : DisplayMode.Active);
        // Every frame (a new garden gets a new view). While nobody can see the garden (a full-screen app over it, too)
        // nothing of it shows: it's hidden, not left frozen on top (Jeremy, Nov 3).
        main.View.Visible = Mode != DisplayMode.Minimised && main.HiddenReason == null;
        toolbarLayer.Visible = main.HiddenReason == null;
        main.View.Building = Building;
        main.View.ToolsWanted = Mode != DisplayMode.Active ? 0 : Building ? 1 : ShapingFaint;

        // While nobody can see the garden (Main.HiddenReason, also while Minimised): wake only a few times a second,
        // to notice it's back.
        if (main.HiddenReason != null)
        {
            undo.Visible = false;
            if (!hidden)
            {
                hidden = true;
                toolbar.HideAway();
                pressed = dragging = false;
                pressNode = null;
                main.View.Highlight = null;
                if (ClickThrough.Supported) ClickThrough.Set(true);
            }
            OS.LowProcessorUsageModeSleepUsec = HiddenSleepUsec;
            OS.LowProcessorUsageMode = true;
            return;
        }
        if (hidden)
        {
            hidden = false;
            idling = false; // back at full rate for a moment, then idle as usual
            OS.LowProcessorUsageMode = false;
            activeTime = SettleSeconds;
        }

        bool easing = StepMode(delta);
        float wanted = Mathf.Lerp(1, AmbientOpacity, ModeEase);
        bool fading = easing || opacity != wanted;
        // (A long frame, the first after an idle or hidden sleep, counts as a short one, so the fade shows from 0.)
        opacity = easing ? wanted : Mathf.MoveToward(opacity, wanted, (float)Math.Min(delta, 1 / 30.0) / FadeSeconds);
        if (ClickThrough.Supported) ClickThrough.Opacity(opacity);
        else main.View.Modulate = Colors.White with { A = opacity };

        if (!devFlagsDone) DevFlags();

        var pointer = PointerInViewport();
        var world = ToSim(ToWorld(pointer));
        bool inWindow = GetViewport().GetVisibleRect().HasPoint(pointer);

        // A catch-up under way (Main.StartCatchUp): the garden can't be touched till it's done, so every click falls
        // through; at the full frame rate, so it finishes soon and its ring turns smoothly.
        if (Garden.CatchingUp)
        {
            undo.Visible = false;
            pressed = dragging = false;
            pressNode = null;
            main.View.Highlight = null;
            main.View.CoreHover = false;
            if (ClickThrough.Supported) ClickThrough.Set(true);
            else UpdateRegion(delta, coreOnly: true);
            activeTime = SettleSeconds;
            SetIdle(false);
            return;
        }

        UpdateTutorial(delta);
        ShowPopup();

        // Ambient: every click falls through but on the core, which brightens and is ringed under the pointer (a tap
        // wakes the garden: see _UnhandledInput).
        if (Mode != DisplayMode.Active)
        {
            undo.Visible = false;
            info.Visible = false; // (the cards' panel is Active's only)
            bool overCore = devCoreHover || (inWindow && Garden.NodeAt(world, HoverSlop) == Garden.Core);
            main.View.CoreHover = overCore;
            main.View.Highlight = overCore ? Garden.Core : null; // ringed, as a part is in Active
            main.View.HoveredCrawler = main.View.SelectedCrawler = null;
            if (ClickThrough.Supported) ClickThrough.Set(!overCore && !confirmNew.Catches(pointer / Dpi));
            else UpdateRegion(delta, coreOnly: true);
            activeTime = fading || overCore || Garden.Speed > SettledSpeed || main.View.Moving ? SettleSeconds : activeTime - delta;
            SetIdle(activeTime <= 0);
            return;
        }
        main.View.CoreHover = false;

        if (selected != null && !Garden.Nodes.Contains(selected)) Select(null); // pruned, or a new garden
        // (The ask pill goes with the toolbar it's over: gone if the toolbar closed or moved to another part.)
        if (askPill.Visible && (!toolbar.Visible || toolbar.Target != askFor)) Unask();
        bool overToolbar = toolbar.Visible && toolbar.GetRect().Grow(4).HasPoint(pointer / Dpi);
        bool overUndo = undo.Catches(pointer / Dpi);
        bool overMenu = coreMenu.Over(pointer / Dpi) || evolutionMenu.Over(pointer / Dpi);
        bool overBar = shapingBar.Visible && shapingBar.GetRect().Grow(4).HasPoint(pointer / Dpi);
        bool overAlmanac = almanac.Catches(pointer / Dpi);
        bool overResearch = research.Catches(pointer / Dpi);
        bool overHub = hubPanel.Catches(pointer / Dpi) || skillMap.Catches(pointer / Dpi);
        bool overInfo = info.Visible && info.GetGlobalRect().HasPoint(pointer / Dpi);
        bool overMotes = motesWindow.Catches(pointer / Dpi) || crawlersWindow.Catches(pointer / Dpi);
        bool overTutorial = tutorialPanel.Visible && tutorialPanel.GetGlobalRect().HasPoint(pointer / Dpi);
        bool overPopup = checkPopup.Visible && checkPopup.GetGlobalRect().HasPoint(pointer / Dpi);
        bool overNote = main.OverNoteClose(pointer / Dpi) || confirmNew.Catches(pointer / Dpi);
        bool free = inWindow && !overNote && !overToolbar && !overUndo && !overBar && !overMenu && !overAlmanac && !overResearch && !overHub
            && !overInfo && !overMotes && !overTutorial;
        var handle = free ? HandleAt(world) : null;
        // A crawler under the pointer comes first (they stand on the parts): ringed, and a tap takes it.
        var crawlerUnder = free && handle == null && !pressed ? CrawlerUnder(world) : null;
        var partUnder = free && handle == null && crawlerUnder == null ? Garden.NodeAt(world, HoverSlop) : null;
        // In the Crawlers view a part isn't hovered or taken, but still holds the pointer (clicks don't fall through).
        var under = PartsTakeTaps ? partUnder : null;
        var underTool = handle ?? (Building && free && under == null ? Garden.ShapingAt(world, HoverSlop) : null);
        bool onBackdrop = Building && inWindow && main.View.OnBackdrop(world);
        MoveGarden();
        var viewport = GetViewport().GetVisibleRect().Size / Dpi;
        if (Building)
        {
            shapingBar.Refresh(Garden);
            // Set down over the backdrop as build mode opens, then still (a bar that glides is hard to hit).
            if (main.View.BackdropShown) barAt ??= ToViewport(main.View.BackdropTop) / Dpi;
            if (barAt is { } bar) shapingBar.Follow(bar, viewport);
        }
        if (movingTool != null) MoveTool();
        PlaceUndo(delta);
        partCard.Update(Garden, main.GrowthSpeed, delta);
        gardenCard.Update(Garden, main.GrowthSpeed, delta);
        // The Crawlers view's window (its list): a hovered row rings its crawler.
        if (!crawlersWindow.IsOpen) listHover = null;
        crawlersWindow.Selected = selectedCrawler;
        crawlersWindow.Update(Garden, pointer / Dpi, viewport, delta);
        main.View.HoveredCrawler = listHover ?? crawlerUnder;
        main.View.SelectedCrawler = selectedCrawler is { Dead: false } ? selectedCrawler : null;
        motesWindow.Update(Garden, main.GrowthSpeed, pointer / Dpi, viewport, delta);
        almanac.Update(Garden, pointer / Dpi, viewport, delta);
        research.Update(Garden, main.GrowthSpeed, pointer / Dpi, viewport, delta);
        if (hubPanel.IsOpen && !Garden.HubPlanted) hubPanel.Close(); // pruned: its levels sleep
        hubPanel.Update(Garden, main.GrowthSpeed, pointer / Dpi, viewport, delta);
        skillMap.Update(Garden, pointer / Dpi, viewport, delta);
        coreMenu.SetActive(Tool.Info, gardenInfo);
        coreMenu.SetActive(Tool.Almanac, almanac.IsOpen);
        coreMenu.SetActive(Tool.Research, research.IsOpen);
        coreMenu.SetDot(Tool.Research, main.View.Alerts && Garden.UpgradeAffordable && !research.IsOpen);
        coreMenu.SetActive(Tool.Build, Building);
        PlaceCard();
        if (motesPending && info.Visible && info.Size.X > 0) motesPending = !OpenBeside(motesWindow); // (once the info panel is set down)
        if (crawlersPending && info.Visible && info.Size.X > 0)
        {
            crawlersWindow.Prime(Garden);
            crawlersPending = !OpenBeside(crawlersWindow);
        }
        if (coreMenu.IsOpen) coreMenu.Follow(ToViewport(Garden.Core.Position) / Dpi, Garden.Core.Spec.Radius * ViewScale, viewport);
        // A selected Bloomling that fills while it's selected offers its evolutions as it does, without another tap
        // (Jeremy, Nov 3).
        // (Only as it fills: closed by Escape or a click elsewhere, it stays closed until the Bloomling is tapped.)
        bool choosing = selected is { Choosing: true } && partCard.Part == selected;
        if (choosing && !selectedWasChoosing && !evolutionMenu.IsOpen && Mode == DisplayMode.Active && Garden.Nodes.Contains(selected!))
            evolutionMenu.Open(Garden, selected!);
        selectedWasChoosing = choosing;
        // A Bloomling's choice follows it, and goes once it's chosen, bloomed or pruned.
        if (evolutionMenu.IsOpen)
        {
            if (evolutionMenu.Bloomling is { } bloomling && Garden.Nodes.Contains(bloomling) && bloomling.Choosing)
                evolutionMenu.Follow(ToViewport(bloomling.Position) / Dpi, bloomling.Spec.Radius * ViewScale, viewport);
            else evolutionMenu.Close();
        }

        if (pressed && !Input.IsMouseButtonPressed(MouseButton.Left)) Release();

        // The core's toolbar stays while its menu is open.
        bool overTarget = toolbar.Target != null
            ? under == toolbar.Target || (coreMenu.IsOpen && toolbar.Target == Garden.Core)
            : underTool?.Tool == toolbar.TargetTool;
        if (dragging) Garden.HoldTarget = world;
        else UpdateToolbar(delta, overTarget, overToolbar || overMenu);

        if (toolbar.Target is { } target)
        {
            if (!Garden.Nodes.Contains(target)) toolbar.HideAway();
            else
            {
                bool below = (target == Garden.Core && coreMenu.IsOpen && coreMenu.Above)
                    || (target == evolutionMenu.Bloomling && evolutionMenu.IsOpen && evolutionMenu.Above);
                toolbar.Follow(ToViewport(target.Position) / Dpi, target.Spec.Radius * ViewScale, viewport, below);
                toolbar.Refresh();
                if (askPill.Visible)
                {
                    // Centred just over the toolbar, kept on the screen.
                    var size = askPill.GetCombinedMinimumSize();
                    var at = toolbar.Position + new Vector2((toolbar.Size.X - size.X) / 2, -size.Y - UiStyle.ChipGap);
                    askPill.Position = at.Clamp(new Vector2(4, 4), (viewport - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
                    askPill.Size = size;
                }
            }
        }
        else if (toolbar.TargetTool is { } tool)
        {
            if (!Garden.Shaping.Contains(tool) || !Building) toolbar.HideAway();
            else toolbar.Follow(ToViewport(tool.Position) / Dpi, 20 * ViewScale, viewport);
        }
        main.View.Highlight = dragging || pressed ? pressNode : under ?? toolbar.Target ?? selected;
        main.View.HotTool = dragging ? DropTarget(world) : movingTool ?? underTool?.Tool ?? toolbar.TargetTool;
        main.View.HotHandle = dragging ? ShapingHandle.Body
            : movingTool != null ? movingHandle
            : underTool?.Handle ?? ShapingHandle.Body;

        bool catchMouse = pressed || overToolbar || overUndo || overMenu || partUnder != null || crawlerUnder != null || overBar || onBackdrop
            || underTool != null || movingTool != null || gardenGrab != null || overAlmanac || almanac.Dragging
            || overResearch || research.Dragging || overHub || hubPanel.Dragging || skillMap.Dragging || overInfo || infoGrab != null || overMotes || motesWindow.Dragging || crawlersWindow.Dragging
            || overTutorial || tutorialGrab != null || overNote || overPopup || popupGrab != null;
        if (ClickThrough.Supported) ClickThrough.Set(!catchMouse);
        else UpdateRegion(delta);
        bool active = catchMouse || fading || tutorialPanel.Visible || checkPopup.Visible || toolbar.Visible || coreMenu.Visible || evolutionMenu.Visible || Garden.Held != null
            || Garden.Speed > SettledSpeed || main.View.Moving;
        activeTime = active ? SettleSeconds : activeTime - delta;
        SetIdle(activeTime <= 0);
    }

    // While the Move garden handle is held: the whole garden follows the pointer, by the pointer's movement since
    // last frame (no fling: Garden.Translate moves the parts' last positions too).
    void MoveGarden()
    {
        if (gardenGrab is not { } from) return;
        if (!Building || !Input.IsMouseButtonPressed(MouseButton.Left))
        {
            gardenGrab = null;
            return;
        }
        var to = ToSim(ToWorld(PointerInViewport()));
        Garden.Translate(to - from);
        // The backdrop moves with it in the same frame (its glide is for sway and growth, not for a drag).
        main.View.ShiftBackdrop(to - from);
        // The shaping bar moves with it (it's set down over the backdrop and otherwise stays put).
        if (barAt is { } bar) barAt = bar + (ToViewport(to) - ToViewport(from)) / Dpi;
        gardenGrab = to;
    }

    // The window minimised or brought back from outside (its taskbar button, Win+D) changes the mode to match.
    void FollowWindow()
    {
        bool minimised = GetWindow().Mode == Window.ModeEnum.Minimized;
        if (minimised && Mode != DisplayMode.Minimised) SetMode(DisplayMode.Minimised);
        // (On Windows, Minimised hides the window rather than minimising it (see TrayOnly): only the tray icon or the
        // hotkey brings it back.)
        else if (!minimised && Mode == DisplayMode.Minimised && !TrayOnly.Supported) SetMode(DisplayMode.Active);
    }

    // The Undo pill sits centred under the plant (over it if there's no room below), kept on the screen, and glides
    // after the plant as it grows and sways rather than jittering with it.
    void PlaceUndo(double delta)
    {
        undo.Update(Garden, delta);
        if (!undo.Visible)
        {
            undoPlaced = false;
            return;
        }
        var (min, max) = Garden.Bounds();
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var size = undo.GetCombinedMinimumSize();
        var below = ToViewport(new Num.Vector2(Garden.Core.Position.X, max.Y)) / Dpi + new Vector2(-size.X / 2, 14);
        if (below.Y + size.Y > screen.Y - 4) below.Y = ToViewport(min).Y / Dpi - 14 - size.Y;
        var target = below.Clamp(new Vector2(4, 4), (screen - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
        undo.Position = undoPlaced ? undo.Position.Lerp(target, 1 - Mathf.Exp(-6 * (float)delta)) : target;
        undo.Size = size;
        undoPlaced = true;
    }

    // The cards (the garden's above the part's) are set down as they open beside the plant and the core's menu, level
    // with the core: to the right if they fit there, else the left if they fit there, else whichever side has more room
    // (the plant usually lives at the screen's bottom right). Then they stay put while open, their top corner on that
    // side fixed (only pushed back onto the screen past an edge).
    void PlaceCard()
    {
        info.Visible = partCard.Visible || gardenCard.Visible;
        infoDivider.Visible = partCard.Visible && gardenCard.Visible;
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) infoGrab = null;
        if (!info.Visible)
        {
            if (!infoMoved) cardAnchor = null; // (moved by hand, it opens where it was left)
            return;
        }
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var size = info.GetCombinedMinimumSize();
        if (infoGrab is { } grab)
        {
            // Held: it follows the pointer, set down by its top left from now on.
            cardAnchor = PointerInViewport() / Dpi - grab;
            cardOnLeft = false;
            infoMoved = true;
        }
        if (cardAnchor == null) (cardAnchor, cardOnLeft) = Beside(size, top: 60);
        var at = cardAnchor.Value - new Vector2(cardOnLeft ? size.X : 0, 0);
        info.Position = at.Clamp(new Vector2(4, 4), (screen - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
        info.Size = size;
    }

    // Where something this size goes beside the plant and the core's menu (see PlaceCard), its top this far above the
    // core: the top corner on the side it's on, and which side.
    (Vector2 Anchor, bool OnLeft) Beside(Vector2 size, float top)
    {
        const float gap = 16;
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var (min, max) = Garden.Bounds();
        float left = ToViewport(min).X / Dpi, right = ToViewport(max).X / Dpi;
        if (coreMenu.Extent() is { } menu) // a young plant is narrower than the menu's ring
        {
            left = Mathf.Min(left, menu.Position.X);
            right = Mathf.Max(right, menu.End.X);
        }
        var core = ToViewport(Garden.Core.Position) / Dpi;
        float roomRight = screen.X - right - gap, roomLeft = left - gap;
        float wanted = Mathf.Max(size.X, 200);
        bool onLeft = roomRight < wanted && (roomLeft >= wanted || roomLeft > roomRight);
        return (new Vector2(onLeft ? left - gap : right + gap, core.Y - top), onLeft);
    }

    // A tapped part's toolbar goes once the pointer has been off both the part and the toolbar for a while (see
    // Release and _Ready for the other ways it closes).
    void UpdateToolbar(double delta, bool overTarget, bool overToolbar)
    {
        if ((toolbar.Target != null || toolbar.TargetTool != null) && !overTarget && !overToolbar && !devTapped)
        {
            leaveTime += delta;
            if (leaveTime >= LeaveDelay) toolbar.HideAway();
        }
        else leaveTime = 0;
    }

    // Fallback for other platforms: a passthrough region around the plant (in Ambient, just the core). (On Windows
    // nothing outside it would be drawn, hence ClickThrough there.)
    void UpdateRegion(double delta, bool coreOnly = false)
    {
        regionTimer -= delta;
        if (regionTimer > 0) return;
        regionTimer = 0.25;
        var (min, max) = Garden.Bounds();
        if (coreOnly)
        {
            var r = new Num.Vector2(Garden.Core.Spec.Radius);
            (min, max) = (Garden.Core.Position - r, Garden.Core.Position + r);
        }
        foreach (var tool in Building ? Garden.Shaping : [])
        {
            min = Num.Vector2.Min(min, tool.Position - new Num.Vector2(60));
            max = Num.Vector2.Max(max, tool.Position + new Num.Vector2(60));
        }
        var toWindow = GetViewport().GetCanvasTransform();
        var a = toWindow * (GardenView.V(min) - new Vector2(RegionMargin, RegionMargin));
        var b = toWindow * (GardenView.V(max) + new Vector2(RegionMargin, RegionMargin));
        DisplayServer.WindowSetMousePassthrough([a, new Vector2(b.X, a.Y), b, new Vector2(a.X, b.Y)]);
    }

    void SetIdle(bool idle)
    {
        if (idle == idling) return;
        idling = idle;
        OS.LowProcessorUsageModeSleepUsec = 1_000_000 / IdleRate;
        OS.LowProcessorUsageMode = idle;
    }

    // Dev aids for --screenshot runs, once the garden is set up: --inspect=home or =crawler (step 7c: a Home's card, or
    // the first crawler selected and its card), --inspect (a lab's card, or the core's if it has
    // none), --inspect=core or --inspect=garden; --coremenu opens the core's menu (--coremenu=settings with that
    // slot's name showing); --tap=full or --tap=forming taps a stem with every link taken, or a part forming a bud
    // (starting a lab bud on a stem if none is), or --tap=spot the part the tutorial's step asks you to tap, its toolbar
    // staying open, or --tap=bloomling a Bloomling (its evolutions
    // open if it waits for its choice, the first one's card showing); --almanac opens the Almanac (--almanac=codex or
    // =evolutions at that page), --research the Research panel (--research=hint with the Stems card's hint showing),
    // --hubpanel the Hub tapped (its card, toolbar and panel);
    // --newgarden opens the New garden question; --ambient starts in Ambient, and --corehover acts as if the pointer
    // were on the core.
    void DevFlags()
    {
        devFlagsDone = true;
        var args = DevArgs.All;
        string? Value(string name) => args.FirstOrDefault(a => a == $"--{name}" || a.StartsWith($"--{name}="))
            is { } a ? (a.Contains('=') ? a[(a.IndexOf('=') + 1)..] : "") : null;
        if (Value("coremenu") is { } slot)
        {
            OpenCoreMenu();
            if (Enum.TryParse<Tool>(slot, true, out var named)) coreMenu.Labelled = named;
        }
        switch (Value("inspect"))
        {
            case "garden":
                gardenInfo = true;
                Select(Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Lab) ?? Garden.Core);
                break;
            case "core": Select(Garden.Core); break;
            // Step 7c: a Home's card, or a crawler's (the first, its card in the part card's place).
            case "home": Select(Garden.Nodes.FirstOrDefault(n => n.Spec.IsHome) ?? Garden.Core); break;
            case "crawler":
                if (Garden.Colony.Crawlers.FirstOrDefault() is { } crawler) SelectCrawler(crawler);
                break;
            case "wild": Select(Garden.Nodes.FirstOrDefault(n => n.Spec.IsWild) ?? Garden.Core); break;
            case "" or "lab": Select(Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Lab) ?? Garden.Core); break;
        }
        // As if a part were tapped: its toolbar and card. A stem with every link taken, or a part forming a bud.
        PlantNode? tapped = Value("tap") switch
        {
            "full" => Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Stem && n.Links >= n.MaxLinks && !n.FormingBud),
            "bloomling" => Garden.Nodes.FirstOrDefault(n => n.Choosing) ?? Garden.Nodes.FirstOrDefault(n => n.IsBloomling),
            "home" => Garden.Nodes.FirstOrDefault(n => n.Spec.IsHome), // (its toolbar's skill-map button, 7d)
            "spot" => (Garden.Tutorial is { } t && Tutorial.Kind(t) is { } k ? Tutorial.Spot(Garden, k) : null)
                ?? Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Stem), // the step's part (a stem still growing in: the first)

            "forming" => Garden.Nodes.FirstOrDefault(n => n != Garden.Core && n.FormingBud)
                ?? Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Stem && Garden.SproutFrom(n, NodeKind.Lab)),
            _ => null,
        };
        if (tapped != null)
        {
            Tap(tapped);
            devTapped = true; // its toolbar stays, with no pointer to keep it
            if (evolutionMenu.IsOpen) evolutionMenu.Labelled = 0; // the first evolution's card showing
        }
        if (Value("almanac") is { } page)
        {
            SetAlmanac(true);
            if (page == "basics") almanac.ShowPage(Almanac.Page.Basics);
            else if (page == "codex") almanac.ShowPage(Almanac.Page.Codex);
            else if (page == "evolutions") almanac.ShowPage(Almanac.Page.Evolutions);
            // --almanacsize=W,H: its size (at 100%), to see a whole page in one shot.
            if (Value("almanacsize")?.Split(',') is [var w, var h]) almanac.Resize(new Vector2(float.Parse(w), float.Parse(h)));
        }
        if (Value("research") is { } shown)
        {
            SetResearch(true);
            if (shown == "hint") research.Hinting = Track.Stems; // as if the pointer were on its (i)
        }
        // As if the biggest branch off a stem were tapped and Prune picked once: the prune's question showing.
        if (Value("askprune") != null && Garden.Nodes.Where(n => n.Parent is { } p && p != Garden.Core && !n.Spec.IsFruit)
                .MaxBy(PartsIn) is { } branch)
        {
            Tap(branch);
            devTapped = true;
            Use(Tool.Prune);
        }
        // As if the Hub were tapped and its upgrades button pressed: its card, toolbar and panel.
        if (Value("hubpanel") != null && Garden.Hub is { } hub)
        {
            Tap(hub);
            devTapped = true;
            OpenHubPanel();
        }
        if (Value("collapsed") != null) Garden.ChecklistCollapsed = true; // (Next steps minimized)
        if (Value("skillmap") is { } preset) OpenSkillMap(preset, Value);
        if (Value("newgarden") != null) confirmNew.Open(GetViewport().GetVisibleRect().Size / Dpi);
        if (Value("ambient") != null)
        {
            SetMode(DisplayMode.Ambient);
            Rescale(() => modeBlend = 1); // already eased
            opacity = AmbientOpacity;
            devCoreHover = Value("corehover") != null;
        }
    }

    // Dev aid (--traytest=SECONDS): from 5 s after launch, off to the tray and back every SECONDS (as the tray icon
    // would), to watch the window come back without touching anything.
    double trayTestEvery = -1, trayTestNext = 5;
    void TrayTest()
    {
        if (trayTestEvery < 0)
        {
            var arg = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--traytest="));
            trayTestEvery = arg == null ? 0 : double.Parse(arg["--traytest=".Length..]);
        }
        if (trayTestEvery <= 0 || Time.GetTicksMsec() / 1000.0 < trayTestNext) return;
        trayTestNext += trayTestEvery;
        GD.Print($"TRAYTEST {(Mode == DisplayMode.Minimised ? "show" : "hide")} at {Time.GetTicksMsec()} ms");
        SetMode(Mode == DisplayMode.Minimised ? DisplayMode.Active : DisplayMode.Minimised);
    }

    // ==== INPUT ==== \\

    // Unhandled, so the toolbar's buttons get their clicks first.
    public override void _UnhandledInput(InputEvent e)
    {
        if (Garden.CatchingUp && e is InputEventMouse) return; // (see _Process: untouchable while it catches up)
        // Keys reach the window only once it has the focus (a click on the plant in Active mode). Off Windows there's
        // no system-wide hotkey, so the same keys toggle the mode here.
        if (e is InputEventKey { Pressed: true, Echo: false, CtrlPressed: true } key)
        {
            if (key.Keycode == Key.Z) UndoPrune();
            else if (key.Keycode == Key.B && (Building || Garden.TutorialAllows(TutorialAction.Build))) SetBuilding(!Building);
            else if (key.Keycode == Key.G && key.AltPressed && !Hotkey.Registered)
                SetMode(Mode == DisplayMode.Active ? DisplayMode.Ambient : DisplayMode.Active);
            else return;
            GetViewport().SetInputAsHandled();
            return;
        }
        // Escape closes one thing at a time: the core's menu, then build mode, then the card.
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            if (evolutionMenu.IsOpen) evolutionMenu.Close();
            else if (coreMenu.IsOpen) CloseCoreMenu();
            else if (Building) SetBuilding(false);
            else if (partCard.IsOpen || gardenCard.IsOpen) Select(null);
            else return;
            GetViewport().SetInputAsHandled();
            return;
        }
        // In Ambient only the core takes clicks (see _Process): a tap on it wakes the garden, with its menu open.
        if (Mode == DisplayMode.Ambient && e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } wake
            && Garden.NodeAt(ToSim(ToWorld(wake.Position)), HoverSlop) == Garden.Core)
        {
            SetMode(DisplayMode.Active);
            OpenCoreMenu();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Mode != DisplayMode.Active) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed)
            {
                var at = ToSim(ToWorld(button.Position));
                var handle = HandleAt(at);
                // A crawler (step 7c) is tapped as it's pressed: it can't be dragged.
                if (handle == null && CrawlerUnder(at) is { } crawler)
                {
                    CloseCoreMenu();
                    evolutionMenu.Close();
                    TapCrawler(crawler);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                pressNode = handle == null ? Garden.NodeAt(at, HoverSlop) : null;
                // In the Crawlers view a press on a part (missing the crawlers) does nothing: no selecting, no
                // dragging, and a crawler's card stays open (they move, so a near miss shouldn't close it).
                if (pressNode != null && !PartsTakeTaps)
                {
                    pressNode = null;
                    GetViewport().SetInputAsHandled();
                    return;
                }
                // A press anywhere but the core (its own buttons take their clicks first) closes its menu.
                if (pressNode != Garden.Core) CloseCoreMenu();
                if (pressNode != evolutionMenu.Bloomling) evolutionMenu.Close();
                // A potted part is locked: taking it takes its pot, in build mode or not (a tap still opens the part's
                // toolbar).
                if (pressNode?.TiedTo is { Kind: ShapingKind.Pot } held)
                {
                    StartMoving(held, ShapingHandle.Body, at);
                    movingPart = pressNode;
                    pressNode = null;
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (pressNode == null)
                {
                    if ((handle ?? (Building ? Garden.ShapingAt(at, HoverSlop) : null)) is { } hit)
                    {
                        StartMoving(hit.Tool, hit.Handle, at);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    Select(null); // a click off the plant (where clicks fall through, losing the focus does this)
                    if (Building)
                    {
                        toolbar.HideAway();
                        GetViewport().SetInputAsHandled();
                    }
                    return;
                }
                pressed = true;
                dragging = false;
                dragStartMouse = DisplayServer.MouseGetPosition();
                GetViewport().SetInputAsHandled();
            }
            else if (pressed) Release();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            OpenSettings(DisplayServer.MouseGetPosition());
        }
        else if (e is InputEventMouseMotion && pressed && !dragging)
        {
            if (((Vector2)(DisplayServer.MouseGetPosition() - dragStartMouse)).Length() > DragThreshold * Dpi)
            {
                dragging = true;
                toolbar.HideAway();
                CloseCoreMenu();
                Garden.Grab(pressNode!);
            }
        }
    }

    // A tap is a press without a drag (see Tap). In build mode, a part dragged and let go over a pot or trellis is
    // tied to it.
    void Release()
    {
        if (!dragging && pressNode != null && Garden.Nodes.Contains(pressNode)) Tap(pressNode);
        if (dragging && pressNode != null && DropTarget(ToSim(ToWorld(PointerInViewport()))) is { } tool)
            if (Garden.TutorialAllows(TutorialAction.Tie, pressNode.Spec.Kind)) Garden.Tie(pressNode, tool);
        if (Garden.Held != null) Garden.LetGo();
        pressed = dragging = false;
        pressNode = null;
    }

    // Crawlers or parts, never both (Jeremy, playtest 3: "don't allow selecting a crawler unless in crawler view";
    // "when in crawler view, don't allow selecting nodes, just crawlers"). In the Crawlers view only crawlers are
    // hovered and tapped; in every other view only parts.
    bool PartsTakeTaps => !main.View.CrawlerHalos;

    Crawler? CrawlerUnder(System.Numerics.Vector2 at) =>
        PartsTakeTaps ? null : main.View.CrawlerAt(at, CrawlerSlop);

    // A tapped part is selected (its card shows) and its toolbar opens. Tapping the selected part again closes both
    // (the core: its menu too). A Bloomling waiting for its choice opens its evolutions too (see EvolutionMenu).
    void Tap(PlantNode node)
    {
        bool again = node == Garden.Core ? coreMenu.IsOpen : selected == node && partCard.Part == node;
        if (again)
        {
            CloseCoreMenu();
            evolutionMenu.Close();
            if (toolbar.Target == node) toolbar.HideAway();
            Select(null);
        }
        else if (node == Garden.Core) OpenCoreMenu();
        else
        {
            Select(node);
            toolbar.ShowFor(node);
            if (node.Choosing) evolutionMenu.Open(Garden, node);
        }
    }

    // The Hub's panel opens from the upgrades button on the Hub's toolbar and stays until that button or its ✕ closes it
    // (or the Hub is pruned): the first time beside the plant, like the Research panel, then wherever it was left.
    void OpenHubPanel()
    {
        hubPanel.Fit(GetViewport().GetVisibleRect().Size / Dpi); // (as high as the screen allows)
        var size = hubPanel.GetCombinedMinimumSize();
        var (anchor, onLeft) = Beside(size, top: size.Y / 2);
        hubPanel.Open(anchor - new Vector2(onLeft ? size.X : 0, 0));
    }

    // The skill map opens from a Home's toolbar or the Crawlers window's header, and closes from either or its ✕: the
    // first time in the middle of the screen (it's tall), then wherever it was left.
    void ToggleSkillMap()
    {
        if (skillMap.IsOpen) skillMap.Close();
        else OpenSkillMap();
    }

    void OpenSkillMap()
    {
        skillMap.ShowGarden(Garden);
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        skillMap.Fit(screen);
        var size = skillMap.GetCombinedMinimumSize();
        skillMap.Open(((screen - size) / 2).Max(new Vector2(4, FloatingWindow.ScreenGap)));
    }

    // The skill map's buy: a node, if the wisdom covers it (a journal line; no node has an effect yet).
    void BuySkill(Skill id)
    {
        if (!Garden.BuySkill(id)) return;
        skillMap.RefreshNow();
    }

    // Dev (--skillmap[=PRESET]): opens the skill map, first granting the garden's colony a preset of nodes, unpaid:
    // none (the default: the colony's own), early (6 nodes), mid (17), late (32) or all. On a --profile save they stay.
    // --skillsel=NODE selects a node (its name, effect and cost showing, e.g. Ponder2), --skillhover=NODE hovers one,
    // --skilllabels=mixed|names|short picks how names show, and --wisdom=N sets the colony's wisdom.
    void OpenSkillMap(string preset, Func<string, string?> value)
    {
        foreach (var id in SkillPreset(preset)) Garden.Colony.Grant(id);
        if (value("wisdom") is { } w && double.TryParse(w, out var wisdom))
        {
            Garden.Colony.Wisdom = wisdom;
            Garden.Colony.WisdomEarned = Math.Max(Garden.Colony.WisdomEarned, wisdom); // (so it saves)
        }
        if (Enum.TryParse<SkillMapPanel.Labels>(value("skilllabels") ?? "", true, out var labels)) skillMap.LabelMode = labels;
        if (int.TryParse(value("skilllayout") ?? "", out var layout)) SkillGraph.UseLayout(layout); // (MOCKS, Dec 16)
        if (Enum.TryParse<Skill>(value("skillsel") ?? "", true, out var sel)) skillMap.Select(sel);
        if (Enum.TryParse<Skill>(value("skillhover") ?? "", true, out var hov)) skillMap.Hover(hov);
        OpenSkillMap();
    }

    static IEnumerable<Skill> SkillPreset(string name)
    {
        Skill[] early = [Skill.Research, Skill.Breed, Skill.Wisdom, Skill.Research2, Skill.Ponder, Skill.Eating1];
        Skill[] mid = [.. early, Skill.Power, Skill.Tend, Skill.Longevity1, Skill.Shaman, Skill.Ponder2, Skill.IdleToPonder,
            Skill.Power2, Skill.Speed1, Skill.Eating2, Skill.Breed2, Skill.TendRefresh];
        Skill[] late = [.. mid, Skill.Sturdy1, Skill.Dance, Skill.Elite, Skill.Bless2, Skill.Buff, Skill.Execute, Skill.Tend2,
            Skill.Longevity2, Skill.Research3, Skill.Ponder3, Skill.EliteSpeed, Skill.Speed2, Skill.Dance2, Skill.Power3, Skill.Eating3,
            Skill.Learning, Skill.Chorus, Skill.Greenstep1, Skill.StrongBacks1, Skill.Devotion];
        return name switch
        {
            "early" => early,
            "mid" => mid,
            "late" => late,
            "all" => Enum.GetValues<Skill>(),
            _ => [],
        };
    }

    // The Hub panel's buy: a kind's next level, if the points cover it (its effect rises at once).
    void BuyHubLevel(NodeKind kind)
    {
        if (!Garden.BuyHubLevel(kind)) return;
        hubPanel.RefreshNow();
        partCard.RefreshNow();
    }

    // A pick from a Bloomling's evolutions: chosen (its store rises to the target), and the menu goes.
    void ChooseEvolution(EvolutionKind kind)
    {
        if (evolutionMenu.Bloomling is { } bloomling) Garden.Choose(bloomling, kind);
        evolutionMenu.Close();
        partCard.RefreshNow();
        gardenCard.RefreshNow();
        motesWindow.RefreshNow();
    }

    void OpenCoreMenu()
    {
        Select(Garden.Core);
        toolbar.ShowFor(Garden.Core);
        coreMenu.Open();
        coreMenu.Follow(ToViewport(Garden.Core.Position) / Dpi, Garden.Core.Spec.Radius * ViewScale,
            GetViewport().GetVisibleRect().Size / Dpi);
    }

    void CloseCoreMenu()
    {
        if (!coreMenu.IsOpen) return;
        coreMenu.Close();
        if (toolbar.Target == Garden.Core) toolbar.HideAway();
        ShowGardenCard();
    }

    // The core menu's slots: Info (the garden card) and Build (build mode) switch on or off, lit while on, and leave
    // the menu and the core's toolbar open; the rest close it and do their job.
    void PickFromCoreMenu(Tool tool)
    {
        switch (tool)
        {
            case Tool.Info:
                gardenInfo = !gardenInfo;
                coreMenu.SetActive(Tool.Info, gardenInfo);
                if (gardenInfo) Garden.ActChecklist(ChecklistItem.GardenInfo);
                ShowGardenCard();
                return;
            case Tool.Build:
                if (!Building && !Garden.TutorialAllows(TutorialAction.Build)) return;
                SetBuilding(!Building);
                coreMenu.SetActive(Tool.Build, Building);
                return;
            case Tool.Almanac:
                SetAlmanac(!almanac.IsOpen);
                return;
            case Tool.Research:
                if (!research.IsOpen && !Garden.TutorialAllows(TutorialAction.Research)) return;
                SetResearch(!research.IsOpen);
                return;
        }
        CloseCoreMenu();
        switch (tool)
        {
            case Tool.Ambient: SetMode(DisplayMode.Ambient); break;
            case Tool.Minimise: SetMode(DisplayMode.Minimised); break;
            case Tool.Settings: OpenSettings(DisplayServer.MouseGetPosition()); break;
        }
    }

    // The part's card, or with none, no part card (and the garden's goes with it).
    // Dev aid (screenshots): "--info" turns Info on and selects a part (the first lab, else the core), so the garden's
    // card shows above the part's; "--view=power", "--view=motes" or "--view=crawlers" switches on a special view there (--view alone turns Info on too).
    public void DevShowInfo(string? view)
    {
        gardenInfo = true;
        coreMenu.SetActive(Tool.Info, true);
        Select(Garden.Nodes.FirstOrDefault(n => n.Spec.Kind == NodeKind.Lab) ?? Garden.Core);
        var heat = view switch
        {
            "power" => HeatView.Power, "motes" => HeatView.Blobs, "crawlers" => HeatView.Crawlers, _ => HeatView.None,
        };
        gardenCard.SetView(heat);
        ShowView(heat);
    }

    void Select(PlantNode? node)
    {
        if (node != null) partCard.ShowPart(node);
        else partCard.Close();
        selected = node;
        selectedCrawler = null;
        ShowGardenCard();
    }

    // A crawler tapped in the garden or picked in the Crawlers list (step 7c): selected (ringed), its card in the part
    // card's place; tapped again in the garden, put away.
    void TapCrawler(Crawler crawler)
    {
        if (selectedCrawler == crawler && partCard.Crawler == crawler) Select(null);
        else SelectCrawler(crawler);
    }

    void SelectCrawler(Crawler crawler)
    {
        toolbar.HideAway();
        partCard.ShowCrawler(crawler);
        selected = null;
        selectedCrawler = crawler;
        ShowGardenCard();
    }

    // The Almanac's window opens and closes only from its slot or its ✕. The first time, it's set down beside the plant
    // (on the side with room, its top level with the core's); then it opens wherever it was left.
    void SetAlmanac(bool on)
    {
        coreMenu.SetActive(Tool.Almanac, on);
        if (!on)
        {
            almanac.Close();
            return;
        }
        Garden.ActChecklist(ChecklistItem.Almanac);
        var size = new Vector2(Almanac.Width, Almanac.Height);
        var (anchor, onLeft) = Beside(size, top: size.Y / 2);
        almanac.Open(anchor - new Vector2(onLeft ? size.X : 0, 0));
    }

    // The Research panel opens and closes only from its slot or its ✕, like the Almanac: the first time beside the
    // plant, its middle level with the core, then wherever it was left.
    void SetResearch(bool on)
    {
        coreMenu.SetActive(Tool.Research, on);
        if (!on)
        {
            research.Close();
            return;
        }
        var size = research.GetCombinedMinimumSize();
        var (anchor, onLeft) = Beside(size, top: size.Y / 2);
        research.Open(anchor - new Vector2(onLeft ? size.X : 0, 0));
        Garden.ActTutorial(TutorialStep.Genes); // (the step that asks for it)
    }

    // The Research panel's Buy: the track's next upgrade, if the balance covers it (the caps rise at once, and the
    // garden card shows the new ones).
    void Buy(Track track)
    {
        if (!Garden.Buy(track)) return;
        research.RefreshNow();
        gardenCard.RefreshNow();
        motesWindow.RefreshNow();
        partCard.RefreshNow();
    }

    // With Info on, the garden's card shows above the part's while the player is tending: a part selected, or the
    // core's menu open. A click off the plant puts it away; the next tap on it brings it back, until Info is off.
    void ShowGardenCard()
    {
        if (gardenInfo && (selected != null || selectedCrawler != null || coreMenu.IsOpen)) gardenCard.ShowGarden();
        else
        {
            gardenCard.Close();
            // A special view switched on there ends with it.
            if (gardenCard.View != HeatView.None)
            {
                gardenCard.SetView(HeatView.None);
                ShowView(HeatView.None);
            }
        }
    }

    // A special view (Power, Mote paths) drawn over the plant, or none; Mote paths counts the motes' traffic while on,
    // and shows its card.
    void ShowView(HeatView view)
    {
        main.View.Heat = view;
        Garden.TrackTraffic = view == HeatView.Blobs;
        // Mote paths brings its window (Jeremy, Dec 4).
        motesPending = view == HeatView.Blobs; // (opened once the info panel is set down: see _Process)
        if (!motesPending) motesWindow.Close();
        // So does Crawlers (Jeremy, Dec 4).
        crawlersPending = view == HeatView.Crawlers;
        if (!crawlersPending) crawlersWindow.Close();
        activeTime = SettleSeconds;
    }

    // A view's window (Mote paths, Crawlers) opens the first time beside the info panel, tops level, on the side away
    // from the plant where the screen has room (else the other), 8 px apart; then where it was left.
    bool OpenBeside(FloatingWindow window)
    {
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var size = window.GetCombinedMinimumSize();
        float gap = UiStyle.Px(8);
        float coreX = ToViewport(Garden.Core.Position).X / Dpi;
        bool left = info.Position.X + info.Size.X / 2 < coreX; // (the panel on the plant's left: further left)
        float leftX = info.Position.X - gap - size.X, rightX = info.Position.X + info.Size.X + gap;
        if (left && leftX < 4) left = false;
        else if (!left && rightX + size.X > screen.X - 4) left = leftX >= 4;
        window.Open(new Vector2(left ? leftX : rightX, info.Position.Y));
        return true;
    }

    void OpenSettings(Vector2I at)
    {
        CheckMenu();
        menu.Popup(new Rect2I(at, Vector2I.Zero));
    }

    // A part and every part on it (fruit left out).
    static int PartsIn(PlantNode n) => 1 + n.Branches.Sum(PartsIn);

    // Shows the hint over the toolbar for this part and tool; the same tool picked again does the action.
    // (A prune asks without framing it: framesForming false.)
    void Ask(PlantNode part, Tool tool, string text, Action action, bool framesForming = true)
    {
        askFrames = framesForming;
        askFor = part;
        askTool = tool;
        toolbar.SetArmed(tool);
        askText.Text = text;
        askAction = action;
        askPill.Visible = true;
        askPill.Size = Vector2.Zero; // (shrinks to the new text)
        // Its card shows, with the Forming line framed (see Beckon): the growth a second tap would lose.
        if (selected != part) Select(part);
        partCard.BeckonForming = framesForming;
        partCard.RefreshNow();
    }

    // Moves the tutorial on as its steps are done (in any mode: they're checks on the garden), and shows the step in
    // Active, with its beckon and what it holds back.
    void UpdateTutorial(double delta)
    {
        if (Garden.Tutorial is { } && Garden.AdvanceTutorial()) tutorialFlash = TutorialFlashSeconds;
        var step = Garden.Tutorial;
        // Waiting for a bud: its part is selected, so its card shows the Forming line (beckoned).
        if (step != shownStep && step is TutorialStep.GroveWait or TutorialStep.StemWait
            && Tutorial.Forming(Garden, Tutorial.Kind(step.Value)!.Value) is { } forming)
            Select(forming);
        bool farewellNow = step == TutorialStep.Farewell && shownStep == TutorialStep.Done; // (confetti: see below)
        shownStep = step;
        if (step == TutorialStep.Tools && !Building) Garden.ActTutorial(TutorialStep.Tools); // build mode closed
        coreMenu.SetEnabled(Tool.Build, Garden.TutorialAllows(TutorialAction.Build) || Building);
        coreMenu.SetEnabled(Tool.Research, Garden.TutorialAllows(TutorialAction.Research) || research.IsOpen);
        bool shown = step != null && Mode == DisplayMode.Active && main.HiddenReason == null;
        tutorialPanel.Visible = shown;
        tutorialArrow.Visible = false; // (PointArrow shows it again)
        Beckon(shown ? step : null);
        if (!shown) return;
        var s = step!.Value;
        tutorialTitle.Text = Tutorial.Title(s);
        tutorialText.Text = Tutorial.Text(s)
            .Replace("{Growth}", $"[color=#{NodeSpecs.All[NodeKind.Grove].Rgb:X6}]●[/color]")
            .Replace("{Genes}", $"[color=#{NodeSpecs.All[NodeKind.Lab].Rgb:X6}]●[/color]");
        tutorialMark.Show(s);
        // Next steps (Dec 1): its name in the header, with how many of its items are done and the chevron, no step title
        // or dots and no button; minimized, the header alone.
        bool next = s == TutorialStep.Done, collapsed = next && Garden.ChecklistCollapsed;
        tutorialContinue.Visible = s is TutorialStep.Welcome or TutorialStep.Core or TutorialStep.Farewell;
        tutorialContinue.Text = s == TutorialStep.Farewell ? "OK" : "Continue"; // (the farewell's OK ends the tutorial)
        tutorialHeading.Text = next ? "Next steps" : "Getting started";
        tutorialDots.Visible = !next && s != TutorialStep.Farewell;
        tutorialCount.Visible = tutorialChevron.Visible = next;
        if (next)
        {
            var items = Checklist.All.Where(e => e.List.HasFlag(ChecklistList.Next)).ToList();
            tutorialCount.Text = $"{items.Count(e => Garden.Ticked.Contains(e.Item))}/{items.Count}";
            tutorialChevron.Collapsed = collapsed;
        }
        tutorialTitleRow.Visible = !next;
        tutorialDivider.Visible = tutorialWordsBox.Visible = !collapsed;
        ShowChecklist(s);
        tutorialPicture.Visible = s == TutorialStep.Core;
        tutorialDots.Set(Tutorial.Pip(s), Tutorial.Pips);
        tutorialFlash = Math.Max(0, tutorialFlash - (float)delta);
        tutorialPanel.Modulate = UiStyle.Flash(tutorialFlash);
        PlaceTutorial(delta);
        // Next steps done, the farewell: a burst of confetti from the panel (Jeremy, Dec 1).
        if (farewellNow) toolbarLayer.AddChild(new Confetti(tutorialPanel.GetGlobalRect().GetCenter()));
        PointArrow(delta);
    }

    TutorialStep? shownStep;

    // The step's checklist (see Checklist; Jeremy's plan, Dec 1): on Wait for Genes the soft one, on Next steps its
    // own, under the step's text. Each item shown (one at the top, or one whose parent has ticked) is a row: a tick
    // circle, filled in the accent once done, and its name, dim once done, a child indented under its parent.
    void ShowChecklist(TutorialStep step)
    {
        var list = Checklist.ListAt(step);
        var shown = list is { } l
            ? Checklist.All.Where(e => e.List.HasFlag(l) && (e.Parent is not { } p || Garden.Ticked.Contains(p))).ToList()
            : [];
        var key = (list, shown.Count, Garden.Ticked.Count);
        tutorialChecklist.Visible = shown.Count > 0;
        if (key == checklistShown) return;
        checklistShown = key;
        foreach (var child in tutorialChecklist.GetChildren())
        {
            tutorialChecklist.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var entry in shown)
        {
            bool done = Garden.Ticked.Contains(entry.Item);
            float indent = Checklist.Depth(entry.Item) * UiStyle.Px(16);
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", UiStyle.Px(6));
            if (indent > 0) row.AddChild(new Control { CustomMinimumSize = new Vector2(indent - UiStyle.Px(6), 0), MouseFilter = Control.MouseFilterEnum.Ignore });
            row.AddChild(new ChecklistTick(done));
            row.AddChild(new Label
            {
                Text = entry.Name,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(TutorialWidth - indent - UiStyle.Px(20), 0),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                LabelSettings = UiStyle.FontSmall(done ? UiStyle.TextDim : UiStyle.Text),
            });
            tutorialChecklist.AddChild(row);
        }
        tutorialPanel.Size = Vector2.Zero; // (shrinks or grows to the list)
    }

    (ChecklistList?, int, int)? checklistShown;

    // A checklist item's popup when it ticks (Jeremy's plan, Dec 1), Active only, one at a time (the garden queues
    // them): "COMPLETED", the part's icon and the item's name, its text, and OK. It sits just above the tutorial's
    // panel (below it if there's no room), or beside the plant once the tutorial is over.
    void ShowPopup()
    {
        var item = Mode == DisplayMode.Active && main.HiddenReason == null ? Garden.Popup : null;
        checkPopup.Visible = item != null;
        if (item is not { } shown) return;
        if (shown != popupShown)
        {
            popupShown = shown;
            BuildPopup(Checklist.Of(shown));
        }
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var size = checkPopup.GetCombinedMinimumSize();
        Vector2 at;
        // Dragged by hand (on its own, the tutorial's panel staying put), it stays where it was left, the next
        // popups too (Jeremy, Dec 1).
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) popupGrab = null;
        if (popupGrab is { } grab)
        {
            at = PointerInViewport() / Dpi - grab;
            popupAt = at;
        }
        else if (popupAt is { } left) at = left;
        else if (tutorialPanel.Visible)
        {
            var panel = tutorialPanel.GetGlobalRect();
            at = new Vector2(panel.Position.X, panel.Position.Y - size.Y - TutorialGap);
            if (at.Y < 4) at.Y = panel.End.Y + TutorialGap;
        }
        else
        {
            var (top, onLeft) = Beside(size, top: 60);
            at = new Vector2(onLeft ? top.X - size.X : top.X, top.Y);
        }
        checkPopup.Position = at.Clamp(new Vector2(4, 4), (screen - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
        checkPopup.Size = size;
    }

    ChecklistItem? popupShown;

    void BuildPopup(ChecklistEntry entry)
    {
        foreach (var child in checkPopup.GetChildren())
        {
            checkPopup.RemoveChild(child);
            child.QueueFree();
        }
        var style = UiStyle.Panel();
        style.BorderColor = UiStyle.Accent with { A = 0.50f }; // (as the tutorial's panel: it asks for attention)
        checkPopup.AddThemeStyleboxOverride("panel", style);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", UiStyle.Space2);
        column.AddChild(UiStyle.SectionLabel(new Label { Text = "Completed", MouseFilter = Control.MouseFilterEnum.Ignore }, UiStyle.Accent));
        column.AddChild(UiStyle.Divider());
        var spec = NodeSpecs.All[entry.Icon];
        var title = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        title.AddThemeConstantOverride("separation", UiStyle.Px(8));
        title.AddChild(new ShapeIcon(spec.Shape, UiStyle.KindInk(GardenView.Rgb(spec.Rgb))));
        title.AddChild(new Label
        {
            Text = entry.Name,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(TutorialWidth - UiStyle.Px(24), 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            LabelSettings = UiStyle.FontTitle(UiStyle.Text),
        });
        column.AddChild(title);
        var text = TutorialRich(UiStyle.SizeBody);
        text.Text = entry.Popup ?? "";
        column.AddChild(text);
        var ok = new Button { Text = "OK", FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        UiStyle.Style(ok, UiStyle.ButtonKind.Primary);
        ok.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        ok.Pressed += () =>
        {
            Garden.DismissPopup();
            popupShown = null;
        };
        column.AddChild(ok);
        checkPopup.AddChild(column);
        checkPopup.Size = Vector2.Zero;
    }

    static RichTextLabel TutorialRich(int size)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(TutorialWidth, 0),
        };
        // Bold is the SemiBold file, never a synthesised bold.
        label.AddThemeFontOverride("normal_font", UiStyle.Medium);
        label.AddThemeFontOverride("bold_font", UiStyle.SemiBold);
        label.AddThemeFontSizeOverride("normal_font_size", size);
        label.AddThemeFontSizeOverride("bold_font_size", size);
        label.AddThemeColorOverride("default_color", UiStyle.Text);
        label.AddThemeConstantOverride("line_separation", UiStyle.Px(2));
        return label;
    }

    // Under where the parts' info panel opens (see PlaceCard), on its side of the plant and lined up with it, gliding
    // there as the info panel opens and closes; dragged, it stays where it was left.
    void PlaceTutorial(double delta)
    {
        var screen = GetViewport().GetVisibleRect().Size / Dpi;
        var size = tutorialPanel.GetCombinedMinimumSize();
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) tutorialGrab = null;
        Vector2 wanted;
        if (tutorialGrab is { } grab)
        {
            wanted = PointerInViewport() / Dpi - grab;
            tutorialMoved = true;
            tutorialAt = wanted;
        }
        else if (tutorialMoved && tutorialAt is { } left) wanted = left;
        else
        {
            if (info.Visible) infoHeight = info.Size.Y;
            Vector2 top;
            bool onLeft;
            if (info.Visible && !infoMoved)
                (top, onLeft) = (new Vector2(cardOnLeft ? info.Position.X + info.Size.X : info.Position.X, info.Position.Y), cardOnLeft);
            else (top, onLeft) = Beside(new Vector2(Mathf.Max(size.X, info.Size.X), size.Y), top: 60);
            wanted = new Vector2(onLeft ? top.X - size.X : top.X, top.Y + infoHeight + TutorialGap);
            // (it glides, so the info panel opening doesn't make it jump)
            if (tutorialAt is { } now) wanted = now.Lerp(wanted, Mathf.Min(1, (float)delta * 10));
            tutorialAt = wanted;
        }
        tutorialPanel.Position = wanted.Clamp(new Vector2(4, 4), (screen - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
        tutorialPanel.Size = size;
    }

    // The tutorial's arrow (Dec 1, after the beta testers: one looked a long while for where to grow the grove): a
    // straight line from the nearest point of the panel to the nearest point round the one thing the step's beckon
    // rings or frames, the thing to click (a part, a bud button, a core menu slot, the pot's button, the build bar's
    // check, a card's Forming line, Research's Buy). None while nothing is beckoned. It doesn't steer round anything: the
    // player moves the panel if it's in the way (Jeremy, Dec 1).
    // Only for something to click: none while a step waits for a bud (its part and Forming line are to look at), and of
    // the frames only Research's Buy (Jeremy, Dec 1). A new target (a new step, or the next thing in one) shows its
    // arrow only after ArrowSettleSeconds, once what it points at (a toolbar coming up, a window opening, the panel
    // gliding to its new size) has settled where it will be.
    void PointArrow(double delta)
    {
        var beckoned = Beckoned(toolbarLayer);
        if (beckoned is BeckonFrame frame && !research.IsAncestorOf(frame)) beckoned = null;
        // (Tending Mode, the core held: the empty pot it's to be dropped in. Jeremy, Dec 1.)
        var pot = Garden.Tutorial == TutorialStep.Pot && Garden.Held == Garden.Core
            ? Garden.Shaping.FirstOrDefault(t => t.Kind == ShapingKind.Pot && Garden.Potted(t) == null) : null;
        object? target = Garden.Tutorial is TutorialStep.GroveWait or TutorialStep.StemWait ? null
            : pot ?? beckoned ?? (object?)(main.View.Beckon is { } part && Garden.Nodes.Contains(part) ? part : null);
        if (target != arrowTarget) (arrowTarget, arrowWait) = (target, ArrowSettleSeconds);
        arrowWait = Math.Max(0, arrowWait - delta);
        if (target == null || arrowWait > 0)
        {
            tutorialArrow.Visible = false;
            return;
        }
        var panel = tutorialPanel.GetGlobalRect();
        if (target is BeckonFrame buy) tutorialArrow.Point(panel, buy.GetGlobalRect(), null);
        else if (target is Control button) // (a button's ring: a circle round it)
        {
            var rect = button.GetGlobalRect();
            tutorialArrow.Point(panel, rect, Mathf.Min(rect.Size.X, rect.Size.Y) / 2 + 4);
        }
        else if (target is ShapingTool empty)
        {
            var toViewport = main.View.GetGlobalTransformWithCanvas();
            var c = toViewport * GardenView.V(empty.Position) / Dpi;
            float r = (ShapingTool.EmptyPot + ShapingTool.PotRim + ShapingTool.PotGap) * toViewport.Scale.X / Dpi;
            tutorialArrow.Point(panel, new Rect2(c - new Vector2(r, r), new Vector2(r, r) * 2), r + 4);
        }
        else if (target is PlantNode node)
        {
            var (at, radius) = main.View.RingOf(node);
            var toViewport = main.View.GetGlobalTransformWithCanvas();
            var c = toViewport * at / Dpi;
            float r = radius * toViewport.Scale.X / Dpi;
            tutorialArrow.Point(panel, new Rect2(c - new Vector2(r, r), new Vector2(r, r) * 2), r + 4);
        }
    }

    object? arrowTarget;
    double arrowWait;
    const double ArrowSettleSeconds = 0.4;

    Control? Beckoned(Node under)
    {
        foreach (var child in under.GetChildren())
        {
            if (child == tutorialPanel || child is CanvasItem { Visible: false }) continue;
            if (child is ToolButton { Beckon: true } button) return button;
            if (child is BeckonFrame frame) return frame;
            if (Beckoned(child) is { } found) return found;
        }
        return null;
    }

    // The next thing to touch for the step (Jeremy's script): for a bud, the part to grow it on, then its bud button
    // once the part's toolbar is up; waiting for one, its part (then its card's Forming line, once it's selected); in
    // Tending Mode, the core, Build, the pot, then the core to drop it on; for Research, the core, its slot, then the
    // Stems card's Buy.
    void Beckon(TutorialStep? step)
    {
        PlantNode? part = null;
        Tool? bud = null, slot = null;
        ShapingKind? shaping = null;
        bool forming = false, closeBuild = false;
        Track? buy = null;
        void Open(Tool menuSlot)
        {
            if (coreMenu.IsOpen) slot = menuSlot;
            else part = Garden.Core;
        }
        switch (step)
        {
            case { } s when Tutorial.AsksForBud(s):
                var kind = Tutorial.Kind(s)!.Value;
                if (Tutorial.Spot(Garden, kind) is { } spot)
                {
                    if (toolbar.Visible && toolbar.Target == spot) bud = Enum.Parse<Tool>(kind.ToString());
                    else part = spot;
                }
                break;
            case TutorialStep.GroveWait or TutorialStep.StemWait:
                if (Tutorial.Forming(Garden, Tutorial.Kind(step.Value)!.Value) is { } growing)
                {
                    if (selected == growing && partCard.Visible) forming = true;
                    else part = growing;
                }
                break;
            case TutorialStep.Core:
                part = Garden.Core;
                break;
            case TutorialStep.Pot:
                if (!Building) Open(Tool.Build);
                else if (!Garden.Shaping.Any(t => t.Kind == ShapingKind.Pot)) shaping = ShapingKind.Pot;
                else part = Garden.Core;
                break;
            case TutorialStep.Tools:
                closeBuild = true; // its checkmark
                break;
            case TutorialStep.Genes:
                if (!research.IsOpen) Open(Tool.Research);
                break;
            case TutorialStep.Research:
                if (!research.IsOpen) Open(Tool.Research);
                else buy = Track.Stems;
                break;
        }
        main.View.Beckon = part;
        toolbar.SetBeckon(bud);
        coreMenu.SetBeckon(slot);
        shapingBar.SetBeckon(shaping, closeBuild);
        // (Also while a bud button asks to be tapped again, on the part it asks about: not the tutorial's alone.)
        partCard.BeckonForming = forming || (askPill.Visible && askFrames && askFor != null && partCard.Part == askFor);
        research.Beckon(buy);
    }

    void Unask()
    {
        askPill.Visible = false;
        askAction = null;
        askFor = null;
        askTool = null;
        toolbar.SetArmed(null);
    }

    // Picking a tool does its job and closes the toolbar (and the core's menu, for the core's).
    void Use(Tool tool)
    {
        // The second tap of the tool that asked does it.
        if (askTool == tool && askAction is { } confirmed && toolbar.Target == askFor)
        {
            Unask();
            confirmed();
            partCard.RefreshNow();
            gardenCard.RefreshNow();
            motesWindow.RefreshNow();
            toolbar.HideAway();
            return;
        }
        Unask(); // (another pick forgets what was being asked)
        if (toolbar.TargetTool is { } shaping)
        {
            if (tool == Tool.Remove) Garden.Remove(shaping);
            toolbar.HideAway();
            return;
        }
        if (toolbar.Target is not { } node) return;
        // The Hub's upgrades button opens or closes its panel, its toolbar staying (as the core menu's Research slot).
        if (tool == Tool.HubPanel)
        {
            if (hubPanel.IsOpen) hubPanel.Close();
            else OpenHubPanel();
            return;
        }
        // A Home's skill-map button, the same way (the Crawlers window's header has one too).
        if (tool == Tool.SkillMap)
        {
            ToggleSkillMap();
            return;
        }
        // A bud: grown, or while one forms here, that one cancelled (its own button) or changed (another's).
        if (Toolbar.KindOf(tool) is { } kind)
        {
            var at = node.Spec.IsFruit && node.Parent != null ? node.Parent : node;
            // (Cancelling or changing a forming bud asks first, over the toolbar: its growth would be lost.)
            if (at.Forming is { } forming && at.FormingBud)
            {
                if (!Garden.TutorialAllows(TutorialAction.CancelBud, kind)) return;
                if (Garden.IsBudOf(forming, kind)) Ask(at, tool, "Tap again to cancel", () => Garden.CancelBud(at));
                else if (Garden.CanChangeBud(at, kind)) Ask(at, tool, "Tap again to switch types", () => Garden.ChangeBud(at, kind));
                return;
            }
            else if (Garden.TutorialAllows(TutorialAction.Bud, kind)) Garden.SproutFrom(at, kind);
        }
        switch (tool)
        {
            case Tool.Unhook: Garden.Untie(node); break;
            // Pruning asks first, over the toolbar, as there's no undo (Jeremy, Nov 7); the count says how much goes.
            case Tool.Prune when Garden.TutorialAllows(TutorialAction.Prune):
                int parts = PartsIn(node);
                Ask(node, tool, parts > 1 ? $"Tap again to prune {parts} parts" : "Tap again to prune", () =>
                {
                    Garden.Prune(node); // it drifts off and fades (see Garden.Cut)
                    undo.RefreshNow(); // the Undo pill, at once (if undo is on)
                }, framesForming: false);
                return;
        }
        partCard.RefreshNow();
        gardenCard.RefreshNow();
        motesWindow.RefreshNow();
        toolbar.HideAway();
        CloseCoreMenu();
    }

    void OnMenu(long id)
    {
        switch ((MenuId)id)
        {
            case MenuId.AlwaysOnTop:
                var window = GetWindow();
                window.AlwaysOnTop = !window.AlwaysOnTop;
                break;
            case MenuId.Speed1: main.GrowthSpeed = 1; break;
            case MenuId.Speed60: main.GrowthSpeed = 60; break;
            case MenuId.Speed3600: main.GrowthSpeed = 3600; break;
            case MenuId.Reset:
                // (Shown in the garden's window, so a minimised garden comes back to ask.)
                if (Mode == DisplayMode.Minimised) SetMode(DisplayMode.Active);
                confirmNew.Open(GetViewport().GetVisibleRect().Size / Dpi);
                break;
            case MenuId.Quit: main.SaveAndQuit(); break;
            case MenuId.FruitBorrows: fruitBorrowsPush = !fruitBorrowsPush; break;
            case MenuId.Export: main.ExportTracking(null, reveal: true); break;
            case >= MenuId.TextSize0:
                TextScale = UiStyle.Scales[(int)id - (int)MenuId.TextSize0];
                break;
            case >= MenuId.AmbientIdle0:
                SetAmbient(AmbientOpacity, AmbientScale, IdleRates[(int)id - (int)MenuId.AmbientIdle0]);
                break;
            case >= MenuId.AmbientScale0:
                SetAmbient(AmbientOpacity, AmbientScales[(int)id - (int)MenuId.AmbientScale0], AmbientIdleFps);
                break;
            case >= MenuId.AmbientOpacity0:
                SetAmbient(AmbientOpacities[(int)id - (int)MenuId.AmbientOpacity0], AmbientScale, AmbientIdleFps);
                break;
            case >= MenuId.Idle0: IdleFps = IdleRates[(int)id - (int)MenuId.Idle0]; break;
            case >= MenuId.Size0: PlantScale = Sizes[(int)id - (int)MenuId.Size0]; break;
        }
        CheckMenu();
    }

    public void CheckMenu()
    {
        Check(devMenu, MenuId.AlwaysOnTop, GetWindow().AlwaysOnTop);
        Check(devMenu, MenuId.Speed1, main.GrowthSpeed == 1);
        Check(devMenu, MenuId.Speed60, main.GrowthSpeed == 60);
        Check(devMenu, MenuId.Speed3600, main.GrowthSpeed == 3600);
        Check(devMenu, MenuId.FruitBorrows, fruitBorrowsPush);
        for (int i = 0; i < Sizes.Length; i++) Check(menu, MenuId.Size0 + i, Mathf.IsEqualApprox(Sizes[i], plantScale));
        for (int i = 0; i < UiStyle.Scales.Length; i++) Check(menu, MenuId.TextSize0 + i, Mathf.IsEqualApprox(UiStyle.Scales[i], UiStyle.Scale));
        for (int i = 0; i < IdleRates.Length; i++) Check(menu, MenuId.Idle0 + i, IdleRates[i] == idleFps);
        for (int i = 0; i < AmbientOpacities.Length; i++)
            Check(ambientMenu, MenuId.AmbientOpacity0 + i, Mathf.IsEqualApprox(AmbientOpacities[i], AmbientOpacity));
        for (int i = 0; i < AmbientScales.Length; i++)
            Check(ambientMenu, MenuId.AmbientScale0 + i, Mathf.IsEqualApprox(AmbientScales[i], AmbientScale));
        for (int i = 0; i < IdleRates.Length; i++) Check(ambientMenu, MenuId.AmbientIdle0 + i, IdleRates[i] == AmbientIdleFps);
    }

    // (The Developer submenu is empty in a release build.)
    static void Check(PopupMenu on, MenuId id, bool value)
    {
        int index = on.GetItemIndex((int)id);
        if (index >= 0) on.SetItemChecked(index, value);
    }

    // ==== COORDINATES ==== \\

    // Polled rather than taken from events: the window gets no mouse events while clicks are falling through it.
    Vector2 PointerInViewport() => (Vector2)(DisplayServer.MouseGetPosition() - GetWindow().Position);

    Vector2 ToWorld(Vector2 viewportPoint) => GetViewport().GetCanvasTransform().AffineInverse() * viewportPoint;

    Vector2 ToViewport(Num.Vector2 world) => GetViewport().GetCanvasTransform() * GardenView.V(world);

    static Num.Vector2 ToSim(Vector2 v) => new(v.X, v.Y);
}

// The tutorial's header dots (ui-style.md 3.12): one a step, 5 px, the current one in the accent, the rest faint.
public partial class TutorialDots : Control
{
    // (At the text size.)
    static float Dot => 5 * UiStyle.Scale;
    static float Gap => 4 * UiStyle.Scale;
    int done, count;

    public TutorialDots()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public void Set(int done, int count)
    {
        if (done == this.done && count == this.count) return;
        (this.done, this.count) = (done, count);
        CustomMinimumSize = new Vector2(count * (Dot + Gap) - Gap, Dot);
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < count; i++)
        {
            var c = new Vector2(Dot / 2 + i * (Dot + Gap), Size.Y / 2);
            DrawCircle(c, Dot / 2, i == done ? UiStyle.Accent : UiStyle.TextFaint, true, -1, true);
        }
    }
}

// The tutorial title's mark: the shape of the part the step is about (grove, stem, lab), or the pot in Tending Mode.
public partial class TutorialMark : Control
{
    TutorialStep step;

    public TutorialMark()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(UiStyle.Px(18), UiStyle.Px(18));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public void Show(TutorialStep at)
    {
        Visible = Tutorial.Kind(at) != null || at is TutorialStep.Pot or TutorialStep.Tools or TutorialStep.Research;
        if (at == step) return;
        step = at;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        if (step is TutorialStep.Pot or TutorialStep.Tools)
        {
            ShapingLook.DrawIcon(this, Tool.Pot, c, UiStyle.Text);
            return;
        }
        var spec = NodeSpecs.All[Tutorial.Kind(step) ?? NodeKind.Stem];
        var points = GardenView.UnitPolygon(spec.Shape);
        for (int i = 0; i < points.Length; i++) points[i] = c + points[i].Rotated(-Mathf.Pi / 2) * 7;
        DrawColoredPolygon(points, GardenView.Rgb(spec.Rgb));
    }
}

// The tutorial's picture of the core, on its step (Dec 1): the core as the garden draws it at full power, small,
// between the step's title and its text.
public partial class TutorialPicture : Control
{
    public TutorialPicture()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, UiStyle.Px(44));
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        GardenView.DrawPicture(this, c, NodeSpecs.All[NodeKind.Core], 14);
    }
}

// The tutorial's arrow (Dec 1): a straight line from the nearest point of the panel to the nearest point round the
// thing to click (its ring, or the frame's edge), a gap short at both ends, in the beckon's gold on its soft dark edge,
// its head nudging towards the target in the beckon's breath.
public partial class TutorialArrow : Control
{
    Vector2 from, to;
    const float Gap = 6; // between the arrow's ends and the panel or the target's ring

    public TutorialArrow()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    // From the panel (its rect) to the target: a circle of this radius round the rect's centre, or the rect itself
    // (no radius). In the layer's units.
    public void Point(Rect2 panel, Rect2 target, float? radius)
    {
        var centre = target.GetCenter();
        var start = Nearest(panel, centre);
        Vector2 end;
        if (radius is { } r)
        {
            var away = start - centre;
            end = centre + (away.Length() > 0.01f ? away.Normalized() : Vector2.Up) * (r + Gap);
        }
        else end = Nearest(target.Grow(Gap), start);
        var dir = end - start;
        if (dir.Length() < 24 || panel.Intersects(target))
        {
            Visible = false;
            return;
        }
        from = start + dir.Normalized() * Gap;
        to = end;
        Visible = true;
        QueueRedraw();
    }

    // The point of a rect nearest a point (itself, inside).
    static Vector2 Nearest(Rect2 rect, Vector2 point) => point.Clamp(rect.Position, rect.End);

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        float beat = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / ToolButton.BeckonSeconds);
        var dir = (to - from).Normalized();
        var tip = to - dir * 4 * (1 - beat); // (nudging in as the rings swell)
        float head = UiStyle.Px(9);
        var side = new Vector2(-dir.Y, dir.X) * head * 0.55f;
        var back = tip - dir * head;
        var head3 = new[] { tip, back + side, back - side };
        // The soft dark edge first, so it shows over a light window as well as a dark one.
        DrawLine(from, back, UiStyle.BeckonShade, 4, true);
        DrawColoredPolygon(head3.Select(p => p + (p - (tip + back) / 2).Normalized() * 1.5f).ToArray(), UiStyle.BeckonShade);
        DrawLine(from, back + dir, ToolButton.BeckonGold, 2, true);
        DrawColoredPolygon(head3, ToolButton.BeckonGold);
    }
}

// A checklist item's tick (Dec 1): a faint ring while it's open, a filled accent disc with a dark tick once done.
public partial class ChecklistTick : Control
{
    readonly bool done;

    public ChecklistTick(bool done)
    {
        this.done = done;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(UiStyle.Px(14), UiStyle.Px(14));
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        if (!done)
        {
            DrawArc(c, 5.5f, 0, Mathf.Tau, 24, UiStyle.TextFaint, 1.5f, true);
            return;
        }
        DrawCircle(c, 6.5f, UiStyle.Accent, true, -1, true);
        DrawPolyline([c + new Vector2(-3.2f, 0.2f), c + new Vector2(-1, 2.6f), c + new Vector2(3.4f, -2.4f)], UiStyle.OnFill, 1.6f, true);
    }
}

// Next steps' minimize chevron (Dec 1): pointing up while the list shows (minimize), down while it's minimized
// (open), in TextDim, Text under the pointer.
public partial class ChecklistChevron : Control
{
    public event Action? Pressed;
    bool collapsed, hover;

    public bool Collapsed
    {
        get => collapsed;
        set
        {
            if (value == collapsed) return;
            collapsed = value;
            TooltipText = collapsed ? "Show the list" : "Minimize";
            QueueRedraw();
        }
    }

    public ChecklistChevron()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        CustomMinimumSize = new Vector2(UiStyle.Px(16), UiStyle.Px(16));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        TooltipText = "Minimize";
        MouseEntered += () => { hover = true; QueueRedraw(); };
        MouseExited += () => { hover = false; QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        Pressed?.Invoke();
        AcceptEvent();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        UiStyle.ScaleAround(this, c);
        float d = collapsed ? 1 : -1; // (down to open, up to minimize)
        DrawPolyline([c + new Vector2(-4, -2 * d), c + new Vector2(0, 2 * d), c + new Vector2(4, -2 * d)],
            hover ? UiStyle.Text : UiStyle.TextDim, 1.6f, true);
    }
}

// A burst of confetti (Dec 1, the tutorial's farewell): bits in the parts' hues and the accent fly up and out from a
// point, tumble down and fade over a few seconds, then it goes.
public partial class Confetti : Control
{
    const float Seconds = 3;
    readonly Vector2 from;
    readonly (Vector2 At, Vector2 Speed, float Turn, float Spin, Color Colour)[] bits;
    float age;

    public Confetti(Vector2 from)
    {
        this.from = from;
        MouseFilter = MouseFilterEnum.Ignore;
        var rng = new Random();
        Color[] colours = [UiStyle.Accent, GardenView.Rgb(NodeSpecs.All[NodeKind.Stem].Rgb), GardenView.Rgb(NodeSpecs.All[NodeKind.Grove].Rgb),
            GardenView.Rgb(NodeSpecs.All[NodeKind.Lab].Rgb), GardenView.Rgb(NodeSpecs.All[NodeKind.Generator].Rgb)];
        bits = new (Vector2, Vector2, float, float, Color)[70];
        for (int i = 0; i < bits.Length; i++)
        {
            float angle = -Mathf.Pi / 2 + (float)(rng.NextDouble() - 0.5) * 2.2f;
            float speed = 220 + (float)rng.NextDouble() * 260;
            bits[i] = (from, Vector2.FromAngle(angle) * speed, (float)rng.NextDouble() * Mathf.Tau,
                (float)(rng.NextDouble() - 0.5) * 12, colours[i % colours.Length]);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        age += dt;
        if (age >= Seconds)
        {
            QueueFree();
            return;
        }
        for (int i = 0; i < bits.Length; i++)
        {
            var b = bits[i];
            b.Speed = b.Speed * (1 - 1.2f * dt) + new Vector2(0, 420) * dt; // (drag, then gravity)
            b.At += b.Speed * dt;
            b.Turn += b.Spin * dt;
            bits[i] = b;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float alpha = Mathf.Clamp((Seconds - age) / 1f, 0, 1);
        foreach (var b in bits)
        {
            var half = new Vector2(4, 2) * UiStyle.Scale;
            var (sin, cos) = MathF.SinCos(b.Turn);
            Vector2 R(Vector2 v) => b.At + new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
            DrawColoredPolygon([R(-half), R(new(half.X, -half.Y)), R(half), R(new(-half.X, half.Y))], b.Colour with { A = alpha });
        }
    }
}

using Godot;

namespace SpaceGarden;

// Every token of the UI's look in one place (docs/ui-style.md, section 2): colours, type, spacing, radii and motion,
// and the few boxes everything is built from (Panel, Pill, Raised, Chip). Views take their look from here and keep no
// colour, font size or radius of their own. The plant's and the shaping tools' art keep theirs (GardenView,
// ShapingLook, Textures).
public static class UiStyle
{
    // ==== COLOUR (2.3) ==== \\

    // Surfaces and lines.
    public static readonly Color Surface = new(0x141A22F0); // #141A22 @ 0.94: every panel, pill, disc, chip and window
    public static readonly Color SurfaceOpaque = new(0x141A22FF); // native popups (Settings menu, tooltips)
    public static readonly Color SurfaceRaised = new(0x1D2530FF); // an object of its own inside a panel
    public static readonly Color SurfaceSunken = new(0x0E1218FF); // tracks: progress bars, count discs
    public static readonly Color Edge = new(0x3B4452FF); // the 1 px outline of everything floating
    public static readonly Color EdgeSoft = new(1, 1, 1, 0.08f); // dividers, raised objects' borders
    public static readonly Color ShadowColour = new(0, 0, 0, 0.35f);
    public const int ShadowSize = 6;
    public static readonly Vector2 ShadowOffset = new(0, 2);
    public static readonly Color DiscShadow = new(0, 0, 0, 0.30f); // a filled circle at radius + DiscShadowGrow
    public const float DiscShadowGrow = 1.5f;
    public static readonly Color HoverFill = new(1, 1, 1, 0.08f);
    public static readonly Color PressFill = new(1, 1, 1, 0.14f);
    public static readonly Color BuildBackdrop = new(0x171A1FFF);

    // Text: opaque, so it never picks up the wallpaper.
    public static readonly Color Text = new(0xE8ECF2FF);
    public static readonly Color TextDim = new(0xA3ACB9FF);
    public static readonly Color TextFaint = new(0x8791A0FF); // over 5:1 on the panel (Nov 13; was #6C7684)
    public static readonly Color OnFill = new(0x10151CFF); // text on a filled button

    // Meaning.
    public static readonly Color Accent = new(0xEDE58AFF); // the garden's own chrome: titles, lit tools, the tutorial
    public static readonly Color Gene = new(0xD1BDFFFF); // genes
    public static readonly Color Tool = new(0xBDD6FAFF); // shaping tools in text (mirrors ShapingLook.Tint)
    public static readonly Color Danger = new(0xFF6B5EFF); // low numbers, armed confirms
    public static readonly Color Warn = new(0xFFA552FF); // a share running low, before Danger (the Mote paths card)
    // A count below its cap (green however many are free), and "can afford" on the Garden card's Next row.
    public static readonly Color Room = new(0x7EE28AFF);
    // The empty part of a progress pill or bar: a faint white over whatever is behind (never a black hole).
    public static readonly Color Track = new(1, 1, 1, 0.07f);
    // A Power value fades from white at full to all Danger at this share of its max (the Oct 29 value, back Dec 1).
    public const float LowFraction = 0.5f;
    // The Expansions Core track's hue (its "kind"), light grey; its ink is KindInk(CoreTrack).
    public static readonly Color CoreTrack = new(0xC7C7DEFF);

    // The soft dark edge under the tutorial's beckon rings.
    public static readonly Color BeckonShade = new(0, 0, 0, 0.3f);
    // The dark rim under a part glyph in rows and cards.
    public static readonly Color GlyphShade = new(0, 0, 0, 0.5f);
    // A control brightened under the pointer (the Undo prune pill).
    public static readonly Color HoverModulate = new(1.25f, 1.25f, 1.25f);

    // A kind's colour in the UI: its raw hue lifted 30% toward white. One per kind serves text, glyphs and fills.
    public static Color KindInk(Color hue) => hue.Lerp(Colors.White, 0.30f) with { A = hue.A };

    // A white kind's ink (the passive wildflowers, the Amplifier, the Resistor): too pale to tint a box or border with.
    public static bool IsWhite(Color ink) => ink.S < 0.12f && ink.V > 0.85f;

    public static Color KindInk(NodeKind kind) => KindInk(GardenView.Rgb(NodeSpecs.All[kind].Rgb));

    // The tutorial panel's brief brightening when a step changes (flash 0 to its length).
    public static Color Flash(float flash) => new(1 + flash * 0.4f, 1 + flash * 0.4f, 1 + flash * 0.2f);

    // ==== TEXT SIZE (2.1.1) ==== \\

    // The Text size setting: one factor on everything that makes the UI readable (the type, spacing, radii, icons,
    // control heights, fixed widths, the menu's marks), never on the plant. Every size below is written at 100% and
    // goes through Px, so at 100% nothing changes.
    public static readonly float[] Scales = [1f, 1.15f, 1.3f];
    public static float Scale { get; private set; } = 1;

    // A size at the text size, in whole pixels.
    public static int Px(float size) => Mathf.RoundToInt(size * Scale);

    // Sets the text size (one of Scales) and rebuilds the theme in place, so everything themed takes it at once; the
    // surfaces built by hand are restyled by their owners (Widget.SetTextScale). Whether it changed.
    public static bool SetScale(float scale)
    {
        if (!Scales.Any(s => Mathf.IsEqualApprox(s, scale)) || Mathf.IsEqualApprox(scale, Scale)) return false;
        Scale = scale;
        if (theme != null)
        {
            theme.Clear();
            Fill(theme);
        }
        ThemeTooltips(ThemeDB.GetDefaultTheme());
        ThemeDB.FallbackFontSize = SizeBody;
        return true;
    }

    // Draws what follows round c at the text size: an icon drawn in its 100% units, its strokes and all. (Nothing at
    // 100%.) ResetScale before drawing text, which is sized already.
    public static void ScaleAround(CanvasItem on, Vector2 c)
    {
        if (Scale != 1) on.DrawSetTransform(c * (1 - Scale), 0, new Vector2(Scale, Scale));
    }

    public static void ResetScale(CanvasItem on)
    {
        if (Scale != 1) on.DrawSetTransform(Vector2.Zero);
    }

    // ==== TYPE (2.1) ==== \\

    public static int SizeTitle => Px(16);
    public static int SizeBody => Px(13);
    public static int SizeSmall => Px(12);
    public static int SizeLabel => Px(11);

    static FontVariation? medium, semiBold;

    // Inter Medium and SemiBold with tabular figures (Godot's default font if the files are missing).
    public static FontVariation Medium => medium ??= Variation("res://fonts/Inter-Medium.ttf", 0);
    public static FontVariation SemiBold => semiBold ??= Variation("res://fonts/Inter-SemiBold.ttf", 0);
    static FontVariation? label;
    public static FontVariation LabelFont => label ??= Variation("res://fonts/Inter-SemiBold.ttf", 1); // +letter spacing

    static FontVariation Variation(string path, int glyphSpacing)
    {
        // (A font that won't load, as in a fresh checkout never imported, falls back to Godot's default: said once, loudly.)
        var loaded = ResourceLoader.Exists(path) ? GD.Load<Font>(path) : null;
        if (loaded == null)
            GD.PushError($"UiStyle: {path} did not load (not imported? run Godot with --import once); using the fallback font");
        var font = new FontVariation
        {
            BaseFont = loaded ?? ThemeDB.FallbackFont,
            OpentypeFeatures = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("tnum"), 1 } },
        };
        font.SetSpacing(TextServer.SpacingType.Glyph, glyphSpacing);
        return font;
    }

    static LabelSettings Settings(Font font, int size, int lineSpacing, Color colour) => new()
    {
        Font = font, FontSize = size, LineSpacing = Px(lineSpacing), FontColor = colour,
    };

    // Window titles, card headings, the away note's and the tutorial step's title.
    public static LabelSettings FontTitle(Color? colour = null) => Settings(SemiBold, SizeTitle, 3, colour ?? Accent);
    // Buttons, tabs, row names, values that need weight.
    public static LabelSettings FontBodyStrong(Color? colour = null) => Settings(SemiBold, SizeBody, 2, colour ?? Text);
    // Card rows, journal entries, descriptions.
    public static LabelSettings FontBody(Color? colour = null) => Settings(Medium, SizeBody, 2, colour ?? Text);
    // Times, dates, hints, row detail, header notes.
    public static LabelSettings FontSmall(Color? colour = null) => Settings(Medium, SizeSmall, 2, colour ?? TextDim);
    // Chip and small-button text.
    public static LabelSettings FontSmallStrong(Color? colour = null) => Settings(SemiBold, SizeSmall, 2, colour ?? TextDim);
    // Section labels and count badges: uppercase (set the Label's Uppercase), a little letter spacing.
    public static LabelSettings FontLabel(Color? colour = null) => Settings(LabelFont, SizeLabel, 0, colour ?? TextDim);

    // A section label: FontLabel, shown uppercase.
    public static Label SectionLabel(Label label, Color? colour = null)
    {
        label.LabelSettings = FontLabel(colour);
        label.Uppercase = true;
        return label;
    }

    // A button's (or any control's) font: Medium or SemiBold at a size.
    public static void ButtonFont(Control control, bool strong, int size)
    {
        control.AddThemeFontOverride("font", strong ? SemiBold : Medium);
        control.AddThemeFontSizeOverride("font_size", size);
    }

    // ==== SPACING AND RADII (2.2, 2.4) ==== \\

    public static int Hair => Px(2);
    public static int Space1 => Px(4);
    public static int Space2 => Px(8);
    public static int Space3 => Px(12);
    public static int Space4 => Px(16);
    public static int Space6 => Px(24);
    public static int RadiusPanel => Px(12);
    public static int RadiusInner => Px(8);
    public static int RadiusPopup => Px(6);
    public const int RadiusPill = 999; // half the height: a StyleBoxFlat scales radii down to fit its box

    // ==== MOTION (2.7) ==== \\

    public const float MotionFast = 0.12f; // anything appearing
    public const float MotionBase = 0.18f; // anything leaving; the build bar in and out
    public const float MotionSlow = 0.30f;
    public const float MotionMode = 0.5f; // Active <-> Ambient: the garden's opacity and size ease together (sine in-out)
    public const float MotionBreath = 2.4f; // every looping cue
    public const float MotionNoteFade = 1.5f; // notes fading away on their own

    // A fade of target's opacity to `to`: in (to > 0) over MotionFast easing out, out over MotionBase easing in (or
    // over seconds, if given). Opacity only: nothing slides or scales.
    public static Tween Fade(Node owner, GodotObject target, float to, float? seconds = null)
    {
        var tween = owner.CreateTween();
        bool appear = to > 0;
        tween.TweenProperty(target, "modulate:a", to, seconds ?? (appear ? MotionFast : MotionBase))
            .SetTrans(Tween.TransitionType.Cubic).SetEase(appear ? Tween.EaseType.Out : Tween.EaseType.In);
        return tween;
    }

    // 0 to 1 and back over MotionBreath: the one rhythm every looping cue shares.
    public static float Breath() => 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000 * Mathf.Tau / MotionBreath);

    // ==== NUMBERS (2.8) ==== \\

    // Thousands separators from 1,000; one decimal and a letter from a million ("1.2M").
    public static string Num(double value)
    {
        double size = Math.Abs(value);
        if (size >= 1e9) return $"{value / 1e9:0.0}B";
        if (size >= 1e6) return $"{value / 1e6:0.0}M";
        return $"{Math.Floor(value):#,0}";
    }

    // Compact, for numbers inside buttons and pills: as Num under 100,000, then "465K" (no decimal) and "1.2M".
    public static string NumShort(double value)
    {
        double size = Math.Abs(value);
        if (size >= 1e6 || size < 1e5) return Num(value);
        return $"{Math.Floor(value / 1e3):0}K";
    }

    // "a / b".
    public static string Num(double a, double b) => $"{Num(a)} / {Num(b)}";

    // A rate: no decimal at 10 or more, one under ("91", "0.2"); the unit is the caller's ("/s", "/min").
    public static string Rate(double rate) => Math.Abs(rate) >= 10 ? Num(Math.Round(rate)) : $"{rate:0.0}";

    // ==== BOXES (3.1, 3.4) ==== \\

    // (Margins at 100%: they go through Px here.)
    static StyleBoxFlat Box(Color fill, Color border, int radius, int marginX, int marginY)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, AntiAliasing = true };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(radius);
        box.ContentMarginLeft = box.ContentMarginRight = Px(marginX);
        box.ContentMarginTop = box.ContentMarginBottom = Px(marginY);
        return box;
    }

    // Anything floating on the desktop: windows, cards, notes.
    public static StyleBoxFlat Panel()
    {
        var box = Box(Surface, Edge, RadiusPanel, 12, 10);
        box.ShadowColor = ShadowColour;
        box.ShadowSize = Px(ShadowSize);
        box.ShadowOffset = ShadowOffset;
        return box;
    }

    // The toolbar, the build bar, small floating pills.
    public static StyleBoxFlat Pill()
    {
        var box = Panel();
        box.SetCornerRadiusAll(RadiusPill);
        box.ContentMarginLeft = box.ContentMarginRight = Px(4);
        box.ContentMarginTop = box.ContentMarginBottom = Px(2);
        return box;
    }

    // An object of its own inside a panel, tinted toward a kind's ink if given.
    public static StyleBoxFlat Raised(Color? ink = null) =>
        Box(ink is { } i ? SurfaceRaised.Lerp(i, 0.06f) : SurfaceRaised, ink is { } j ? j with { A = 0.35f } : EdgeSoft,
            RadiusInner, 10, 10);

    // A label outside a panel: 22 high round its 12 px text (3.4).
    public static StyleBoxFlat Chip()
    {
        var box = Box(Surface, Edge, RadiusPill, 8, 3);
        box.ShadowColor = DiscShadow;
        box.ShadowSize = Px(2);
        return box;
    }

    // A chip in the Armed look (2.3, States): a confirm waiting for its second tap. Over the wallpaper, so the Danger
    // tint goes on the surface rather than on nothing.
    public static StyleBoxFlat ArmedChip()
    {
        var box = Chip();
        box.BgColor = Surface.Lerp(Danger, ArmedTint) with { A = Surface.A };
        box.BorderColor = Danger;
        return box;
    }

    public const float ArmedTint = 0.16f; // the Armed fill: Danger at this share
    public static int ChipGap => Px(6); // between a chip and what it labels (the prune confirm, the core menu's slot name)

    // A round disc's ground (the core menu's and evolution menu's slots): its shadow, the surface and its edge.
    public static void DrawDisc(CanvasItem on, Vector2 c, float radius, Color? edge = null, float edgeWidth = 1)
    {
        on.DrawCircle(c, radius + DiscShadowGrow, DiscShadow);
        on.DrawCircle(c, radius, Surface);
        on.DrawArc(c, radius, 0, Mathf.Tau, 40, edge ?? Edge, edgeWidth, true);
    }

    // A count on its small sunken disc (3.13): a tool's count on the build bar. In the SemiBold at the label's size,
    // without the label's letter spacing (figures, set tight to fit the disc); a count too wide for the disc makes it
    // a pill.
    public static float CountDisc => Px(7);

    public static void DrawCount(CanvasItem on, Vector2 c, float radius, string text, Color ink, float discAlpha = 1, float alpha = 1)
    {
        var font = SemiBold;
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, SizeLabel).X;
        float half = Mathf.Max(0, Mathf.Ceil((width + 2 - radius * 2) / 2));
        var ground = SurfaceSunken with { A = discAlpha * alpha };
        if (half > 0)
        {
            var pill = new StyleBoxFlat { BgColor = ground, AntiAliasing = true };
            pill.SetCornerRadiusAll(RadiusPill);
            on.DrawStyleBox(pill, new Rect2(c - new Vector2(radius + half, radius), new Vector2(radius + half, radius) * 2));
        }
        else on.DrawCircle(c, radius, ground, true, -1, true);
        // (Figures have no descenders: centred on their own height, not the line's.)
        var origin = c + new Vector2(-width / 2, (font.GetAscent(SizeLabel) - font.GetDescent(SizeLabel)) / 2);
        on.DrawString(font, origin, text, HorizontalAlignment.Left, -1, SizeLabel, ink with { A = ink.A * alpha });
    }

    // A part's links in build mode (3.13): the count on a soft SurfaceSunken patch rather than a solid disc, so the
    // part shows round it. Free and part-used counts on a larger, firmer patch; full ones (finished) on a smaller,
    // fainter one, so the part's outline stays visible and finished parts recede. A wide count stretches the patch.
    public static float LinksPatch => Px(11);
    public static float LinksPatchFull => Px(9);
    public const float LinksPatchAlpha = 0.75f, LinksPatchFullAlpha = 0.5f;

    static ImageTexture? softPatch;

    // A 64 px round patch in SurfaceSunken: full out to half its radius, then a smoothstep to nothing at the edge.
    static ImageTexture SoftPatch()
    {
        if (softPatch != null) return softPatch;
        const int size = 64;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).Length() / (size / 2f);
                float t = Mathf.Clamp((r - 0.5f) / 0.5f, 0, 1);
                image.SetPixel(x, y, SurfaceSunken with { A = 1 - t * t * (3 - 2 * t) });
            }
        return softPatch = ImageTexture.CreateFromImage(image);
    }

    public static void DrawLinksBadge(CanvasItem on, Vector2 c, string text, Color ink, bool full, float alpha = 1)
    {
        var font = SemiBold;
        float radius = full ? LinksPatchFull : LinksPatch;
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, SizeLabel).X;
        float half = Mathf.Max(radius, width / 2 + Px(4));
        on.DrawTextureRect(SoftPatch(), new Rect2(c - new Vector2(half, radius), new Vector2(half, radius) * 2), false,
            Colors.White with { A = (full ? LinksPatchFullAlpha : LinksPatchAlpha) * alpha });
        var origin = c + new Vector2(-width / 2, (font.GetAscent(SizeLabel) - font.GetDescent(SizeLabel)) / 2);
        on.DrawString(font, origin, text, HorizontalAlignment.Left, -1, SizeLabel, ink with { A = ink.A * alpha });
    }

    // A vertical EdgeSoft divider in a pill's row (3.13): 20 high, 4 px either side.
    public static Control PillDivider()
    {
        var line = new ColorRect
        {
            Color = EdgeSoft, CustomMinimumSize = new Vector2(1, Px(20)), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        return Padded(line, Space1, 0, Space1, 0);
    }

    // The build bar (3.13): a Pill 40 high around its 32 px buttons.
    public static int BuildBarHeight => Px(40);

    public static StyleBoxFlat BuildBar()
    {
        var box = Pill();
        box.ContentMarginTop = box.ContentMarginBottom = (BuildBarHeight - Px(32)) / 2;
        return box;
    }

    // A note's small panel (3.12, the tool-gained note): Panel() with padding 12 / 6.
    public static StyleBoxFlat NotePanel()
    {
        var box = Panel();
        box.ContentMarginTop = box.ContentMarginBottom = Px(6);
        return box;
    }

    // ==== BUTTONS (3.6) ==== \\

    // The one button set. Progress is a Primary that can't be bought yet: see Progress() and DrawProgress().
    public enum ButtonKind { Primary, PrimarySmall, Quiet, ToggleOn, Armed, Neutral }

    public static int PrimaryHeight => Px(28);
    public static int PrimaryMinWidth => Px(96);
    public static int PrimarySmallHeight => Px(22);
    public static int QuietHeight => Px(24);
    public const float HoverLift = 0.12f, PressLift = 0.24f; // a filled button's fill, lerped this far to white

    static StyleBoxFlat ButtonBox(Color fill, Color border, int marginX)
    {
        var box = Box(fill, border, RadiusPill, marginX, 0);
        if (border.A == 0) box.SetBorderWidthAll(0);
        return box;
    }

    static void ButtonLook(Button button, bool body, int pad, StyleBox normal, StyleBox hover, StyleBox pressed, Color ink, Color inkHover)
    {
        button.Flat = false;
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        // Disabled (2.3, States): faint, with no ground.
        button.AddThemeStyleboxOverride("disabled", ButtonBox(Colors.Transparent, Edge, pad));
        button.AddThemeColorOverride("font_disabled_color", TextFaint);
        button.AddThemeColorOverride("font_color", ink);
        foreach (var state in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, inkHover);
        ButtonFont(button, true, body ? SizeBody : SizeSmall);
    }

    // Gives a button one of the set's looks (ink: a Primary's fill, the Accent if none). Its height is the kind's; a
    // Primary is at least PrimaryMinWidth wide.
    public static void Style(Button button, ButtonKind kind, Color? ink = null)
    {
        var none = Colors.Transparent;
        float width = button.CustomMinimumSize.X;
        switch (kind)
        {
            case ButtonKind.Primary or ButtonKind.PrimarySmall:
                bool small = kind == ButtonKind.PrimarySmall;
                var fill = ink ?? Accent;
                int pad = small ? 10 : 14;
                ButtonLook(button, !small, pad, ButtonBox(fill, none, pad), ButtonBox(fill.Lerp(Colors.White, HoverLift), none, pad),
                    ButtonBox(fill.Lerp(Colors.White, PressLift), none, pad), OnFill, OnFill);
                button.CustomMinimumSize = small ? new Vector2(width, PrimarySmallHeight)
                    : new Vector2(Mathf.Max(width, PrimaryMinWidth), PrimaryHeight);
                break;
            case ButtonKind.Quiet:
                ButtonLook(button, false, 10, ButtonBox(none, Edge, 10), ButtonBox(HoverFill, Edge, 10),
                    ButtonBox(PressFill, Edge, 10), TextDim, Text);
                button.CustomMinimumSize = new Vector2(width, QuietHeight);
                break;
            case ButtonKind.ToggleOn:
                var on = ButtonBox(Accent with { A = ArmedTint }, Accent with { A = 0.50f }, 10);
                ButtonLook(button, false, 10, on, on, on, Accent, Accent);
                button.CustomMinimumSize = new Vector2(width, QuietHeight);
                break;
            case ButtonKind.Neutral: // a question's answer (3.14): firmer than Quiet, without a colour of its own
                ButtonLook(button, false, 12, ButtonBox(HoverFill, Edge, 12), ButtonBox(PressFill, Edge, 12),
                    ButtonBox(PressFill.Lerp(Colors.White, 0.06f), Edge, 12), Text, Text);
                button.CustomMinimumSize = new Vector2(width, PrimaryHeight);
                break;
            case ButtonKind.Armed:
                var armed = ButtonBox(Danger with { A = ArmedTint }, Danger, 10);
                ButtonLook(button, false, 10, armed, armed, armed, Danger, Danger);
                button.CustomMinimumSize = new Vector2(width, QuietHeight);
                break;
        }
    }

    // A Primary that can't be bought yet shows as Progress: no box of its own (DrawProgress behind it draws the ground
    // and the fill), its words small and dim. Not short, it has its Primary words back.
    public static void Progress(Button button, bool isShort, bool small = false)
    {
        button.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
        button.AddThemeColorOverride("font_disabled_color", TextDim);
        ButtonFont(button, true, isShort || small ? SizeSmall : SizeBody);
    }

    public const float ProgressFill = 0.35f; // a Progress button's fill: the ink at this alpha

    // A pill-ended bar on `on`, filled from the left: the Track ground (edged, if asked) and the fill, never
    // narrower than the bar is high so its ends stay round.
    public static void DrawProgress(CanvasItem on, Rect2 rect, float progress, Color fill, bool edged)
    {
        var ground = new StyleBoxFlat { BgColor = Track, BorderColor = EdgeSoft, AntiAliasing = true };
        ground.SetCornerRadiusAll(RadiusPill);
        if (edged) ground.SetBorderWidthAll(1);
        on.DrawStyleBox(ground, rect);
        if (progress <= 0) return;
        var bar = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
        bar.SetCornerRadiusAll(RadiusPill);
        float width = Mathf.Lerp(rect.Size.Y, rect.Size.X, Mathf.Clamp(progress, 0, 1));
        on.DrawStyleBox(bar, new Rect2(rect.Position, new Vector2(width, rect.Size.Y)));
    }

    // A 1 px EdgeSoft divider across its container.
    public static ColorRect Divider() => new()
    {
        Color = EdgeSoft, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    // An empty gap in a column or a row.
    public static Control Gap(float size) => new() { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore };

    // A control inside margins (left, top, right, bottom), letting the pointer through.
    public static MarginContainer Padded(Control child, int left, int top, int right, int bottom)
    {
        var box = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("margin_left", left);
        box.AddThemeConstantOverride("margin_top", top);
        box.AddThemeConstantOverride("margin_right", right);
        box.AddThemeConstantOverride("margin_bottom", bottom);
        box.AddChild(child);
        return box;
    }

    // How far smaller text must drop to share a line's baseline with bigger text, both set from the same top.
    public static int BaselineDrop(Font big, int bigSize, Font small, int smallSize) =>
        Mathf.RoundToInt(big.GetAscent(bigSize) - small.GetAscent(smallSize));

    // Something affordable (3.8): a soft glow in its ink, breathing between these alphas, and a firmer border.
    public static int GlowSize => Px(8);
    public const float GlowLow = 0.10f, GlowHigh = 0.22f, BorderShort = 0.35f, BorderAffordable = 0.60f;

    // ==== THEME (3.11) ==== \\

    // The one Theme: Inter for anything nobody styled by hand, and the native popups (Settings menu, tooltips).
    static Theme? theme;
    // (Shared: the root has it, and each floating window too, since a CanvasLayer keeps the root's from its controls.)
    public static Theme Theme => theme ??= Fill(new Theme());

    static Theme Fill(Theme theme)
    {
        theme.DefaultFont = Medium;
        theme.DefaultFontSize = SizeBody;

        const string Menu = "PopupMenu";
        var panel = Box(SurfaceOpaque, Edge, RadiusPopup, 6, 6);
        theme.SetStylebox("panel", Menu, panel);
        var hover = new StyleBoxFlat { BgColor = HoverFill, AntiAliasing = true };
        hover.SetCornerRadiusAll(Px(4));
        theme.SetStylebox("hover", Menu, hover);
        theme.SetStylebox("separator", Menu, new StyleBoxLine { Color = EdgeSoft, Thickness = 1, GrowBegin = -Px(6), GrowEnd = -Px(6) });
        theme.SetStylebox("labeled_separator_left", Menu, new StyleBoxLine { Color = EdgeSoft, Thickness = 1 });
        theme.SetStylebox("labeled_separator_right", Menu, new StyleBoxLine { Color = EdgeSoft, Thickness = 1 });
        theme.SetFont("font", Menu, Medium);
        theme.SetFontSize("font_size", Menu, SizeBody);
        theme.SetFont("font_separator", Menu, SemiBold);
        theme.SetFontSize("font_separator_size", Menu, SizeLabel);
        theme.SetColor("font_separator_color", Menu, TextFaint);
        theme.SetColor("font_color", Menu, Text);
        theme.SetColor("font_hover_color", Menu, Text);
        theme.SetColor("font_disabled_color", Menu, TextFaint);
        theme.SetColor("font_accelerator_color", Menu, TextFaint);
        theme.SetConstant("v_separation", Menu, Px(6));
        theme.SetConstant("h_separation", Menu, Px(8));
        theme.SetConstant("item_start_padding", Menu, Px(10));
        theme.SetConstant("item_end_padding", Menu, Px(12));
        theme.SetIcon("radio_checked", Menu, Icon(RadioChecked));
        theme.SetIcon("radio_unchecked", Menu, Icon(RadioUnchecked));
        theme.SetIcon("checked", Menu, Icon(Checked));
        theme.SetIcon("unchecked", Menu, Icon(Unchecked));
        theme.SetIcon("submenu", Menu, Icon(Submenu));

        // Scrollbars (3.7): 4 px wide, a pale grabber, no track.
        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            // (The bar is as wide as its track's margins make it: the grabber's own don't count.)
            float half = ScrollWidth / 2f;
            StyleBoxEmpty Track() => new() { ContentMarginLeft = half, ContentMarginRight = half, ContentMarginTop = half, ContentMarginBottom = half };
            theme.SetStylebox("scroll", bar, Track());
            theme.SetStylebox("scroll_focus", bar, Track());
            theme.SetStylebox("grabber", bar, Grabber(ScrollGrab));
            theme.SetStylebox("grabber_highlight", bar, Grabber(ScrollGrabHover));
            theme.SetStylebox("grabber_pressed", bar, Grabber(ScrollGrabHover));
            foreach (var arrow in new[] { "increment", "increment_highlight", "increment_pressed", "decrement", "decrement_highlight", "decrement_pressed" })
                theme.SetIcon(arrow, bar, new ImageTexture());
        }

        ThemeTooltips(theme);
        return theme;
    }

    public static int ScrollWidth => Px(4);
    public static readonly Color ScrollGrab = new(1, 1, 1, 0.18f), ScrollGrabHover = new(1, 1, 1, 0.30f);

    static StyleBoxFlat Grabber(Color colour)
    {
        var box = new StyleBoxFlat { BgColor = colour, AntiAliasing = true };
        box.SetCornerRadiusAll(ScrollWidth / 2);
        box.ContentMarginLeft = box.ContentMarginRight = box.ContentMarginTop = box.ContentMarginBottom = ScrollWidth / 2f;
        return box;
    }

    // The tooltip's look, also laid on Godot's default theme: a tooltip is a popup of its own, which a control under a
    // CanvasLayer (every floating window, the toolbar) doesn't hand the root's theme to.
    public static void ThemeTooltips(Theme onto)
    {
        onto.SetStylebox("panel", "TooltipPanel", Box(SurfaceOpaque, Edge, RadiusPopup, 8, 5));
        onto.SetFont("font", "TooltipLabel", Medium);
        onto.SetFontSize("font_size", "TooltipLabel", SizeSmall);
        onto.SetColor("font_color", "TooltipLabel", Text);
        onto.SetColor("font_shadow_color", "TooltipLabel", Colors.Transparent);
    }

    public static float TooltipWidth => Px(260); // tooltip text wraps at this

    // A tooltip for a control that makes its own (ToolButton, a window's controls, the Hub's rows): its text wrapped at
    // TooltipWidth, or none at all for empty or blank text. (Godot asks a control that makes its own tooltip even when
    // it has no text, and shows whatever comes back: a core menu disc showed a small empty tooltip.)
    public static GodotObject Tooltip(string text) => string.IsNullOrWhiteSpace(text) ? null! : TooltipLabel(text);

    // The tooltip's label itself (also the Expansions (i) hint's).
    public static Label TooltipLabel(string text)
    {
        var label = new Label { Text = text, LabelSettings = Settings(Medium, SizeSmall, 2, Text) };
        float width = Medium.GetStringSize(text, HorizontalAlignment.Left, -1, SizeSmall).X;
        if (width > TooltipWidth)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(TooltipWidth, 0);
        }
        return label;
    }

    // The menu's 16 px marks (at the text size), drawn into images: each a coverage function in its 16 px units,
    // sampled 4 × 4 per pixel.
    const int IconSize = 16;
    const float Stroke = 1.6f;
    static readonly Vector2 Mid = new(IconSize / 2f, IconSize / 2f);

    static float Ring(Vector2 p, float r) => Mathf.Abs(p.DistanceTo(Mid) - r) - Stroke / 2;

    static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0, 1);
        return p.DistanceTo(a + ab * t) - Stroke / 2;
    }

    static (float, Color)[] RadioChecked(Vector2 p) => [(Ring(p, 6), TextDim), (p.DistanceTo(Mid) - 3, Accent)];
    static (float, Color)[] RadioUnchecked(Vector2 p) => [(Ring(p, 6), TextFaint)];

    static (float, Color)[] Checked(Vector2 p) =>
        [(Mathf.Min(Segment(p, new(3.5f, 8.5f), new(6.5f, 11.5f)), Segment(p, new(6.5f, 11.5f), new(12.5f, 4.5f))), Accent)];

    static (float, Color)[] Unchecked(Vector2 p)
    {
        // A rounded square of 11 px, radius 2, as a 1.6 px stroke.
        var q = (p - Mid).Abs() - new Vector2(5.5f - 2, 5.5f - 2);
        float box = q.Max(Vector2.Zero).Length() + Mathf.Min(Mathf.Max(q.X, q.Y), 0) - 2;
        return [(Mathf.Abs(box) - Stroke / 2, TextFaint)];
    }

    static (float, Color)[] Submenu(Vector2 p) =>
        [(Mathf.Min(Segment(p, new(6.5f, 4.5f), new(10, 8)), Segment(p, new(10, 8), new(6.5f, 11.5f))), TextDim)];

    static ImageTexture Icon(Func<Vector2, (float Distance, Color Colour)[]> shape)
    {
        int side = Px(IconSize);
        float unit = IconSize / (float)side; // (16 px units a pixel)
        var image = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                var pixel = new Color(0, 0, 0, 0);
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        var at = new Vector2(x + (sx + 0.5f) / 4, y + (sy + 0.5f) / 4) * unit;
                        foreach (var (distance, colour) in shape(at))
                            if (distance <= 0) pixel = Blend(pixel, colour, 1 / 16f);
                    }
                image.SetPixel(x, y, pixel);
            }
        return ImageTexture.CreateFromImage(image);
    }

    // Adds a sixteenth of a colour's coverage to a pixel (premultiplied, then back).
    static Color Blend(Color pixel, Color colour, float share)
    {
        float a = pixel.A + share;
        if (a > 1) a = 1;
        var rgb = new Vector3(pixel.R, pixel.G, pixel.B) * pixel.A + new Vector3(colour.R, colour.G, colour.B) * share;
        rgb /= Mathf.Max(a, 1e-4f);
        return new Color(Mathf.Min(rgb.X, 1), Mathf.Min(rgb.Y, 1), Mathf.Min(rgb.Z, 1), a);
    }
}

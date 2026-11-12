# Current UI style: inventory

What the UI uses today (master `8c8e996`, tag `playtest-3`), read from `godot/game/scripts` and the screenshots in
`shots/`. Facts only; the last section lists inconsistencies without judging them. There is no Godot `Theme`
resource: every style is built in code, mostly per file.

## Type
- **Font:** one face everywhere, Godot's built-in default (`ThemeDB.FallbackFont`, Open Sans SemiBold). No font
  files in the project. Bold appears only in the tutorial (BBCode `[b]`, synthesised).
- **Sizes in use (px):** 9, 10, 11, 12, 13, 14, 15, 16, 17. Each is set inline (`LabelSettings.FontSize` or a
  `font_size` override); there are no named sizes.

| Size | Where |
|---|---|
| 17 | Floating window titles: Almanac, Expansions (Research), Hub (`FloatingWindow.cs`) |
| 16 | Card heading: part name or "Garden" (`Card.cs`) |
| 15 | Away note title (`Main.cs`); window header ✕, – and □ glyphs |
| 14 | Almanac day headings, Codex/Evolution card names; window header note (gene balance, Hub points); shaping tool gained note (`Main.cs`, with a 5 px outline) |
| 13 | Card body lines; core menu slot label (4 px black outline); away note lines; Almanac tabs, journal entries; Hub row names; Research Buy; tutorial Continue |
| 12 | Card quirk and buff time; Almanac journal times; Research hint and labels; prune question pill; tutorial heading "Getting started"; window header note |
| 11 | Research/Hub small Buy fills; Hub pool line; confirm buttons (Reset levels, delete); build bar switches (Power, Mote paths); Almanac card dates |
| 10 | Toolbar "3/3 links used"; Hub row detail, section labels ("Parts", "Wildflowers") |
| 9 | Build bar count badges (drawn with `DrawString`) |

## Colour
Kind hues come from the game data (`src/Core/NodeSpecs.cs`, `Rgb`) and are reused as UI accents; the rest are
inline `Color` literals, often redefined per file.

| Colour | Value | Used for | Defined |
|---|---|---|---|
| Panel ground | `0.07, 0.09, 0.13` @ 0.88 (≈ `#12171F`) | Toolbar, cards, windows, away note, tutorial, prune pill | `Toolbar.PillStyle()` |
| Disc ground | same RGB @ 0.92 | Core menu discs, evolution menu discs | `ToolButton.DiscFill`, `EvolutionMenu.DiscFill` (two copies) |
| Inner card ground | `0.06, 0.07, 0.09` opaque, tinted 2–7% toward the hue | Research track cards, Hub rows | `ResearchPanel.Back`, `HubPanel.Back` (two copies) |
| Build backdrop | `#171A1F` | Opaque disc round the plant in Build mode | `GardenView.Backdrop` |
| Panel border | white @ 0.14, 1 px | Every pill/panel | `PillStyle()` |
| Shadow | black @ 0.25, size 4 | Every pill/panel; discs fake it with a circle at radius+1 | `PillStyle()`, `ToolButton._Draw` |
| Ink | white @ 0.9 | Body text, icons | `Card.Ink`, `FloatingWindow.Ink` (copies) |
| Dim | white @ 0.5 (0.6 for quirk lines, 0.55 calm buttons, 0.25 disabled icons) | Secondary text, ✕, disabled | several files |
| Title tint | core `#E5E570` lightened 35% | Window titles, Almanac day headings, tab underline, away note title | `FloatingWindow.Tint`, `Main.cs` |
| Card heading | the part's kind hue (core `#E5E570` for Garden) | Card headings | `Card.cs` |
| Active / lit | `1, 0.9, 0.45` | Lit toolbar and core menu icons (Info, Build, Almanac, Research open) | `ToolButton._Draw` |
| High / Low | `1, 0.88, 0.35` / `1, 0.38, 0.33` | Card numbers over full / low (e.g. "Gen: 91/s" red); Build links badge some / full | `Card.cs`, `GardenView.LinksSome/LinksFull` (copies) |
| Gene purple (ink) | `0.82, 0.74, 1` | Gene balance, costs, journal purchases, core ripple, core alert ring | `Almanac`, `ResearchPanel`, `GardenView` (three copies); `Card.GeneInk` is a different purple `0.62, 0.45, 1` |
| Discovery gold | `1, 0.93, 0.68` | Journal wild flower discoveries, highlighted away-note lines | `Almanac.DiscoveryInk` |
| Beckon gold | `1, 0.85, 0.35` | Tutorial ring, tutorial border (@0.45), heading, Continue fill | `ToolButton.BeckonGold` |
| Tool blue | `0.74, 0.84, 0.98` | Shaping tools' look, journal tool entries | `ShapingLook.Tint` |
| Evolution green | seedling `#B4F08C` lightened 30% | Journal evolutions, choice-menu names | `Almanac.EvolutionInk` |
| Hub teal | `#2ED89A` (ink lightened 30%) | Hub panel accents, "1 pt" fills, Hub alert ring | `HubPanel.Hue` (defined twice in the file) |
| Research Core card | `0.78, 0.78, 0.87` | Core track card hue | `ResearchPanel.CoreGrey` |
| Alarm | `1, 0.45, 0.4` | Confirm-armed buttons, bin hover | `ConfirmButton.Alarm` |
| Kind hues | stem `#07E000`, generator `#E5E570`, lab `#9370E0`, grove `#E07000`, Hub `#2ED89A`, seedling `#B4F08C` | Bud buttons, track cards, Hub rows, card headings | `NodeSpecs` |

## Shape: radii, padding, lines
- **Corner radii (px):** 16 (toolbar pill, prune pill, `PillStyle` default), 12 (Research track cards and their Buy
  fill), 11 (Hub "1 pt" fill), 10 (cards, info panel, windows, away note, tutorial, evolution card, Reset levels),
  8 (Hub rows, Research hint, tutorial Continue), 6 (Almanac Codex and Evolution cards), 5 (Almanac tab tops),
  full (Buy pill = height/2).
- **Padding (content margins, L/R × T/B):** pill 4 × 2; card 12 × 6/8; window 12 × 4/2; Research card 12 × 10/12;
  Hub row 6 × 3; Almanac entry card 8 × 6; Almanac tab 10 × 3/4; tutorial 12 × 6/9; evolution card 10 × 5/7;
  hint 10 × 6/7; outlined button 10 × 2/3.
- **Gaps:** window column 4; window header 10; card column 0; Research cards 10 apart; card heading row 6.
- **Lines:** borders are 1 px everywhere; selected tab is a 2 px bottom border; dividers are 1 px `ColorRect`s at
  white 0.12 (tutorial, card sections) or hue @ 0.18 (Research cards).
- **Fixed sizes:** toolbar button 30 × 30; core menu disc radius 16 (34 px slot); Research card width 148; Almanac
  opens 420 × 520 (min 300 × 240); away note wraps at 400; tutorial text 260 wide.

## Icons
- All drawn in code with `DrawLine`/`DrawArc`/`DrawPolyline` (no image files), antialiased, ink stroke 1.8 px at
  ~30 px buttons (`ToolButton._Draw`): info (i), book, flask, Build (pot glyph), moon (Ambient), download arrow
  (Minimise), gear, scissors (Prune), chevrons (Hub upgrades), four arrows (move), check (Done), bin.
- Bud buttons and Research/Hub glyphs reuse the parts' own shapes in their hues (filled textures from `Textures`).
- Window controls are text glyphs (`✕`, `–`, `□`) in the default font.
- Research glyphs (52 × 46) are outline drawings with a soft glow; Hub rows use filled part shapes and "?" in a
  circle for undiscovered kinds.

## Motion
| What | Timing | Where |
|---|---|---|
| Card, toolbar, core menu, evolution menu, windows fade in | 0.15 s, alpha only | each class's `fade` tween |
| … fade out | 0.2 s (toolbar, card, windows), 0.15 s (core and evolution menus) | same |
| Build bar fade | 0.2 s | `Toolbar.cs:514` |
| Display-mode fade (Active ↔ Ambient) | 0.3 s | `Widget.FadeSeconds` |
| Selection ring | eases in at 6/s, from radius +6 to +4 | `GardenView.highlightRing` |
| Alert ring (closes inward) | 2.4 s, then 1.2 s gap | `GardenView.InwardSeconds`, `AlertGapSeconds` |
| Upgrade ripple off the core | 2.4 s, rings 0.4 s apart | `RippleSeconds`, `RippleGap` |
| Part pop ring | 0.8 s | `PopSeconds` |
| Bloom burst | 2.4 s | `BloomSeconds` |
| Grow-in of a new part | 1.5 s | `GrowInSeconds` |
| Forming bud outline pulse | 1.2 s | `ToolButton.FormingPulseSeconds` |
| Tutorial beckon ring | 1.4 s breath | `ToolButton.BeckonSeconds` |
| Research affordable card glow | 2.4 s swell | `ResearchPanel.GlowSeconds` |
| Away note | shows 15 s, fades 1.5 s | `Main.AwayNoteShowSeconds` |
| Tool-gained note | shows 6 s, fades 1.5 s | `Main.cs:495` |
| Confirm buttons | armed 3 s | `ConfirmButton.ConfirmSeconds` |
| Text refresh | card 0.5 s, Research/Hub 0.25 s, Almanac 1 s | `RefreshSeconds` per class |

Nothing slides or scales; every UI transition is an opacity fade.

## Window and panel chrome
- **Floating windows** (`FloatingWindow.cs`: Almanac, Expansions, Hub): the pill ground at radius 10, a header row
  (17 px tinted title, 12–14 px dim note, flat dim glyph buttons), draggable header, no title bar divider. The
  Almanac adds tabs with a 2 px underline and a corner resize grip; Expansions adds – / □.
- **Card** (`Card.cs`): the same ground, radius 10; heading in the kind's hue, then "Label: value" rows. With Info on,
  the garden's and the part's card share one panel, split by a 1 px line.
- **Toolbar** (`Toolbar.cs`): radius 16 pill, 30 px icon buttons, no gaps; hover is a white @ 0.13 circle.
- **Core menu** (`CoreMenu.cs`): separate 32 px discs on a half ring under the core; the hovered slot's name floats
  as outlined text, no panel.
- **Evolution menu** (`EvolutionMenu.cs`): three discs on a half ring, plus a card (radius 10) for the hovered one.
- **Settings** is a native Godot `PopupMenu` in its own OS window (`embed_subwindows=false`), unstyled default theme.
- **Tooltips** (bud buttons, ⓘ off the Research hint, Hub milestones) are Godot's default tooltip, unstyled.

## Inconsistencies noticed
1. The same panel ground, gene purple, Ink/Dim, Back and Hub hue are each redefined in two to four files; one
   "GeneInk" (`Card.cs`) is a different purple from the others.
2. Nine font sizes (9–17 px) with no scale; card heading 16, window title 17, away note title 15.
3. Eight corner radii (5, 6, 8, 10, 11, 12, 16, pill) across similar elements.
4. The toolbar is a radius-16 pill; cards and windows share its fill but use radius 10; the core menu and evolution
   menu use separate discs instead of a pill.
5. Window controls are font glyphs (✕ – □) while every other icon is drawn line art.
6. Settings menu and tooltips use Godot's default theme; everything else is custom.
7. Naming in the UI: "Expansions" (panel, core menu label, garden card) vs "Research" (code, DESIGN.md, README);
   "Wildflowers" (garden card, Hub, Research) vs "Wild flower" (Almanac journal); "Mote paths" and "Smart Motes" vs
   "blobs" (docs); "3/3 links used" vs "Links: 3 / 3" on the card.
8. Number formatting: "1,200 genes" and "1,000" with separators vs "Power: 10533 / 11150" without; "Gen: 25/s" vs
   "(0.0/s)" with a decimal; "/" spaced in "130 / 150" but not in "3/3 links used".
9. Text with a black outline (core menu label, tool-gained note) vs plain text on a panel elsewhere.
10. Buy controls: Research uses a filled pill in the track hue with dark text, Hub uses a small teal pill with light
    text, the tutorial's Continue is a gold radius-8 button, Reset levels is an outlined radius-10 button.
11. Section labels: Research card names are small caps-style uppercase ("STEMS"); Hub section labels are sentence
    case ("Parts", "Wildflowers").
12. Toolbar buttons are 30 px squares in a pill; core menu discs are 34 px circles (radius 16); evolution discs are 38 px (radius 18,
    `EvolutionButton.Radius`).

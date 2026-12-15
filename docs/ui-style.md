# Space Garden UI style

The visual spec for the UI pass (Nov 12, from master `8c8e996`). Inputs: `docs/ui-pass/fable-brief.md`,
`docs/ui-pass/current-style.md` and the screenshots in `docs/ui-pass/shots/`. It covers the UI only: the plant and
node art and the game rules are untouched, and anything in them that hurts the UI is listed under
[Flags](#5-flags-art-and-rules) instead of being designed around.

Sections: 1 the direction in brief, 2 tokens and rules, 3 components, 4 audit, 5 flags, 6 ranked changes in four
batches.

Not verified: this spec was written from screenshots and the inventory, without running the game. Hover states,
tooltips, the Settings menu and the Undo prune pill were not captured, so their "before" is taken from the
inventory. Three places need a check when implemented and say so where they appear (transparent corners on native
popups, the Hub's milestone pips, how `Card.cs` builds joined lines).

## 1. The direction in brief

**Slate instrument.** The garden is the colourful thing on screen; the UI is a quiet dark instrument beside it.

1. **One slate surface with an opaque edge.** Every panel is the same near-opaque blue-black with a solid slate
   outline and a soft shadow. The outline is an opaque colour, not translucent white, so a panel looks the same on a
   white photo, a mid-grey and a black desktop. Today's translucent white border turns into a pale halo on mid-tones
   and nearly vanishes on dark.
2. **Colour means something.** Text is white-ish in three levels. Pollen yellow (`Accent`) marks the garden's own
   chrome: titles, the selected tab, lit tools, the main button. A kind's hue appears only where the thing is that
   kind (a heading, a glyph, a Buy button), always in a lightened "ink" version, never the raw neon. Purple is genes,
   teal is Hub points, coral is "low" or "about to destroy".
3. **Four text sizes, two weights.** Inter Medium and SemiBold at 16, 13, 12 and 11 px replace nine sizes of one
   weight (12 and 11 since batch 5; they were 11 and 10). Numbers use tabular figures so ticking values don't jitter.
4. **Three radii.** 12 for anything that floats on the desktop, 8 for anything inside a panel, full pill for tools,
   buttons and chips.
5. **No text floats bare.** Any label outside a panel sits in a chip. Outlined text over the wallpaper goes away.
6. **Motion stays almost still.** Fades only, slightly quicker, with one shared slow "breath" for the few things that
   wait on the player.

## 2. Tokens and rules

All tokens live in one new file, `godot/game/scripts/UiStyle.cs` (a static class). Names below are the constant
names. No view file keeps its own `Color` literal, font size or radius after Batch 1.

### 2.1 Type

**Font: Inter** (SIL Open Font License), two static files added under `godot/game/fonts/`: `Inter-Medium.ttf` (500)
and `Inter-SemiBold.ttf` (600), plus `OFL.txt`. Source: the official Inter release (`github.com/rsms/inter`,
`extras/ttf/`). Why Inter: it is drawn for 10–13 px screen text, has tabular figures, and its Medium weight holds up
as light text on a dark panel where a Regular weight thins out.

Import settings for both files (`.import`): antialiasing **Grayscale** (never LCD: subpixel colour fringes show on a
transparent window), hinting **Light**, subpixel positioning **Auto**, MSDF off, mipmaps off. Wrap each in a
`FontVariation` with OpenType feature `tnum = 1` (tabular figures) and use the variations everywhere.

| Token | Size / weight | Extra line spacing | Colour by default | Used for |
|---|---|---|---|---|
| `FontTitle` | 16 / SemiBold | 3 | `Accent` or kind ink | Window titles, card headings, away-note title, tutorial step title, Expansions offer line ("+1 stem") |
| `FontBodyStrong` | 13 / SemiBold | 2 | `Text` | Buttons, tabs, row names, Codex and Evolution card names, values that need weight |
| `FontBody` | 13 / Medium | 2 | `Text` | Card rows, journal entries, away-note lines, descriptions, tutorial body |
| `FontSmall` | 12 / Medium | 2 | `TextDim` | Times, dates, hints, row detail, header notes, chips, tooltips, small buttons (SemiBold variant `FontSmallStrong` for chip and small-button text) |
| `FontLabel` | 11 / SemiBold, UPPERCASE, +0.6 px letter spacing | 0 | `TextDim` | Section labels (PARTS, WILDFLOWERS, STEMS, DAY 4), count badges |

Rules:
- 12 (`FontSmall`) is the floor for running text, matching Windows' own small text; 11 is for uppercase labels and
  count badges only (batch 5, Jeremy, Nov 13: 11 and 10 were too small to read).
- After any size change, check every chip, pill, badge and small button for clipped or touching text, and grow the
  box by 2 px in height where needed (chips went 20 → 22 with batch 5).
- Old size to new (the batch 1 mapping, before batch 5 raised small text by one step): 17, 16, 15 → 16. 14 → 13 SemiBold (headings) or 11 (header notes). 13 → 13. 12 → 11. 11 → 11.
  10 → 11, or 10 uppercase if it is a section label. 9 → 10.
- No synthesised bold: the tutorial's `[b]` becomes the SemiBold file.
- Sentence case everywhere except `FontLabel`. No full stops on labels, buttons or single-line notes.
- No text outlines or text shadows anywhere.

#### 2.1.1 Text size (a setting)
For players who find 12 px small: Settings has a **TEXT SIZE** group after SIZE, with 100% (default), 115% and 130%,
saved with the other settings (`SaveData.TextScale`). SIZE scales the garden; TEXT SIZE scales the UI and never the
plant.

- One factor, `UiStyle.Scale`, multiplies everything that makes the UI readable: the type tokens, spacing tokens,
  radii, content margins, shadows and glows, icon drawing areas and their strokes, button, chip, pill and bar heights,
  fixed widths (the card's least width, the Expansions cards, the Hub's rows, the tutorial's, the away note's and the
  tooltips' wrap widths, the New garden question, the Almanac's first and least size) and the Settings menu's marks.
  Every size is written at 100% and goes through `UiStyle.Px`, which rounds to whole pixels; at 100% nothing changes.
- Icons are drawn in their 100% units round their middle (`UiStyle.ScaleAround`), so their shapes and 1.6 px strokes
  grow together; text drawn inside one is drawn after `ResetScale`, at its own (already scaled) size.
- Not scaled: the plant and its parts, where the link badges sit (their text and patch grow), the selection, hover and
  alert rings, the beckon ring on a part, and Build mode's backdrop. Gaps measured from the plant (the toolbar's
  16 px above its part) and the 4 px kept from the screen's edges stay as they are.
- Sizes at each step: 16 / 13 / 12 / 11 → 18 / 15 / 14 / 13 at 115% → 21 / 17 / 16 / 14 at 130%.
- It applies at once: the theme is rebuilt in place, and the card, toolbar, core and evolution menus, build bar,
  windows (keeping where they are, the Almanac its page and its size for its text), tutorial, prune question, Undo
  pill and New garden question are built again. Notes already showing (the away note, tool-gained notes) keep their
  size until they fade; the next ones take the new one.

### 2.2 Spacing

A 4 px grid. `Space1` 4, `Space2` 8, `Space3` 12, `Space4` 16, `Space6` 24. `Hair` 2 is allowed only inside pills
and chips.

| Where | Value |
|---|---|
| Panel padding (cards, notes, tutorial, evolution card) | 12 left/right, 10 top/bottom |
| Window | header 36 high, 12 left, 6 right; body padding 12; gap between body blocks 8 |
| Inner card (Expansions track, Codex, Evolution) | 10 all round |
| Row (Hub rows) | 8 left/right, 6 top/bottom; 4 between rows |
| Chip | 8 left/right, 3 top/bottom (22 high) |
| Card rows | 18 line height, no extra gap; 8 between groups |
| Icon button | 32 × 32 hit area, 20 × 20 drawing area |
| Toolbar pill | 4 left/right, 2 top/bottom, no gap between buttons (36 high) |
| Gap between a part's toolbar or card and the part | unchanged |

### 2.3 Colour

Hex with alpha as `#RRGGBB @ a`. Opaque unless an alpha is given.

**Surfaces and lines**

| Token | Value | Use |
|---|---|---|
| `Surface` | `#141A22` @ 0.94 | Every panel, pill, disc, chip and window. One value; the 0.88 and 0.92 variants go |
| `SurfaceOpaque` | `#141A22` | Native popups (Settings menu, tooltips), where alpha can't be relied on |
| `SurfaceRaised` | `#1D2530` | Anything inside a panel that is its own object: track cards, Hub rows, Codex and Evolution cards, hints |
| `SurfaceSunken` | `#0E1218` | Count-badge discs, the soft patch under Build mode's link counts |
| `Track` | `#FFFFFF` @ 0.07 | The empty part of progress pills and bars ("N more", the Hub's bar), drawn over whatever is behind, so an empty track is never a black hole (batch 5) |
| `Edge` | `#3B4452` | 1 px outline of every floating panel, pill and disc |
| `EdgeSoft` | `#FFFFFF` @ 0.08 | Dividers and the 1 px border of raised objects inside a panel |
| `Shadow` | `#000000` @ 0.35, size 6, offset (0, 2) | Every floating panel and pill. Discs: one filled circle at radius + 1.5, `#000000` @ 0.30 |
| `HoverFill` | `#FFFFFF` @ 0.08 | Hover ground on icon buttons, tabs, menu items |
| `PressFill` | `#FFFFFF` @ 0.14 | Pressed ground |
| `BuildBackdrop` | `#171A1F` | Unchanged (the Build-mode disc) |

Why this holds over any wallpaper: the fill is dark and 94% opaque, so text contrast never depends on the desktop;
the outline is an opaque mid-slate, lighter than a black desktop and darker than a grey or white one, so the panel's
shape reads everywhere without a halo; the shadow only adds separation on mid-tones and costs nothing when static.

**Text**

| Token | Value | Use |
|---|---|---|
| `Text` | `#E8ECF2` | Primary text and icons |
| `TextDim` | `#A3ACB9` | Secondary: labels, notes, unselected tabs, quiet buttons |
| `TextFaint` | `#8791A0` | Tertiary: times, dates, disabled icons and text, undiscovered rows. Over 5:1 on the panel (batch 5; was `#6C7684`) |
| `OnFill` | `#10151C` | Text on a filled button (accent or kind ink) |

These replace white @ 0.9, 0.6, 0.55, 0.5 and 0.25. All are opaque so they never pick up the wallpaper.

**Meaning**

| Token | Value | Means | Replaces |
|---|---|---|---|
| `Accent` | `#EDE58A` | The garden's chrome: window titles, selected tab line, lit tool icons, tutorial, generic primary button, "over full" numbers, discovery lines | Title tint, Active/lit `1,0.9,0.45`, Beckon gold, Discovery gold, High `1,0.88,0.35` |
| `Gene` | `#D1BDFF` | Genes: balance, costs, gene journal lines, core ripple and alert ring | The three copies of `0.82,0.74,1` and `Card.GeneInk` (`0.62,0.45,1`, wrong today) |
| `Tool` | `#BDD6FA` | Shaping tools in text: journal tool lines, tool-gained note | `ShapingLook.Tint` stays the art's own constant; this mirrors it for text |
| `Danger` | `#FF6B5E` | Low numbers, armed confirm buttons, bin hover, prune confirm | Low `1,0.38,0.33` and Alarm `1,0.45,0.4` |
| `Warn` | `#FFA552` | Orange: a share running low, on its way to `Danger` (the Mote paths card's reaching share; Dec 4) | new |
| `Room` | `#7EE28A` | A count below its cap; "can afford" on the Garden card's Next row (batch 5) | The card's old room green `0.4,0.95,0.45` |

**Kind hues in UI.** The raw hues in `NodeSpecs` stay as they are for the plant. The UI never uses a raw hue; it
uses the kind's **ink**: `UiStyle.KindInk(hue) = hue.Lerp(white, 0.30)`. One derived colour per kind serves text,
glyph strokes and button fills.

| Kind | Raw hue (art, unchanged) | `KindInk` (UI) |
|---|---|---|
| Stem | `#07E000` | `#51E94D` |
| Generator, Core | `#E5E570` | `#EDED9B` |
| Lab | `#9370E0` | `#B39BE9` |
| Grove | `#E07000` | `#E99B4D` |
| Hub | `#2ED89A` | `#6DE4B8` |
| Bloomling | `#B4F08C` | `#CBF5AF` |
| Expansions "Core" track (`CoreGrey` `#C7C7DE`) | n/a | `#D8D8E8` |

A wildflower uses the ink of its base hue; the white passive kinds use `Text`. The white kinds (the passive ones,
the Amplifier and the Resistor: `UiStyle.IsWhite`) never tint a raised box or its border, where white would be the
brightest thing in a panel: their rows take the plain `Raised()` look.

How a kind's ink may be used, and nothing else:
- **Text:** the heading of a card about that kind, a row or card name, a track label.
- **Glyph:** the small filled part shape beside a name (16 px in rows, 14 px in Codex cards).
- **Tint:** a raised object about that kind gets `SurfaceRaised.Lerp(ink, 0.06)` as fill and `ink @ 0.35` as its
  1 px border (`ink @ 0.60` when it is affordable).
- **Fill:** the Buy button of that kind, with `OnFill` text.

**States**

| State | Look |
|---|---|
| Hover (icon button, tab, menu item) | `HoverFill` ground (a circle on round buttons, radius-8 rect elsewhere); icon or text goes to `Text` |
| Pressed | `PressFill` |
| Lit (a tool whose view or panel is open) | Icon in `Accent`, no ground |
| Disabled | `TextFaint`, no hover ground |
| Armed (confirm waiting for the second tap) | `Danger` text and 1 px `Danger` border, fill `Danger @ 0.16` |
| Affordable | Kind-ink filled button; card border `ink @ 0.60`; the breath glow (see Motion) |
| Short | `Track` pill with a progress fill of `ink @ 0.35` and `TextDim` text ("300 more") |
| Low / over full (numbers) | `Danger` / `Accent` on the value only, as a step: no ramp of pale in-between colours |
| Room (a count below its cap) | `Room` on the first number at full strength however many are free; `Text` at the cap. No ramp |

### 2.4 Radii

| Token | Value | Use |
|---|---|---|
| `RadiusPanel` | 12 | Anything floating on the desktop: windows, cards, away note, tutorial, evolution card, tool-gained note |
| `RadiusInner` | 8 | Anything inside a panel: track cards, Hub rows, Codex and Evolution cards, hints, hover grounds |
| `RadiusPill` | half the height | Toolbar, build bar, buttons, chips, progress pills, discs |
| `RadiusPopup` | 6 | Native popups only (Settings menu, tooltips) |

Old to new: 16 → pill. 12 (track cards) → 8. 11 → pill. 10 → 12. 8 → 8. 6 → 8. 5 (tab tops) → none, tabs lose
their box.

### 2.5 Lines

Borders and dividers are 1 px. The selected-tab line and progress bars are the only thicker strokes (2 px and 6 px).
Dividers are `EdgeSoft`; inside a tinted card they stay `EdgeSoft`, not the hue.

### 2.6 Icons

- **Grid:** drawn in a 20 × 20 area centred in a 32 × 32 button (24 × 24 for window controls, with a 12 × 12 area).
- **Stroke:** 1.6 px, round caps and joins, antialiased, `Text`. No fills except small dots (the "i" dot, the gear
  hub). Corners of drawn rectangles are radius 1.5.
- **States:** from the States table. Never tint an icon with a kind hue.
- **Window controls are drawn, not typed:** close is two 10 px diagonals, minimise a 10 px line at the vertical
  centre, restore a 10 × 8 rectangle. `TextDim`, `Text` on hover with a `HoverFill` circle of radius 12.
- **Info "i":** a 6.5 px-radius circle with a 1.6 px stem and dot, `TextDim`.
- **Part glyphs** (bud buttons, rows, Codex) stay the parts' own filled shapes, recoloured to the kind's ink in rows
  and Codex cards. Bud buttons keep the raw art colours: they are the part, not a label.
- **Undiscovered:** the "?" in a circle uses `TextFaint` at the 1.6 px stroke.

### 2.7 Motion

| Token | Value | Use |
|---|---|---|
| `MotionFast` | 0.12 s | Anything appearing: card, toolbar, core menu, evolution menu, windows, chips, hover-out |
| `MotionBase` | 0.18 s | Anything leaving; build bar in and out |
| `MotionSlow` | 0.30 s | The window fading in at launch and back from the tray |
| `MotionMode` | 0.50 s | Active ↔ Ambient: the garden's opacity and size ease together, sine in-out (batch 5) |
| `MotionBreath` | 2.4 s | Every looping cue: alert rings, affordable glow, tutorial beckon, forming-bud pulse |
| `MotionNoteFade` | 1.5 s | Notes fading away on their own (away note, tool-gained note), unchanged |

Rules:
- **Opacity only.** Nothing slides or scales. Cards and toolbars are anchored to swaying parts, and a second motion
  on top of the sway reads as jitter.
- **The one exception: Active ↔ Ambient.** The garden itself eases its opacity and its size together over
  `MotionMode`, sine in-out, in both directions, scaling round the screen corner nearest the core (as a change of
  Size does), so the garden glides to its place at a relative distance from that corner (Jeremy, Nov 13: not round
  the core). It runs once and stops. (Before batch 5 the size jumped there at once and only the opacity faded,
  linearly over 0.3 s, so the switch read as instant.) Into and out of Minimised, unseen, it is set at once.
- Appear with `Tween.TransitionType.Cubic` / `EaseOut`, leave with `Cubic` / `EaseIn`.
- Hover grounds appear at once and fade out over `MotionFast`.
- **A loop exists only while something waits on the player**, and every loop uses `MotionBreath` so the screen never
  shows two rhythms. The forming pulse (1.2 s) and beckon (1.4 s) move to 2.4 s. The alert ring's 1.2 s gap stays.
- A loop redraws only its own small control, never a whole window, and stops when its panel closes.
- Garden moments (ripple, pop, bloom, grow-in) are art and unchanged.
- No tween raises the idle frame rate.

### 2.8 Naming

Player-facing words, decided:

| Use | Not | Notes |
|---|---|---|
| **Expansions** | Research | The panel sells expansions (+1 stem, +1 generator, +1 wildflower slot), so the UI name is right. Code keeps `ResearchPanel` and `Track`. `docs/DESIGN.md` and the README say "Expansions (Research in code)" at first mention and "Expansions" after |
| **Wildflower** (one word) | Wild flower | Every string, including the Almanac journal ("Wildflower discovered: …") and the Codex section. `docs/DESIGN.md` follows |
| **Motes** | Blobs | "Mote paths", "Smart Motes", "gene motes" stay. "Blob" is a code and docs word only; DESIGN.md gets one glossary line: "mote (blob in code)" |
| **Links 3 / 3** | 3/3 links used | One form everywhere. The toolbar's full state reads "Links full" |
| **Power gen** | Gen | On cards. "Gen" next to "Genes" and "Generators" confuses a newcomer, and the Hub and evolutions already say "power gen" |
| **Buy** | | The only verb on purchase buttons. Hub buttons read "1 pt" (a price), which is fine |

Number format, one helper `UiStyle.Num`:
- Thousands separators from 1,000 up, always ("Power 10,533 / 11,150").
- 1,000,000 and over: one decimal and a letter ("1.2M").
- Fractions as `a / b` with spaces.
- Rates: no decimal at 10 or more ("91/s"); one decimal under 10 ("0.2/s", "1.0/s"). Units "/s" and "/min" with no
  space.
- **A tilde marks any estimated value** ("Reaching the core | ~87%").
- **Compact inside buttons and pills** (`UiStyle.NumShort`): from 100,000 up, "465K more" (K with no decimal) and
  "1.2M more" (M with one). Cards, headers and the cost under an offer keep full numbers.
- Durations "3h 22m", "8h 0m"; under a minute "45s" (Dec 3: it read "under 1m").

## 3. Components

### 3.1 Panel (the base of everything)
`UiStyle.Panel()` returns a `StyleBoxFlat`: fill `Surface`, 1 px `Edge` border, `RadiusPanel`, `Shadow`, content
margins 12 / 10. `UiStyle.Pill()` is the same with `RadiusPill` and margins 4 / 2. `UiStyle.Raised(Color? ink)` is
`SurfaceRaised` (tinted if an ink is given), 1 px `EdgeSoft` or ink border, `RadiusInner`, no shadow, margins 10.

### 3.2 Part card and Garden card
- Heading: `FontTitle` in the kind's ink (Garden: `Accent`). A wildflower's ✱ mark sits 6 px after the name in
  `Text`. 4 px below the heading.
- A quirk line ("Power released in bursts") is `FontSmall` `TextDim`, directly under the heading.
- Rows are two columns: label left in `FontBody` `TextDim` with no colon, value right-aligned in `FontBody` `Text`.
  Minimum card width 184; the gap between label and value is at least 16.
- A value's bracketed note moves to its own full-width line under the row in `FontSmall` `TextDim`, without the
  brackets: "Drain 1/s" then "sends 36/s".
- **Joined rows** (Jeremy, Nov 12, for conciseness; reworked in batch 5). Two related rates share one row, with the
  unit on both numbers. **A colon joins two rates weighed against each other; brackets mark an aside:**
  - Garden card: `Gen : drain | 23/s : 22/s` (lower-case "drain", a space each side of the colon).
  - Part cards, when the aside is a plain "sends N/s": `Gen (sends) | 24/s (43/s)` (generators, core) and
    `Drain (sends) | 1.5/s (29/s)` (stems and other parts that pass power on).
  - A rate shown on its own row keeps the label "Power gen".
  - Any other aside (the Pulsar's "sends 50% of its max power at 150%") stays on its own small line as above.
  - A state colour applies to the first number only (the gen: red below the drain, yellow above it).
  - Groves and labs share one row too: `Groves, labs | 2, 12`.
- Only the value takes a state colour, always as a step:
  - **Power:** the first number fades from `Text` at max to all `Danger` at `UiStyle.LowFraction` (0.5) of max and
    under, and to all `Accent` at 125% of max (Oct 29's fades, back Dec 1). (The Garden card's power gen keeps its own colour against the drain, unchanged.)
  - **Counts against a cap** ("have / max": Stems, Generators, Core links, Wildflowers on the Garden card; Links on
    part cards): the first number is `Room` whenever have < max, `Text` at the cap.
  - **Shares used** (Dec 4): a lab card's "Reaching the core" and the Mote paths card's share fade `Danger` at 0% to
    `Warn` at 30% to `Text` at 100% (`Card.ShareInk`). ("Reaching the Hub" stays `Text`: a small share there is normal.)
- **Links** shows (`Links | a / b`) on every part that can have two or more links, whatever it has now: the same
  threshold as Build mode's badges. (Until batch 5 it showed only on parts with two or more links in use, so a stem
  with one link and room for more had no Links row; step 3d wrote it that way and nothing in the code or docs says
  why.)
- **Genes** on the Garden card is `Gene`. **Next** shows the offer in `Text` and its cost in `Gene` ("+1 stem,
  100"); when the balance covers the cost the whole value is `Room`.
- **Gene rate** (Dec 4, from the beta): on the Garden card's Genes row, in brackets after the balance, as in
  Expansions: `Genes | 1,840 (+0.9/s)` (the balance `Gene`, the rate `Text`), the genes reaching the core a real
  second. Shown once there's a lab; before that the balance alone.
- **Mote paths window** (Dec 4): open while the Mote paths view is on, a window (3.7: header "Mote paths" with its ✕,
  dragged by the header; the ✕ ends the view), first beside the info panel: tops level, 8 px apart, on the side away
  from the plant where the screen has room (else the other); then where it was left. Its body is a headless card's
  rows, in the card's own padding (12 / 10 px). A group per kind
  sent (Genes, Growth, Buffs), a group gap between: `Genes | 53/min` (the rate `Gene`; Growth and Buffs `Text`),
  `Used | ~39/min`, then the share on a row with no label, `~73%`, fading `Danger` at 0% to `Warn` at 30% to `Text`
  at 100%; then `Amplified | +0.8/min` (a plus, not a tilde: what's added) while an Amplifier adds any (never
  for buffs). Rates per minute, estimates with their tilde. Nothing sent: one Note, "No flowers send motes yet."
- **View switches** (Dec 3, from Build mode's bar): "Power" and "Mote paths" at the foot of the Garden card, a group
  gap (8 px) under the last row, as Quiet / Toggle-on buttons 4 px apart, left-aligned. Only on the Garden card.
- **Countdowns:** an ETA under a minute reads in whole seconds, rounded up, and counts down live ("ETA 12s"), never
  under "1s" (`Card.Eta`; steadied by `Countdown`). From a minute it reads in minutes as before ("1m", "25m").
- Groups are separated by 8 px. Where the Garden card and a part card share a panel, an `EdgeSoft` divider with 8 px
  above and below splits them.

Example, stem: `Power | 142 / 150`, `Drain (sends) | 1.0/s (34/s)`, `Links | 2 / 3`, `Forming | Stem bud 4%`.

### 3.3 Toolbar
- `Pill()`, 36 high, 32 × 32 buttons, no gaps.
- Hover: `HoverFill` circle of radius 15.
- The forming bud keeps its outline, pulsing at `MotionBreath`.
- **Links full:** the bud buttons are hidden and the pill shows "Links full" in `FontSmall` `TextDim` with 8 px
  padding, followed by the remaining tools. The chip that covers dimmed buds today goes.
- **Prune confirm:** a chip above the toolbar (6 px gap) in the Armed look, text "Tap again to prune 30 parts" in
  `FontSmallStrong` `Danger`; the scissors icon is `Danger` while armed.

### 3.4 Chip
`Surface`, 1 px `Edge`, `RadiusPill`, 22 high, 8 / 3 padding, `FontSmallStrong` `Text`, the disc shadow rule. Used
for the core menu's slot label, the prune confirm, and any future label that sits outside a panel.

### 3.5 Core menu and evolution menu
- Discs are one size: radius 18 (the core menu grows from 16). Fill `Surface`, 1 px `Edge`, the disc shadow.
- Evolution discs keep a kind border: `ink @ 0.60` instead of `Edge`.
- The hovered slot's name is a Chip, centred on the line from the core through the disc, 6 px beyond the disc's far
  edge. The outlined floating text goes.
- Evolution card: `Panel()`. Name `FontTitle` in the kind's ink, effect `FontBody` `Text`, "Blooms into a Lichen"
  `FontSmall` `TextDim`. Its top edge sits 8 px below the lowest choice disc (its bottom edge 8 px above the highest
  when the ring opens upward), whichever disc is hovered, so it never covers one.
- The discs carry no tooltip: the chip is their label. A tooltip never shows for empty or blank text (3.11).

### 3.6 Buttons
| Kind | Look | Used for |
|---|---|---|
| Primary | Pill, 28 high, min width 96, fill `Accent` or a kind's ink, `FontBodyStrong` `OnFill`. Hover: fill lerped 12% to white | Expansions Buy (the Core track's filled `Text`, near-white: its pale grey ink read as disabled), tutorial Continue |
| Primary small | Pill, 22 high, 10 px side padding, `FontSmallStrong` `OnFill` | Hub "1 pt" (fill: Hub ink) |
| Progress | Same box as the button it replaces; `Track` ground, fill `ink @ 0.35` from the left, 1 px `EdgeSoft`, `FontSmallStrong` `TextDim` | "300 more" |
| Quiet | Pill, 24 high, 10 px side padding, 1 px `Edge`, no fill, `FontSmallStrong` `TextDim`; hover `Text` and `HoverFill` | Reset levels, build-bar switches when off |
| Toggle on | Quiet with `Accent` text, `Accent @ 0.16` fill, `Accent @ 0.50` border | Build-bar switches when on |
| Armed | The States table | Reset levels and delete after the first tap |
| Neutral | Pill, 28 high, 12 px side padding, `HoverFill` fill, 1 px `Edge`, `FontSmallStrong` `Text`; hover `PressFill` | The answer to a question (3.14) |

### 3.7 Floating window
- `Panel()` with zero content margin; the header and body carry their own padding.
- **Header**, 36 high, draggable: title `FontTitle` `Accent` at 12 px from the left; a note in `FontSmall` on the
  same baseline, 10 px after the title (Almanac's date) or right-aligned before the controls (gene balance, Hub
  points); drawn 24 × 24 controls at the right with 6 px to the edge.
- A full-width `EdgeSoft` divider under the header. Windows with tabs put the tab row above this divider instead.
- **Tabs:** `FontBodyStrong`, 10 px side padding, 30 high, no box. Selected: `Text` with a 2 px `Accent` line on
  the divider, as wide as the label. Unselected `TextDim`; hover `Text`.
- **Scrollbar:** 4 px wide, grabber `#FFFFFF @ 0.18` (0.30 on hover), radius 2, no track, 4 px from the edge; what scrolls beside it (the Almanac's page, the Hub's rows) ends 8 px short of it.
- **Resize grip:** the three diagonal lines, `TextFaint`, 1.6 px.
- **Height cap:** a window is at most the usable screen's height less 24 (12 px clear above and below), and is kept
  12 px from the top and bottom and 4 px from the sides however it is opened or dragged, so its header is never off
  the screen. The Hub's sections scroll under the cap (3.9); the Almanac's page already scrolls and its size is held
  to the cap; Expansions has no page to scroll and is short (about 410 px at 130%).

### 3.8 Expansions
- Header note: balance in `Gene` `FontSmallStrong` ("200,000 genes"), rate in brackets in `Text` `FontSmallStrong` ("(+1.1/s)"; Dec 4, the dim grey was hard to see, and it matches the Garden card's Genes row), 6 px apart.
- Track card: `Raised(ink)`, 148 wide, 10 px padding, 8 px between cards. Top to bottom, centred: glyph (52 × 46,
  strokes in the ink, its inside filled with the ink at 0.20 alpha, never black), 8 px, label in `FontLabel` in the ink with the drawn info "i" 4 px after it, 8 px, `EdgeSoft`
  divider, 10 px, offer in `FontTitle` `Text`, 4 px, cost in `FontBody` `Gene` with the gene dot, 12 px, the
  Primary or Progress button at full card width.
- Affordable: border `ink @ 0.60` and a glow (StyleBox shadow in `ink @ 0.22`, size 8, no offset) breathing between
  0.10 and 0.22 alpha at `MotionBreath`. Short: border `ink @ 0.35`, no glow.
- The info hint is the themed tooltip (3.11), not a separate panel.
- The Core track's Buy is filled `Text` with `OnFill` text; the card's border, label and glyph keep the Core ink.
- Numbers inside the buttons are compact (2.8): "465K more".

### 3.9 Hub
- Header note: "4 points" in Hub ink, `FontSmallStrong`.
- Under the header: a 6 px progress bar across the full width (`Track` ground, no border, Hub-ink fill, pill ends), then
  one line in `FontSmall` `TextDim`: "0 / 3,000 genes to the next point · 0.2/s · 3h 22m".
- Section labels in `FontLabel`: PARTS, WILDFLOWERS, HUB, each with 12 px above and 6 px below.
- Under the height cap (3.7) the sections scroll between the pool line and the footer, with the 4 px scrollbar and an
  8 px gap to the rows (at the text size); the header, the pool and Reset levels stay put. While everything fits there is no bar and
  nothing moves.
- Each section is a two-column grid of rows (columns 8 px apart, filled left to right, top to bottom). The window is
  two columns wide as today; sections stack and never run side by side.
- Row: `Raised(ink)`, 8 / 6 padding. The white kinds' rows (Amplifier, Resistor, Buffer, Comet Bloom, Moonflower)
  are `Raised()`, untinted with an `EdgeSoft` border (batch 5, a designer suggestion Jeremy has not ruled on yet). Glyph 16 px in the ink, 8 px, name in `FontBodyStrong` in the ink over detail
  in `FontSmall` `TextDim` ("Next +20% transfer", clipped with an ellipsis, full text in the tooltip), then the
  level pips, 8 px, the Primary small button.
- Pips: 6 px circles 4 px apart; bought is filled with the ink, unbought a 1.5 px `TextFaint` ring. A milestone
  level is 8 px. (Check against `HubPanel.cs`: keep whatever the current pips encode, only redraw them at this
  size.)
- **Undiscovered wildflowers keep one row each** (Jeremy, Nov 12), in their slot order, but quieter: no box, the
  "?" glyph and "Not discovered" on one line in `FontSmall` `TextFaint`, no "???" name line. The slot is as high as
  a discovered row with the line centred in it (Nov 13; it was 24 px), so the grid keeps an even rhythm.
- The progress bar's ground is `Track`, which shows while empty without a border (batch 5; batch 4 gave the sunken
  track a 1 px `EdgeSoft` border).
- While the panel is open the Hub's own part card is hidden: it would sit behind the panel and show through.
- "Reset levels" is a Quiet button in a footer row at the bottom right, 12 px above the bottom edge, out of the
  progress line.

### 3.10 Almanac
- Day heading: `FontLabel` in `Accent` ("DAY 4"), 16 px above (8 for the first), 4 px below.
- Entry: time in `FontSmall` `TextFaint` in a 40 px right-aligned column, 10 px, text in `FontBody`. Line colours:
  plain `Text`; genes and purchases `Gene`; tools `Tool`; evolutions and blooms Bloomling ink; discoveries `Accent`.
- Codex and Evolution cards: `Raised()` with no tint, two per row, both cards in a row the same height. Glyph 14 px,
  8 px, name in `FontBodyStrong` in the kind's ink; description `FontBody` `Text`; date `FontSmall` `TextFaint`
  pinned to the bottom of the card.
- The delete bin: `TextFaint`, `Danger` on hover, then the Armed look.
- Section headings inside the Codex (Structure, Flowers, Wildflowers, Fruit) are `FontLabel`.
- Basics: each topic a `FontLabel` heading (spaced as the Codex's) over one `FontBody` `Text` paragraph, no cards.

### 3.11 Settings menu and tooltips
Both are native popups today in Godot's default theme. They stay native (right-click opens Settings at the pointer,
which is the right behaviour for a desktop widget) and take their look from **one `Theme` built in code**,
`UiStyle.Theme` (filled by `UiStyle.Fill`, and filled again in place at a new text size: 2.1.1), assigned to the root window (`GetTree().Root.Theme`) at start-up. The same theme sets the
default font to Inter Medium 13, so any control nobody styled by hand is already in the family.

`PopupMenu` (`menu`, `ambientMenu`, `devMenu` in `Widget.cs`):
| Theme item | Value |
|---|---|
| `panel` | `StyleBoxFlat`: `SurfaceOpaque`, 1 px `Edge`, `RadiusPopup`, content margin 6, no shadow (a native window can't draw outside itself) |
| `hover` | `StyleBoxFlat`: `HoverFill`, radius 4 |
| `separator` | `StyleBoxLine`: `EdgeSoft`, 1 px, grow −6 at both ends |
| `labeled_separator_left` / `_right` | `StyleBoxLine`: `EdgeSoft`, 1 px |
| `font`, `font_size` | Inter Medium, 13 |
| `font_separator`, `font_separator_size`, `font_separator_color` | Inter SemiBold, 10, `TextFaint`; the separator strings become uppercase ("SIZE", "IDLE FRAME RATE", "OPACITY") |
| `font_color` / `font_hover_color` / `font_disabled_color` | `Text` / `Text` / `TextFaint` |
| `v_separation`, `h_separation` | 6, 8 |
| `item_start_padding`, `item_end_padding` | 10, 12 |
| `radio_checked` | 16 × 16 texture: 1.6 px `TextDim` ring of radius 6 with an `Accent` dot of radius 3 |
| `radio_unchecked` | 16 × 16: 1.6 px `TextFaint` ring of radius 6 |
| `checked` / `unchecked` | 16 × 16: an `Accent` check mark at 1.6 px / a 1.6 px `TextFaint` rounded square of 11 px |
| `submenu` | 16 × 16: a `TextDim` chevron, 1.6 px |

The textures are made once at start-up by drawing into an `Image`. On each of the three menus set
`Transparent = true` and `TransparentBg = true` so the rounded corners show the desktop. Check this on Windows: if a
solid backing shows in the corners, set `RadiusPopup` to 0 for both popups instead.

Wording in the menu: "New garden…" with a real ellipsis; "(default)" stays. Order unchanged. Its question is no
longer a native dialog: see 3.14.

Tooltips (theme types `TooltipPanel` and `TooltipLabel`): panel `SurfaceOpaque`, 1 px `Edge`, `RadiusPopup`, margins
8 / 5, no shadow; label Inter Medium 12 (`FontSmall`), `Text`. Wrap tooltip text at 260 px. A tooltip never shows
for empty or whitespace-only text: Godot asks a control that draws its own tooltip (`_MakeCustomTooltip`) even when
its text is empty and shows whatever comes back, so `UiStyle.Tooltip` returns none for blank text (batch 5: the core
menu discs, `ToolButton`s with no tooltip text, showed a small empty tooltip beside their chip).

### 3.12 Notes: away note, tutorial, tool-gained
- **Away note:** `Panel()`, wraps at 360. Title "While you were away" in `FontTitle` `Accent`, with the duration
  ("8h 0m") in `FontSmall` `TextDim` right-aligned on the same baseline, then the drawn ✕ (the windows' 24 px
  control, 4 px after the duration, reaching 6 px from the edge as in a window header); a click on it fades the note
  out over `MotionBase`. The rest of the note lets every click through to the garden or desktop under it, as it
  always has. 6 px. Lines in `FontBody`, one per fact,
  without full stops; a discovery line in `Accent`. The last line ("4 more in the Almanac") in `FontSmall`
  `TextDim`, 4 px above it.
- **Tutorial:** `Panel()` with the border in `Accent @ 0.50`, the one panel allowed a coloured edge because it asks
  for attention. "GETTING STARTED" in `FontLabel` `Accent`; step dots 5 px, the current one `Accent`, the rest
  `TextFaint`; `EdgeSoft` divider; step title `FontTitle` `Text`; body `FontBody` `Text` at 260 wide; Continue is a
  Primary button in `Accent`, right-aligned, 10 px above the bottom. The core's step has a small picture of the core
  (as the garden draws it at full power, radius 14) between its title and text. **Arrow** (Dec 1): a straight
  line from the nearest point of the panel to the nearest point round the beckoned thing (its ring, or the frame),
  6 px short at both ends: 2 px Beckon gold on a 4 px `BeckonShade` edge with a 9 px head, the head nudging 4 px in
  on `MotionBreath`. It steers round nothing: the player moves the panel if it is in the way. Only for something to
  click (not the waiting steps' Forming line); it shows 0.4 s after its target changes.
- **Tutorial checklist** (Dec 1): rows 4 px apart under the body, each a 14 px tick and the item's name in
  `FontSmall` (`Text`; `TextDim` once done), wrapping at the panel's width; a child indented 16 px. The tick: a 1.5 px
  `TextFaint` ring while open, an `Accent` disc with an `OnFill` tick once done. Next steps has no button: its header
  reads "NEXT STEPS", then the count done ("5/16", `FontLabel` `TextDim`) and a 16 px chevron (`TextDim`, `Text` on
  hover), up to minimize to the header alone, down to open it again (a click on the strip opens it too).
- **Checklist popup** (Dec 1): as the tutorial's panel (`Accent @ 0.50` border): "COMPLETED" in `FontLabel` `Accent`,
  `EdgeSoft` divider, the item's part icon (16 px, its kind's ink) and name in `FontTitle` `Text`, its text in
  `FontBody` at 260 wide, OK as a Primary button right-aligned. Just above the tutorial's panel (below if no room), or
  beside the plant once the tutorial is over; one at a time. Draggable on its own (the move cursor); once dragged it
  stays where it was left, the next popups too.
- **Tool-gained note:** a `Panel()` (padding 12 / 6) with the text in `FontBodyStrong` `Tool`. The 14 px text with a
  5 px outline goes.

### 3.13 Build mode
- **Bar:** one `Pill()` row, 40 high, in this order: move handle (32 × 32, icon in the 20 px area like the rest;
  it is oversized today), an `EdgeSoft` vertical divider (20 high, 4 px either side), the shaping-tool buttons,
  another divider, the Done check. (The two view switches moved to the Garden card on Dec 3: 3.2.)
- **Tool count:** a 14 px `SurfaceSunken` disc at the button's bottom-right corner with the count in `FontLabel`
  `Text`. A tool with none left: icon and count in `TextFaint`.
- **Links badges on parts:** the count ("3 / 3" stays "3/3" here, for width) in `FontLabel` on a soft patch, not a
  solid disc (batch 5): a 64 px radial texture in `SurfaceSunken`, full alpha out to half its radius, then a
  smoothstep to nothing at the edge. Free and part-used badges draw it at radius 11 with alpha 0.75; full badges at
  radius 9 with alpha 0.5, so the part's outline stays visible and finished parts recede. Free links `Text`; some
  used `Accent`; full `TextFaint`. Full is a normal, finished state, so it is not red. A count too wide for the
  patch (a part of ten links) stretches it sideways. `UiStyle.DrawLinksBadge` draws them.
- Tool counts use `FontLabel`'s size and weight without its letter spacing, since "3/3" with the spacing is wider
  than the disc; a count too wide even so turns its disc into a pill of the same height (`UiStyle.DrawCount`).
- **The backdrop follows a garden drag at once:** moving the garden with the move handle moves the backdrop by the
  same amount in the same frame. Its glide stays for sway, growth and tool placement.

### 3.14 Questions (New garden)
- A question the player must answer before something that can't be undone is a `Panel()` in the overlay, never a
  native dialog with an OS title bar: 320 wide, centred on the screen; title in `FontTitle` `Accent`; body in
  `FontBody`; a right-aligned button row, 8 px apart: **Cancel** (Quiet) then the answer (Neutral, 3.6: Jeremy found
  the red Armed look too jarring, Nov 13). Escape and Cancel close it; while open it takes clicks
  like any window; it fades in and out as the windows do. `ConfirmPanel` in `FloatingWindow.cs`.
- The one today: "New garden" / "Start a new garden? This one can't be brought back." / **Start a new garden**.
  Asked while the garden is minimised, the garden comes back first so the question can show.
- No other native dialog is left in the game. The native popups that stay by design are the Settings menu and its
  submenus (3.11), tooltips, and the tray icon's own. "Export history" writes its CSV without a dialog and says where
  in a note.

## 4. Audit

### What works
- **One dark ground everywhere.** Toolbar, cards, windows and notes already share a fill, so the UI reads as one
  family against the garden's colour.
- **Kind hue as a heading.** "Stem" in green beside a green part ties the card to what was tapped with no line or
  arrow.
- **The Expansions cards.** A glyph, a label, an offer, a price and one button: the clearest surface in the game.
  The "300 more" progress pill in the button's place is a good idea.
- **The line icons** are consistent and legible at 30 px.
- **Fade-only motion** suits something that sits beside work for hours.
- **The alert rings** ask quietly. Colour-coding them to what waits (purple genes, teal Hub, green Bloomling) works.
- **The Almanac journal's colour-coded lines** make a long list scannable.
- **Ambient** does what it says and needs nothing from this pass.

### What holds it back
1. **Panel edges depend on the wallpaper.** The white @ 0.14 border shows as a pale halo on mid-grey (every `_grey`
   shot), and on the dark desktop the `#12171F` panel nearly merges with `#1B1F26` (`card-lab_dark`,
   `almanac-journal_dark`). On a bright photo, 0.88 alpha lets a busy image show through behind small text.
2. **One weight, nine sizes.** Everything is Open Sans SemiBold, so hierarchy comes only from size and colour, and
   the sizes sit one pixel apart (12, 13, 14, 15, 16, 17). The 9–10 px text in the Hub and build bar is semi-bold
   and cramped. Titles differ by surface for no reason (15, 16, 17).
3. **Cards are prose, not readouts.** "Drain: 1/s (sends 36/s)" and "Gen: 91/s, Drain: 130/s" put labels, values
   and asides in one run of same-weight text. The Garden card with Info on is eleven such lines
   (`garden-card-info_grey`). A glance can't find the number.
4. **Raw kind hues used as large fills.** The stem Buy button in `#07E000` is the loudest thing on screen
   (`research-affordable_grey`), louder than any alert. Five golds that differ by a few percent (title, lit,
   beckon, discovery, high) read as one colour applied carelessly, and one gene purple is simply a different purple.
5. **Text floating on the wallpaper.** The core menu's slot name (`zoom-coremenu-research_grey`) is outlined text
   lying across plant parts; it is the least legible label in the game. The tool-gained note does the same.
6. **The toolbar's full state covers its own buttons.** "3/3 links used" sits as a chip over greyed bud shapes
   (`zoom-toolbar-card-stem-full_grey`), which looks like a rendering fault.
7. **The Hub panel is mostly "???".** Two thirds of it is identical undiscovered rows (`hub-panel_grey`). The
   progress line splits across a bar, a two-line caption and a button; "Next:" lines are cut off mid-word; the level
   pips are too small to read; the HUB section starts halfway down the right column.
8. **The build bar looks unfinished.** The switches hang on a second row under the icons, count badges float beside
   their tools at 9 px, and the move handle is larger than everything else (`zoom-build-bar_grey`).
9. **Build-mode link badges are red on green.** "3/3" in red over a green stem is hard to read, and red says
   "wrong" about a state that is normal.
10. **Four button styles for one job** (track-hue pill, teal mini pill, gold radius-8, outlined radius-10), and
    eight radii across similar boxes.
11. **Three surfaces fall out of the family:** the Settings menu and tooltips in Godot's grey default, and window
    controls typed as font glyphs beside drawn icons.
12. **Inner cards disagree about depth.** Track cards and Hub rows are darker than the panel, Almanac cards lighter.
13. **Tabs are styled twice,** with a filled chip and an underline.
14. **Words and numbers drift:** Expansions/Research, Wildflower/Wild flower, "3/3 links used" against
    "Links: 3 / 3", "10533 / 11150" against "1,200", uppercase section labels in one window and sentence case in the
    next.

## 5. Flags: art and rules

Not changed by this spec. For Jeremy to decide.

1. **The stem hue `#07E000` is far more saturated than every other kind.** It dominates the plant and made the UI
   garish wherever it was reused. The UI now uses a lightened ink, which solves the UI side; the art is left alone.
   If the plant ever gets a colour pass, the stem is the one to calm.
2. **The Hub shows a row for every undiscovered wildflower.** That is what forces the wide two-column panel.
   Decided Nov 12: the rows stay, one per slot. Section 3.9 only makes them quieter (unboxed, 24 px, faint).
3. **Red numbers on a "never punishing" garden.** "Power gen 91/s" turns red whenever drain exceeds it, which in the
   mid test garden is the normal state. The spec only softens the red to `Danger` on the value. Whether a routine
   deficit should be coloured at all is a rules-and-tone question.
4. **Full links shown as red in Build mode.** Change 21 recolours full to faint grey, since full is a finished
   state. If red was meant as "no room here", say so and it stays `Danger`.
5. **The core menu's discs sit on top of nearby parts** in a dense garden. Inherent to a ring around the core; the
   chip label makes it legible but does not move the discs.
6. **Size 125% runs a mature garden off-screen** (`mature-size125_dark`). A layout rule, outside this pass.
7. **The flask icon says "research" while the panel is called "Expansions".** Kept, since genes come from labs and
   are spent here. Rename or redraw only if playtesters miss the link.

## 6. Ranked changes

Ranked by value, most first, and grouped into four batches that can each land as one PR in this order. Batch 1 has
to be first: the rest use its tokens. Tags: **[look]** changes appearance only; **[layout]** moves or resizes
things; **[behaviour]** changes what is shown or how it responds. Files are under `godot/game/scripts/`.

Each batch should be checked with the existing `--screenshot` flags on a test profile against the matching shots in
`docs/ui-pass/shots/`, on the grey, dark and transparent backdrops. No scripted mouse or visible overlay runs.

### Batch 1: Foundation (tokens, font, edges, native popups)

Biggest visible gain for the least risk: nothing moves, every surface gets the new font, colours and edges.

1. **[look] Add `UiStyle.cs` with every token in section 2.** Colours, the five font tokens (as methods returning
   `LabelSettings` or font + size), spacing, radii, motion constants, `KindInk(Color)`, `Num(...)`, `Panel()`,
   `Pill()`, `Raised(Color?)`, `Chip()`. Done when no other file in `godot/game/scripts/` contains a `new Color(`
   literal or a numeric font size for UI, except `GardenView.cs`, `ShapingLook.cs` and `Textures` art code.
2. **[look] Add Inter.** Put `Inter-Medium.ttf`, `Inter-SemiBold.ttf` and `OFL.txt` in `godot/game/fonts/` with the
   import settings in 2.1, wrapped in `FontVariation`s with `tnum`. Needs a download from the Inter release page;
   ask Jeremy before fetching. Apply the size mapping in 2.1 to every label. Done when no size other than 16, 13, 11
   or 10 is used and the tutorial's bold is the SemiBold file.
3. **[look] One panel style.** `Toolbar.PillStyle()` and every caller move to `UiStyle.Panel()` / `Pill()`:
   `Surface` `#141A22 @ 0.94`, 1 px `Edge` `#3B4452`, `Shadow` black @ 0.35 size 6 offset (0, 2). Radii per 2.4
   (windows, cards, away note, tutorial, evolution card 10 → 12; toolbar and prune pill stay pills). Core and
   evolution discs: `Surface` fill, 1 px `Edge` arc, shadow circle at radius + 1.5 black @ 0.30; delete the two
   `DiscFill` copies. Done when a card on `_grey` shows a dark slate outline with no pale halo and on `_dark` its
   outline is clearly lighter than the desktop.
4. **[look] Replace the duplicated colours.** Ink / Dim copies → `Text`, `TextDim`, `TextFaint` (0.9 → `Text`;
   0.6, 0.55, 0.5 → `TextDim`; 0.25 and disabled → `TextFaint`). Title tint, Active/lit, Beckon gold, Discovery
   gold, High → `Accent`. All gene purples including `Card.GeneInk` → `Gene`. Low and `ConfirmButton.Alarm` →
   `Danger`. `Almanac.EvolutionInk` → `KindInk(bloomling)`. Hub hue ink → `KindInk(hub)`. Card headings and every
   kind-coloured text → `KindInk(hue)`. `ResearchPanel.Back` and `HubPanel.Back` → `Raised(ink)`.
5. **[look] Theme the Settings menu and tooltips** exactly as 3.11: `UiStyle.BuildTheme()` assigned to the root in
   `Main.cs` or `Widget.cs` start-up; the six generated 16 px textures; `Transparent` and `TransparentBg` on the
   three `PopupMenu`s in `Widget.cs`; separator strings uppercased; "New garden…". Check the corners on Windows and
   fall back to radius 0 if they show a backing. Done when the menu and a tooltip are slate with Inter text.
6. **[look] Motion constants.** Fade-ins 0.15 → `MotionFast` 0.12 with cubic ease-out; fade-outs 0.2 and 0.15 →
   `MotionBase` 0.18 with cubic ease-in; `ToolButton.FormingPulseSeconds` 1.2 → 2.4; `ToolButton.BeckonSeconds`
   1.4 → 2.4. Everything else in the inventory's motion table is unchanged.

### Batch 2: Glance surfaces (card, toolbar, core menu, words and numbers)

What the player sees every time they look at the garden.

7. **[layout] Two-column card rows** (`Card.cs`), as 3.2. Split each "Label: value" line into a `TextDim` label
   without the colon and a right-aligned `Text` value; a line joining two pairs with ", " ("Gen: 91/s, Drain:
   130/s", "Groves: 3, Labs: 8") becomes two rows; a bracketed aside becomes its own `FontSmall` `TextDim` line
   under its row. Minimum width 184. The blank line between the Garden card's groups becomes an 8 px gap. Check how
   `Line(...)` builds joined lines before splitting. Done when `card-lab`, `card-wild` and `garden-card-info` show
   aligned value columns.
8. **[behaviour] Toolbar "Links full"** (`Toolbar.cs`, around lines 54 and 185). When every link is taken, hide the
   bud buttons and the covering chip, and show "Links full" in `FontSmall` `TextDim` inside the pill before the
   remaining tools. Pill 36 high with 32 px buttons, hover circle radius 15 in `HoverFill`.
9. **[look] Core menu label becomes a chip** (`CoreMenu.cs`). Replace the 13 px outlined text with `UiStyle.Chip()`
   centred on the line from the core's centre through the hovered disc, 6 px beyond the disc's outer edge. Disc
   radius 16 → 18 (`EvolutionButton.Radius` is already 18); keep the discs' angular positions and move the ring
   radius out by 2 px.
10. **[look] Naming and numbers** (strings in `Card.cs`, `Toolbar.cs`, `Almanac.cs`, `HubPanel.cs`,
    `ResearchPanel.cs`, `Main.cs`). Apply 2.8: "Wildflower" one word in every string; "Gen" → "Power gen";
    "Links" as `a / b`; all numbers through `UiStyle.Num`. Update `docs/DESIGN.md` and the README: "wild flower" →
    "wildflower", "Expansions (Research in code)" at first mention, and the glossary line for motes.
11. **[look] Prune confirm** (`Toolbar.cs`). The pill becomes a Chip in the Armed look, 6 px above the toolbar; the
    scissors icon is `Danger` while armed. The Undo prune pill (off in this build) takes the plain Chip look with
    `Text`.
12. **[look] Evolution menu** (`EvolutionMenu.cs`), as 3.5: disc border `ink @ 0.60`; card as `Panel()` with the
    three text styles.
13. **[look] Icons** (`ToolButton._Draw`, `FloatingWindow.cs`). Stroke 1.8 → 1.6 in a 20 px area of a 32 px button;
    window controls ✕, – and □ drawn as lines per 2.6 in 24 px buttons; the Expansions "i" drawn per 2.6.

### Batch 3: Windows (chrome, Expansions, Hub, Almanac)

14. **[layout] Window chrome** (`FloatingWindow.cs`), as 3.7: 36 px header, title `FontTitle` `Accent`, note
    `FontSmall`, drawn controls, `EdgeSoft` divider, body padding 12 and gap 8. Tabs lose their filled chip and keep
    a 2 px `Accent` line. Scrollbar and resize grip per 3.7 (the scrollbar through the theme from change 5).
15. **[layout] Hub panel** (`HubPanel.cs`), as 3.9: full-width 6 px progress bar with a one-line caption;
    `FontLabel` section labels; sections stacked, each a two-column grid; rows as `Raised(ink)` with larger pips
    and the Primary small button; undiscovered wildflowers keep one row each, drawn with no box, 24 px high, "?"
    and "Not discovered" in `TextFaint`; "Reset levels" moved to a footer. Remove the second definition of
    `HubPanel.Hue`.
16. **[look] Expansions panel** (`ResearchPanel.cs`), as 3.8: `Raised(ink)` cards at radius 8 with 8 px between
    them; header note split into `Gene` balance and `TextDim` rate; Primary and Progress buttons from 3.6 (fill is
    the kind's ink, so the stem button is `#51E94D`, not `#07E000`); affordable border and breath glow; the info
    hint as the themed tooltip.
17. **[look] Almanac** (`Almanac.cs`), as 3.10: `FontLabel` day headings in `Accent`; 40 px time column in
    `TextFaint`; line colours from tokens; cards as `Raised()` at radius 8 with equal heights per row and the date
    pinned to the bottom; bin in `TextFaint`, `Danger` on hover.
18. **[look] One button set** (`ConfirmButton`, the Buy buttons, tutorial Continue). Every button is one of the six
    kinds in 3.6. Reset levels and delete use Quiet then Armed.

### Batch 4: Notes and Build mode

19. **[layout] Build bar** (`Toolbar.cs`, from line 425), as 3.13: one 40 px row with dividers; the move handle
    drawn at the common icon size; counts on 14 px `SurfaceSunken` discs at each tool's bottom-right in `FontLabel`
    (`DrawString` 9 px → 10 px Inter SemiBold); "Power" and "Mote paths" as Quiet / Toggle-on buttons in the row.
20. **[look] Away note and tool-gained note** (`Main.cs`), as 3.12: title and right-aligned duration, wrap 400 →
    360, lines without full stops, last line in `FontSmall`; the tool-gained note becomes a small `Panel()` with
    `Tool`-coloured text and no outline.
21. **[look] Build-mode link badges** (`GardenView.cs`, `LinksSome` / `LinksFull`): text in `FontLabel` on a
    `SurfaceSunken @ 0.85` disc of radius 9; free `Text`, some `Accent`, full `TextFaint`. This is the only edit to
    `GardenView.cs` outside token swaps; it touches no part art. See flag 4.
22. **[look] Tutorial** (`Main.cs` or wherever the tutorial panel is built), as 3.12: `Accent @ 0.50` border,
    `FontLabel` heading, 5 px step dots, real SemiBold title, Primary Continue.
23. **[look] Alert and selection ring colours from tokens** (`GardenView.cs`): core ring `Gene`, Hub ring
    `KindInk(hub)`, Bloomling ring `KindInk(bloomling)`, selection ring `Text`. Shapes and timing unchanged.

### Batch 5: Jeremy's feedback (Nov 13)

Twenty items from playing the build with batches 1–4, recorded in `docs/ui-pass/batch5-feedback.md` and folded into
the sections above: small text 12 and labels 11, a lighter `TextFaint`, `Room`, `Track` and `MotionMode` (2.1, 2.3,
2.7); bracketed joined rates, "Groves, labs", green counts below cap, Power's step colour, the Links row by cap, the
tilde on estimates, purple genes and the Next row (3.2, 2.8); tinted track glyphs, light progress tracks, the
near-white Core Buy and compact numbers (3.8, 3.6); the white wildflower rows and the Hub's bar (3.9); soft link
badges and the backdrop following a drag (3.13); the gradual Ambient switch (2.7); no blank tooltips (3.11); the
evolution card clear of its discs (3.5); the away note's ✕ (3.12); and the New garden question (3.14). Shots in
`docs/ui-pass/shots-batch5/` (see its `INDEX.md`).

### After the pass
- Done Nov 13: the 20 key shots are in `docs/ui-pass/shots-after/` (see its `INDEX.md`), named as in
  `docs/ui-pass/shots/` for a side-by-side.
- Done Nov 13: `docs/ui-pass/current-style.md` is a pointer to this file, so there is one inventory.
- A UI scale setting is still missing (the brief notes it). With every size in `UiStyle`, it becomes one multiplier;
  it is a feature, not part of this pass.

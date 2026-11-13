# UI pass, batch 5: Jeremy's feedback (Nov 13)

Changes agreed after Jeremy played the build with batches 1–4 (branch `claude/wonderful-ishizaka-7e4fb4`, `db1c83e`).
Where this file disagrees with `docs/ui-style.md`, this file wins; the implementing session folds each item into the
matching section of `docs/ui-style.md` so there is one spec again. Tags as in the spec: **[look]**, **[layout]**,
**[behaviour]**, **[bug]**. Files are under `godot/game/scripts/`.

## Tokens (`UiStyle.cs`)

| Token | Value | Note |
|---|---|---|
| `FontSmall`, `FontSmallStrong` | 12 px (was 11) | The floor for running text, matching Windows' own small text |
| `FontLabel` | 11 px (was 10) | Uppercase labels and count badges |
| `TextFaint` | `#8791A0` (was `#6C7684`) | Over 5:1 on the panel |
| `Room` (new) | `#7EE28A` | A count below its cap, and "can afford" on the Garden card |
| `Track` (new) | `#FFFFFF @ 0.07` | The empty part of progress pills and bars, drawn over whatever is behind |
| `MotionMode` (new) | 0.5 s | Active ↔ Ambient; replaces `MotionSlow` for that use |

After the size change, check every chip, pill, badge and small button for clipped or touching text and grow the box
by 2 px in height where needed (chips 20 → 22). Tooltips use `FontSmall`, so they grow too.

## Cards (`Card.cs`)

1. **[layout] Joined rate rows carry the unit on both numbers; a colon joins two rates weighed against each other,
   brackets mark an aside.** Replaces the " / " form in 3.2.
   - Garden: `Gen : drain | 23/s : 22/s` (Jeremy, Nov 13, after the first build: a colon, not brackets; lower-case
     "drain", a space each side of the colon)
   - Generators and the core: `Gen (sends) | 24/s (43/s)`
   - Stems and other parts that pass power on: `Drain (sends) | 1.5/s (29/s)`
   - A state colour applies to the first number only. A rate shown on its own row keeps the label "Power gen".
   - A long aside (the Pulsar's) stays on its own small line.
2. **[layout] Groves and labs share one row:** `Groves, labs | 2, 12`.
3. **[look] Counts below their cap are green at once.** For every "have / max" count (Stems, Generators, Core
   links, Wildflowers on the Garden card; Links on part cards) the first number is `Room` whenever have < max, at
   full strength however many are free, and `Text` at the cap. No ramp.
4. **[look] Power's low colour is a step, not a ramp.** The first number of a `Power` row is `Danger` below 25% of
   max, `Accent` above max, and `Text` otherwise. The pale in-between pinks go. (Thresholds are Jeremy's to tune:
   one constant, `UiStyle.LowFraction = 0.25`.)
5. **[behaviour] The Links row depends on the cap.** Show `Links | a / b` whenever the part can have two or more
   links, whatever it has now (the same threshold as Build mode's badges). Say in the report whether the old
   condition hid it at one link on purpose.
6. **[look] Estimates carry a tilde.** The lab's row reads `Reaching the core | ~87%`. Add the rule to 2.8: a tilde
   marks any estimated value.
7. **[look] Genes are purple on the Garden card.** The value of `Genes` is `Gene`.
8. **[look] The "Next" row shows when it can be bought.** The offer ("+1 stem") is `Text` and the cost is `Gene`.
   When the balance covers the cost, the whole value is `Room`.

## Expansions (`ResearchPanel.cs`)

9. **[look] Glyph interiors are tinted, not black.** Fill the inside of each track glyph with the track's ink at
   0.20 alpha. Outline, glow and size unchanged.
10. **[look] Progress tracks use `Track`.** The empty part of the "N more" pill is `Track` instead of
    `SurfaceSunken`. The same for the Hub's progress bar (`HubPanel.cs`), whose 1 px border from batch 4 goes.
11. **[look] The Core track's Buy button is near-white.** Fill `Text` (`#E8ECF2`) with `OnFill` text, so it doesn't
    read as disabled. The card's border, label and glyph keep the Core ink.
12. **[look] Compact numbers inside buttons and pills.** From 100,000 up: "465K more", "1.2M more" (K with no
    decimal, M with one). `UiStyle.NumShort`. Cards, headers and costs under the offer keep full numbers.

## Hub (`HubPanel.cs`)

13. **[look] White wildflowers don't get a white border.** Rows of the passive white kinds (Amplifier, Resistor,
    Buffer, Comet Bloom, Moonflower) use an `EdgeSoft` border and untinted `SurfaceRaised`; today their border is
    the brightest thing in the panel. Added from Jeremy's Hub screenshot; not yet confirmed by him.

Verified from Jeremy's screenshots, no change needed: with 0 points the "1 pt" buttons are dim outlines; the
tutorial's current step dot is yellow.

## Build mode (`GardenView.cs`, `Toolbar.cs`)

14. **[look] Link badges sit on a soft patch, not a solid disc.** Generate once a 64 px radial texture in
    `SurfaceSunken`: full alpha out to half the radius, then a smoothstep to zero at the edge. Free and part-used
    badges draw it at radius 11 with alpha 0.75. Full badges draw it at radius 9 with alpha 0.5, so the part's
    outline stays visible and finished parts recede. Text colours unchanged (free `Text`, some `Accent`, full
    `TextFaint`). Take a Build-mode shot at Size 50% and say whether the digits still read.
15. **[behaviour] The backdrop follows a garden drag at once.** When the garden is moved with the move handle,
    shift `backdropCentre` by the same delta in the same frame. The glide in `FollowBackdrop` stays for sway, growth
    and tool placement.

## Garden and modes (`Widget.cs`, `GardenView.cs`)

16. **[behaviour] Active ↔ Ambient is gradual.** Opacity and size ease together over `MotionMode` (0.5 s, sine
    in-out), in both directions, scaling around the core so it stays put on screen. Runs once and stops. First find
    out why the switch is instant today although the inventory lists `Widget.FadeSeconds = 0.3`, and say whether a
    batch broke it. This is the one place the garden itself scales; add it to 2.7 as the exception. (Changed after
    the first build, Jeremy, Nov 13: it scales around the screen corner nearest the core, as a Size change does, so
    the garden keeps its relative distance from that corner; it does not stay put.)

## Menus, notes and dialogs

17. **[bug] No blank tooltip.** Hovering a core menu disc for a moment shows a small empty tooltip beside its chip.
    The shared tooltip must never show for empty or whitespace-only text; core menu discs carry no tooltip. Check
    evolution discs and any other control whose label is a chip or card, and list what you found.
18. **[layout] The evolution card clears its discs.** Its top edge sits 8 px below the lowest choice disc.
19. **[behaviour] The away note can be dismissed.** Add the drawn ✕ (24 px control, as on windows) at the right of
    the title line, after the duration; a click fades the note out over `MotionBase`. Keep whatever a click on the
    note does today and say what that is.
20. **[look] "New garden" confirmation in the garden's style.** Today it is a native Godot dialog with an OS title
    bar. Replace it with an in-overlay `Panel()`, 320 wide, centred on the screen: title "New garden" in `FontTitle`
    `Accent`; body "Start a new garden? This one can't be brought back." in `FontBody`; a button row right-aligned,
    8 px apart: **Cancel** (Quiet) then **Start a new garden** (pill, 28 high, `Danger @ 0.16` fill, 1 px `Danger`
    border, `Danger` text). Escape and Cancel close it; it takes clicks while open like any window. Fades as
    windows do. List any other native dialog still in the game (CSV export and the like) without changing it.
    (Changed after the first build, Jeremy, Nov 13: the red answer was too jarring; it is a neutral grey pill, 28
    high, `HoverFill` fill, 1 px `Edge`, `Text`: the Neutral button in 3.6.)

## Done looks like

Build and tests pass. Retake into `docs/ui-pass/shots-batch5/` on grey and dark: `card-core`, `card-lab`,
`card-wild`, `garden-card-info`, `tap-stem-full`, `tap-forming`, `research-affordable`, `research-short`,
`hub-panel`, `build-mode` (also at Size 50%), `evolution-choice`, `away-note`, `almanac-journal`. Items 15–17, 19
and 20 need the pointer or a click: say what Jeremy should try.

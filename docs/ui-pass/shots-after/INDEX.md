# After the UI pass: the key shots

The 20 key surfaces after all four batches of `../../ui-style.md`, taken Nov 13 with the same flags as
`../shots/INDEX.md`, so each file here sits beside the file of the same name in `../shots/` (before the pass). Taken
on throwaway copies of the test profiles (`uipass-base.json` and `uipass-mature-base.json`, run with `--away=0`;
fresh gardens on a new profile), never the real save, after a headless `--import`, with `--disable-vsync`. Every
file is the whole 1920 × 1138 overlay. `_grey` is `#808080`, `_dark` is `#1B1F26`, `_transparent` has no backdrop.

Gardens: **mid** is the 140-part test garden, **mature** a copy of an ~85 h playtest garden, **fresh** a new one.

| # | File | Surface | Garden and flags |
|---|---|---|---|
| 1 | `garden-active_{grey,dark,transparent}` | The garden in Active, nothing open | mid |
| 2 | `garden-ambient_{grey,dark}` | Ambient | mid, `--ambient` |
| 3 | `mature-default-size_{grey,dark}` | A mature garden | mature |
| 4 | `select-core_{grey,dark}` | Selection ring and the core's card | mid, `--inspect=core` |
| 5 | `card-lab_{grey,dark}` | Lab card | mid, `--inspect` |
| 6 | `card-wild_{grey,dark}` | Wildflower card (quirk line, ✱ mark) | mid, `--inspect=wild` |
| 7 | `tap-stem-full_{grey,dark}` | Stem's toolbar ("Links full") and card | mid, `--tap=full` |
| 8 | `tap-forming_{grey,dark}` | Toolbar with a bud forming, card with "Forming" | mid, `--tap=forming` |
| 9 | `garden-card-info_{grey,dark}` | Garden card above a part's card | mid, `--inspect=garden` |
| 10 | `coremenu-research_{grey,dark}` | Core menu with a slot's label chip | mid, `--coremenu=research` |
| 11 | `build-mode_{grey,dark}` | Build mode: bar, link badges, shaping tools | mid, `--build --shaping` |
| 12 | `research-affordable_{grey,dark}` | Expansions, every track affordable | mid, `--research --genes=200000` |
| 13 | `research-mixed-hint_{grey,dark}` | Expansions, two affordable, one short, the (i) hint | fresh, `--notutorial --genes=1200 --research=hint` |
| 14 | `hub-panel_{grey,dark}` | The Hub's panel | mid, `--hubpanel` |
| 15 | `almanac-journal_{grey,dark}` | Almanac, Journal | mature, `--almanac` |
| 16 | `almanac-codex_{grey,dark}` | Almanac, Codex | mature, `--almanac=codex` |
| 17 | `evolution-choice_{grey,dark}` | Seedling's evolution choice | fresh, `--notutorial --seedling --seedfill=200 --tap=seedling` |
| 18 | `prune-question_{grey,dark}` | Prune's armed chip over the toolbar | mid, `--askprune` |
| 19 | `away-note_{grey,dark}` | Away note after 8 h | mid, `--awaynote=8` |
| 20 | `fresh-tutorial_{grey,dark}` | Tutorial panel, first step | fresh |

Two fresh-garden shots add `--notutorial`, which the "before" set did not have: without it the tutorial panel now
sits over the surface being shown. The alert rings (one tick) are in `../shots-batch4/alerts_{grey,dark}`.

Still not captured, as before: the Settings menu and tooltips (native popups outside the saved viewport), hover and
pressed states, the Power and Mote paths views, the tool-gained note, and the Undo prune pill (off in this build).

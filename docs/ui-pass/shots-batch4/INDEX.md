# Batch 4 screenshots

After Batch 4 of `../../ui-style.md` (notes and Build mode: the build bar, the away note and the tool-gained note,
the link badges, the tutorial panel, ring colours from tokens) and three Hub panel fixes, taken Nov 13 with the same
flags as `../shots/INDEX.md` on throwaway copies of the test profiles (`uipass-base.json`, run with `--away=0`; the
fresh garden on a new profile), never the real save, after a headless `--import`. Godot was run with
`--disable-vsync`. `_grey` is `#808080`, `_dark` is `#1B1F26`. Compare with the same names in `../shots/` (before
the pass) and `../shots-batch3/` (the Hub panel and the tutorial before this batch).

| File | Flags | Look for |
|---|---|---|
| `build-mode_{grey,dark}` | mid, `--build --shaping` | The bar as one 40 px row with dividers; counts on small dark discs; link badges on discs (free white, some used accent, full faint) |
| `build-mode-empty_{grey,dark}` | mid, `--build` | The same with no tool placed; the Sway Controller (none to place yet) faint, without a count |
| `away-note_{grey,dark}` | mid, `--awaynote=8` | Title with "8h 0m" at the right of its line; a line a fact, no full stops; the discovery line in the accent; "4 more in the Almanac" small and last |
| `fresh-tutorial_{grey,dark}` | fresh | "GETTING STARTED" label, 5 px dots, divider, SemiBold title, Continue |
| `alerts_{grey,dark}` | mid, `--seedfill=200 --genes=200000 --frames=70` | One tick of the alert rings on the core (`Gene`) and the Hub (its ink) |
| `select-core_{grey,dark}` | mid, `--inspect=core` | The selection ring in `Text` |
| `hub-panel_{grey,dark}` | mid, `--hubpanel` | No card behind the panel; every Wildflowers slot one height; the empty progress track outlined |

Not captured (they need the pointer or a click): the Power and Mote paths switches turned on (the Toggle-on look) and
their views, hover grounds on the bar's buttons and switches, the tool-gained note (it shows when a garden reaches a
size that brings a tool while the game is running), and the tutorial's later steps (the current dot in the accent:
the welcome step comes before the first dot).

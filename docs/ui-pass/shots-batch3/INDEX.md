# Batch 3 screenshots

After Batch 3 of `../../ui-style.md` (windows: the shared chrome, Expansions, the Hub panel, the Almanac, one button
set), taken Nov 12 with the same flags as `../shots/INDEX.md` on throwaway copies of the test profiles
(`uipass-base.json` and `uipass-mature-base.json`, run with `--away=0`; fresh gardens on a new profile), never the
real save, after a headless `--import`. Godot was run with `--disable-vsync` so each run ends in seconds. `_grey` is
`#808080`, `_dark` is `#1B1F26`. Compare with the same names in `../shots/` (before the pass).

| File | Flags |
|---|---|
| `research-affordable_{grey,dark}` | mid, `--research --genes=200000` |
| `research-short_{grey,dark}` | fresh, `--notutorial --research` (Progress pills) |
| `research-mixed-hint_{grey,dark}` | fresh, `--notutorial --genes=1200 --research=hint` |
| `hub-panel_{grey,dark}` | mid, `--hubpanel` |
| `almanac-journal_{grey,dark}` | mature, `--almanac` |
| `almanac-codex_{grey,dark}` | mature, `--almanac=codex` |
| `almanac-evolutions_{grey,dark}` | mature, `--almanac=evolutions` |
| `fresh-tutorial_{grey,dark}` | fresh (the Continue button only: the tutorial's layout is Batch 4) |

`research-mixed-hint`: the (i)'s hint is now the native themed tooltip, which lives in its own OS window and so can't
be in a screenshot of the viewport. With `--research=hint` the panel draws a stand-in in the tooltip's own style
under the (i); the real one appears at the pointer after the tooltip delay.

Not captured (they need the pointer): hover grounds (tabs, Quiet buttons, the scrollbar grabber), the Armed look of
"Reset levels" and of an evolution's bin, the bin turning `Danger` under the pointer, the real Expansions tooltip, the
Expansions panel minimised (three small Buys or Progress pills), a Buy's "in 3h 22m" under the pointer, and the Hub
rows' tooltips.

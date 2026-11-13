# Batch 5 screenshots

After the 20 items of `../batch5-feedback.md` (Jeremy's feedback on batches 1–4), taken Nov 13 on throwaway copies of
the test profiles (`uipass-base.json` and `uipass-mature-base.json`, run with `--away=0`; fresh gardens with
`--fresh`), never the real save, after a headless `--import`, with `--disable-vsync`. Every file is the whole
1920 × 1138 overlay. `_grey` is `#808080`, `_dark` is `#1B1F26`. Compare with the same names in `../shots-after/`.

A `--screenshot` run now ignores the visibility check (a full-screen app on the monitor left every frame blank).

| File | Flags | Look for |
|---|---|---|
| `card-core_{grey,dark}` | mature, `--inspect=core` | `Gen (sends) \| 23/s (42/s)` |
| `card-lab_{grey,dark}` | mid, `--inspect` | `Reaching the core \| ~88%`; Links row on parts that can have 2+ |
| `card-wild_{grey,dark}` | mid, `--inspect=wild` | The Pulsar: Power over max in `Accent`, the burst aside on its own line |
| `garden-card-info_{grey,dark}` | mid, `--inspect=garden` | `Gen (drain)`, purple Genes, Next in `Room` (affordable), `Groves, labs \| 3, 8` |
| `tap-stem-full_{grey,dark}` | mid, `--tap=full` | `Drain (sends) \| 1.5/s (36/s)`, Links 3 / 3 in `Text` |
| `tap-forming_{grey,dark}` | mid, `--tap=forming` | Links `2` in `Room` (below cap) |
| `research-affordable_{grey,dark}` | mid, `--research --genes=200000` | Tinted glyph interiors; the Core Buy near-white |
| `research-short_{grey,dark}` | fresh, `--notutorial --research` | Light `Track` pills ("100 more"), no black |
| `hub-panel_{grey,dark}` | mid, `--hubpanel` | The Moonflower row untinted, `EdgeSoft` border; the bar's `Track` ground, no border |
| `build-mode_{grey,dark}` | mid, `--build --shaping` | Link counts on soft patches; full ones smaller and fainter |
| `build-mode-size50_{grey,dark}` | mid, `--build --shaping --scale=0.5` | The same at Size 50% |
| `evolution-choice_{grey,dark}` | fresh, `--notutorial --seedling --seedfill=200 --tap=seedling` | The card 8 px below the lowest disc |
| `away-note_{grey,dark}` | mid, `--awaynote=8` | The ✕ after "8h 0m" |
| `almanac-journal_{grey,dark}` | mature, `--almanac` | 12 px times and 11 px day labels |
| `new-garden_{grey,dark}` | mid, `--newgarden` (new dev flag) | The New garden question in the overlay, its answer Neutral (not red) |
| `coremenu-research_{grey,dark}` | mid, `--coremenu=research` | The 22 px chip |
| `prune-question_grey` | mid, `--askprune` | The Armed chip at 22 px |
| `garden-ambient_{grey,dark}` | mid, `--ambient` | Ambient renders after the ease change (the test profile's Ambient size is 100%, and the opacity is the window's, so neither shows here) |

Not captured (they need the pointer, a click or time): the Ambient ease itself, the backdrop following a garden drag,
hovering core menu discs (no blank tooltip), the away note's ✕ fading the note, and Escape and Cancel on the New
garden question.

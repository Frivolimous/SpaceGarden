# Text size screenshots

The Text size setting (ui-style.md 2.1.1) at 115% and 130%. Taken Nov 13 on `b8f842f` (batch 5, final) plus the
setting. Every run used a throwaway copy of a test profile (`uipass-base.json` for **mid**,
`uipass-mature-base.json` for **mature**, run with `--away=0`) or a `--fresh` garden, never the real save. Each was
taken after a headless `--import`, with `--disable-vsync --backdrop=808080`. Every file is the whole 1920 × 1138
overlay on the grey backdrop. `_115` and `_130` are the flag `--textsize=115` or `--textsize=130`.

| File | Garden and flags | Look for |
|---|---|---|
| `card-garden-info_{115,130}` | mid, `--inspect=garden` | The Garden card over the Lab's |
| `card-wild_{115,130}` | mid, `--inspect=wild` | Pulsar: the quirk and the burst aside |
| `toolbar-forming_{115,130}` | mid, `--tap=forming` | The toolbar and its forming ring, and the card |
| `coremenu-research_{115,130}` | mid, `--coremenu=research` | The discs and the Expansions chip, the ring round the core |
| `expansions_{115,130}` | mid, `--research --genes=200000` | Three affordable cards: "+1 wildflower slot" fits its card |
| `expansions-hint_{115,130}` | fresh, `--notutorial --genes=1200 --research=hint` | The (i) hint, and a Progress pill |
| `hub-panel_{115,130}` | mid, `--hubpanel` | The tallest window: 1,002 px at 115%, 1,127 px at 130% (it fits the 1,138 px screen with about 5 px to spare) |
| `almanac-journal_{115,130}`, `almanac-codex_{115,130}` | mature, `--almanac` (`=codex`) | Its first size grows with the text (546 × 676 at 130%) |
| `away-note_{115,130}` | mid, `--awaynote=8` | Wraps at 414 / 468 px |
| `tutorial_{115,130}` | fresh | The first step, its dots and Continue |
| `build-bar_{115,130}` | mid, `--build --shaping` | The build bar, and link badges with larger text in the same places |
| `new-garden_{115,130}` | mid, `--newgarden` | The question with its Neutral answer |
| `evolution-choice_{115,130}` | fresh, `--notutorial --seedling --seedfill=200 --tap=seedling` | Larger discs, spaced so they don't touch |
| `prune-question_{115,130}` | mid, `--askprune` | The Armed chip over the toolbar |
| `live-*` | `--retext=20,PERCENT --frames=90` | Changed while running (as from the Settings menu): Hub, Almanac and tutorial 100 → 130, Expansions 130 → 100 |

At 100% the game draws exactly as before. Shots of the card (`--inspect`, `--inspect=garden`), the Hub panel, the
Almanac and the New garden question were taken with the old build and the new one, and every pixel off the plant
matches. The plant's own pixels differ between any two runs, even with the same build.

Not captured: the Settings menu (a native popup outside the viewport) and tooltips (they need the pointer).

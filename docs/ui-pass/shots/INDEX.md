# UI pass screenshots

Captured Nov 12 from master `8c8e996` (tag `playtest-3`) with `--screenshot` runs on test profiles, never the real
save. Every full frame is the whole 1920 × 1138 overlay (the screen minus the taskbar); the garden lives in the
bottom-right corner, where a new garden is planted. Suffixes give the backdrop drawn behind the transparent window:
`_grey` (`#808080`, a mid-grey wallpaper), `_dark` (`#1B1F26`, a dark desktop) and `_transparent` (no backdrop: the
real alpha the window draws). `zoom-*` files are 2× crops (3× for the build bar) of the full frames, for the small
surfaces.

Gardens: **mid** is a 140-part test garden (`--parts=140`, a Pulsar and a Moonflower, the Hub with points, a
seedling); **mature** is a copy of an ~85 h playtest garden (Nov 3); **fresh** is a new garden.

| File | Surface | Garden and flags |
|---|---|---|
| `garden-active_{grey,dark,transparent}` | The garden in Active, nothing open | mid |
| `garden-ambient_{grey,dark}` | Ambient (faded, smaller) | mid, `--ambient` |
| `garden-ambient-corehover_{grey,dark}`, `zoom-ambient-corehover_dark` | Ambient with the pointer on the core (brightened, ringed) | mid, `--ambient --corehover` |
| `mature-default-size_{grey,dark,transparent}` | A mature garden at its saved size | mature |
| `mature-size125_dark` | The same at Size 125% (the largest setting; it runs off-screen) | mature, `--scale=1.25` |
| `mature-ambient_dark` | Mature garden in Ambient | mature |
| `select-core_grey`, `zoom-selection-ring-core_grey` | Selection ring (on the core) and its card | mid, `--inspect=core` |
| `card-core_grey` | Core card, mature garden | mature, `--inspect=core` |
| `card-lab_{grey,dark}` | Lab card | mid, `--inspect` |
| `card-wild_grey` | Wild flower card (Pulsar: quirk line and ✱ mark) | mid, `--inspect=wild` |
| `tap-stem-full_{grey,dark}`, `zoom-toolbar-card-stem-full_grey` | Stem's toolbar ("3/3 links used" over the buds) and card | mid, `--tap=full` |
| `tap-forming_grey`, `zoom-toolbar-card-forming_grey` | Toolbar with all four bud kinds, the forming one outlined, and card with "Forming" | mid, `--tap=forming` |
| `tap-seedling_grey`, `zoom-toolbar-card-seedling_grey` | Seedling's toolbar and card | mid, `--tap=seedling` |
| `hub-panel_{grey,dark}` | The Hub tapped: its toolbar and panel (its card is behind the panel) | mid, `--hubpanel` |
| `garden-card-info_{grey,dark}`, `garden-card-info-mature_dark` | Garden card (Info on) above a part's card | `--inspect=garden` |
| `coremenu_dark` | Core menu, no label, with the core's toolbar and card | mid, `--coremenu` |
| `coremenu-{info,almanac,research,build,ambient,minimise,settings}_grey`, `zoom-coremenu-research_grey` | Core menu with each slot's label showing | mid, `--coremenu=SLOT` |
| `build-mode_{grey,dark}`, `zoom-build-bar_grey` | Build mode: backdrop disc, shaping bar, links badges, one of each shaping tool placed | mid, `--build --shaping` |
| `build-mode-empty_grey` | Build mode with no tools placed | mid, `--build` |
| `research-affordable_{grey,dark}` | Research ("Expansions") panel, every track affordable | mid, `--research --genes=200000` |
| `research-short_grey` | Research panel, every track short ("100 more") | fresh, `--research` |
| `research-mixed-hint_grey` | Two affordable, one short, the Stems (i) hint showing | fresh, `--genes=1200 --research=hint` |
| `almanac-journal_{grey,dark}` | Almanac, Journal tab | mature, `--almanac` |
| `almanac-codex_grey` | Almanac, Codex tab | mature, `--almanac=codex` |
| `almanac-evolutions_grey` | Almanac, Evolutions tab | mature, `--almanac=evolutions` |
| `evolution-choice_{grey,dark}`, `zoom-evolution-choice_grey` | Seedling's evolution choice (three discs, first card showing) | fresh, `--seedling --seedfill=200 --tap=seedling` |
| `alerts_{grey,dark}_{30,70,110}`, `zoom-alerts_{grey,dark}` | Alert rings closing in on the core (upgrade), Hub (points) and seedling (choice), at ticks 30/70/110 | mid, `--seedfill=200 --genes=200000` |
| `prune-question_{grey,dark}` | Prune's confirm pill ("Tap again to prune 30 parts") over the toolbar | mid, `--askprune` |
| `away-note_{grey,dark}` | Away note after 8 h | mid, `--awaynote=8` |
| `fresh-tutorial_{grey,dark}` | Tutorial panel, first step | fresh |
| `bloom-burst_dark` | A seedling's bloom burst (top right) | mid, `--choose=0 --bloom` |

## Text size

Added after the pass (ui-style.md 2.1.1). `--textsize=PERCENT` (100, 115 or 130) starts at that Text size, over the
saved one; any flag above combines with it (`--textsize=130 --hubpanel`). `--retext=N,PERCENT` changes it at physics
tick N, as the Settings menu does, to see the live restyle (use `--frames` past N). Shots at 115% and 130% are in
`../shots-textsize/`. `--screenheight=N` makes the overlay only N px high (a small laptop's screen, such as 768), to
see the windows' height cap and the Hub's scrolling sections.

## Not captured
- **Undo prune pill:** switched off in the build (`Tuning.UndoPruneOn = false`), so it can't appear.
- **Settings menu:** a native `PopupMenu` in its own OS window, outside the viewport the screenshot saves; no dev
  flag opens it. It uses Godot's default theme (see `../current-style.md`).
- **Toolbar and card for a generator and a grove** (and the lab's toolbar): no dev flag taps those kinds. Cards share
  one layout (`Card.cs`), and the toolbar is the same pill for every part; `tap-forming` shows all four bud buttons.
- **Hover-only ring** (pointer resting on a part, nothing selected): no flag; it is the same ring as the selection
  ring in `select-core`.
- **Hover states and tooltips** (bud buttons, Hub milestones, Buy hover ETA), **Research minimised** (– in its
  header), **Build's Power and Blob paths views** and the **shaping-tool-gained note**: these need the pointer or a
  click.

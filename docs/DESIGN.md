# Space Garden — Design

*Status: draft, October 2026. Merged on Oct 26 from the design anchor (Oct 25, @Jeremy) and the first revival draft. Built in Godot 4 (.NET); see Platform. The original game's systems are inventoried in [ORIGINAL_SYSTEMS.md](ORIGINAL_SYSTEMS.md); it's preserved at the git tag `tactical-idle`.*

*Terms: the game says **Expansions** for the upgrade panel (Research in code), **wildflower** as one word, and **mote** for what travels the stems (blob in code; this doc still says blob).*

## Vision and pillars

Space Garden is a calm desktop companion with a strategy economy underneath: a space plant that grows over days, weeks and months on top of whatever you're doing. You glance at it, tend it for a minute, and leave it be. Tech is settled: Godot, transparent always-on-top window, force-directed graph physics all working.

**Pillars**

- **Long-term tending.** The garden lives for days to years; short check-ins, never long sessions.
- **Growing and pruning.** Choosing where to grow and what to cut are the core verbs.
- **Levelling up.** A visible progression arc over months.
- **Beauty.** Clean, clear, consistent; every idle moment looks good.

**High floor, high ceiling.** A neglected garden still thrives slowly; a tuned garden evolves faster. Optimisation changes speed, never safety. Strategy lives in the garden's shape, not in timely reactions. Everyone eventually sees all content.

**The plant is stupid; the player is the brain.** The plant has no smart growth behaviour: it never checks whether it can afford a new part, never saves power for later, never picks a useful spot. Blobs wander at random and parts grow wherever they land. Steering it (planting the first grove, placing generators and labs, pruning growth that drains the garden) is the player's job. A plant left alone never plants its first grove (only groves send growth blobs) and is never optimised, so balance and pacing simulations assume a smart player who is actively tending.

**Constraints carried from the first draft**

- **Never punishing.** Absence is fine; coming back is a pleasant surprise. The only consequence of neglect is a garden running low on power (see Economy), working slower, and it never destroys anything. The one exception (step 5): a wildflower whose own life cycle ends it (Ember, Comet Bloom), never neglect; see Wildflowers. **Softened for crawlers** (Jeremy, Dec 4): crawlers can die (starving, pruning, Execute), but a stable garden must grow enough food that its crawlers never starve, absence included; a crawler dying of neglect is a tuning failure, not a design choice. See Crawlers.
- **Lightweight presence.** Runs all day without anyone noticing it in CPU, memory or battery. See Performance budget and its benchmarks.
- **No progress gated on the window being open.** Time away is caught up (see Time model).

**Out of scope for now:** spells (cut), mandatory prestige resets (removed). The Almanac is peripheral: a journal of moments, arriving in step 4.

### Why the revival

The last iteration (v0.0.2, 2024) became a tactical idle game: a mandatory prestige loop, spells on cooldown, kill counts, frame-rate-tuned pacing. Its systems were good; their framing lost the charm. The revival keeps the plant, the flowing particles and the creatures, removes the reset, and rebuilds the economy around slow growth and pruning.

## Core loop

```
 glance ─► notice something (new growth, a dim branch, a full Bloomling, a wildflower)
   ▲                    │
   │                    ▼
 leave ◄── make one small choice (bud, prune, shape, pick an evolution)
```

Short sessions of 30 seconds to 5 minutes, several times a day. The garden keeps growing between sessions.

## Visual language

Every node is a simple geometric shape; meaning is carried by a small, fixed set of channels.

| Channel | Meaning |
| --- | --- |
| Hue | Role: yellow = power, orange = fruit, purple = genes, green = structure, grey/white = specialist, blue = creatures |
| Shape | Specific node type within its role; every type has a unique shape |
| Brightness and scale | Power level: full nodes glow and swell, low nodes dim and shrink |
| Saturation | State: dormant |
| Fruit | Modifiers on a node; later also crawler food |

Unique shapes double as colour-blind support. Texture and complex shapes are held in reserve if playtesting shows a state is hard to read. The garden should look consistent: a wildflower keeps its base node's hue, at most with a subtle shift, and only passive-only kinds are white.

How the wildflowers and the Hub map onto the roles:
- **Specialist (grey/white):** Resistor, Amplifier and Buffer, plus the other passive-only wildflowers, which have no base hue. They change how blobs and neighbours behave rather than producing a resource.
- **Creatures (blue):** none yet; crawlers bring their home node (step 7). A crawler's body takes the colour of what it is doing (its command's colour), not its preference; the Home is blue (see Crawlers).
- **Structure (green):** the Hub reads as a stem visually, drawn in its own shade of green. This is visual only: it doesn't take a stem slot or count against the stem cap.

The plant must look good **without any UI chrome**. Controls appear only in Active display mode (in Ambient, only the core takes a tap, to wake the garden).

## Economy

Three flowing resources move visibly through the stems; capacity is a set of limits, not a collected resource. Power shows as link flashes and node brightness; growth and genes travel as blobs. Blobs flow constantly, each carrying a small amount. Together they are the garden's "living light", its main idle visual.

| Resource | Colour | Source | Purpose |
| --- | --- | --- | --- |
| Power | Yellow | Core, generator flowers | Maintains nodes and runs the flowers |
| Growth blobs | Orange | Grove flowers | Wander the stems and grow fruit and new buds where they're absorbed |
| Gene blobs | Purple | Lab flowers | Wander the stems; only the core and the Hub absorb them |

There is no core trickle of growth: groves are the only source of growth blobs, and a new garden has none. The player plants the first grove by hand (the opening tutorial's first step asks for it); its bud grows on its own, like every node bud, and four times as fast while the garden has no grove (see Growth and pruning).

**Power is a light show, not the pace.** Power fills and drains in seconds, as in the original, and keeps moving: the fills rock around a balance that shifts as the plant changes, never settling. It doesn't set the garden's pace (the gene tracks do, through what the player buys with them); it shows the garden's health, and a low garden works slower.

**Everything follows its fill.** The core and generators make power in proportion to their fill (none once full). Every part's upkeep is in proportion to its fill too, so a part never quite empties. Groves and labs send blobs in proportion to their fill. An overloaded garden (one that would cost more full than it can make full) doesn't break: it settles lower, its far flowers lowest and slowest, until the player prunes or adds a generator. Nodes are never destroyed. A new node starts empty and fills from its parent.

**Wilting (a design concept, not in the game).** Nothing wilts as a state: low power is shown only by a dim, shrunken node. Wilting stays a concept to reach for if neglect ever needs a stronger signal: a node out of power stops draining and is drawn dimmed, shrunk and slightly desaturated until it refills.

**Blobs.** Growth and gene blobs both do the same stupid random walk along the stems: never straight back unless at a dead end, fading after 30 links.
- **Gene blobs** pass every node by and are absorbed (100%) only by the core and the Hub. A lab far from the core loses many of its genes on the way.
- **Growth blobs** are absorbed at 30% by a node with nothing forming, and at 100% by a node with a fruit or bud already forming. A full node (no fruit room and no free link) never absorbs.
- **Fruit or node.** A blob absorbed fresh at a node with a free link slot and room under the caps rolls between starting a fruit and starting a node bud (50/50, to tune); otherwise it starts a fruit. A passive bud's type, and whether it grows wild (see Wildflowers), are rolled when it starts, and the bud holds its link and its cap slot until it's done. Each new fruit or bud on a node starts again at 30%.
- **Forming.** Each absorbed blob adds 0.1; a fruit completes at 1.0 and a node bud at 3.0. A node bud, passive or manual, also grows on its own (see Growth and pruning); a fruit grows only from blobs. A forming fruit grows in scale beside its node. A forming node shows as a full-sized silhouette inside its parent from the moment it starts, dark and grey at first and brightening into its final hue as it grows, so a new bud is plain to see; it doesn't exist in the physics until it's complete, then pops out as its link extends. Buds can't be cancelled: the player prunes after one emerges.

Draft rates, to tune in play, at real speed: a fully powered grove sends a growth blob about every 3 s and a lab a gene blob about every 5 s. A gene blob carries one whole gene, so the player can see and count them; the 0.1 per blob is growth blobs only. At these rates passive growth fills the caps within minutes of an upgrade, so the genes needed for the next one (see Progression) set the garden's pace.

**Local power flow.** Each node stores its own power, which moves along links in clumps, as in the original (`PlantNodePower.attemptTransferPower`); there is no global pool. About three times a second (each economy step), each node sends a clump to its emptiest neighbour among those it may feed (see weight below). Each kind has a transfer rate (the core about 43 a second, stems 30, generators about 26 (raised by Jeremy, Nov 1, from 29 and 18), groves and labs 15), and a clump is that rate, times the node's fill up to full (Jeremy, Nov 3: a stem sending 30 a second sends 15 at half full), times the step's length, so the step only sets how chunky the transfers are. **Power weight** (Jeremy, Nov 4) decides both whom a node may feed and whom it feeds first. It may feed a neighbour less full than 1 − (1 − its own fill) × its weight ÷ the neighbour's (`Garden.Feeds`): between equal weights, any neighbour less full than itself; a heavy node holds on to its power as it runs low, and a heavy neighbour draws power even when a little fuller. Among those, the emptiest by fill over weight gets the clump. Weights: core 1.5, generators, Twin Stars and Embers 1.3, Bloomlings 1.5 (Dec 1; was 1.2), stems 1.1, the rest 1 (Pulsar 0.9). So the core stops feeding an empty stem at about 27%, a generator at about 15%, and a Bloomling draws harder while empty and gently as it fills. This replaced a floor (no node sent below a quarter full) and, for a day, a guard on the power makers (none sent below 60%): a Bloomling drained the whole garden, the makers too, and as they make power by their fill the garden spiralled down. In the 7-day pacing run (8 seeds, no garden lost): genes by day 7 medium player 791k, best 732k, against 558k and 696k with three and one gardens dead before; the Hub about day 5.3 and 5.6. Clumps, not a smooth flow, are what keep the fills moving. Each clump flashes its link (brighter when the receiving node is fuller), at its own moment so the links don't flash in step, and each node's brightness and size follow its fill. A branch far from power runs lower on its own while the rest thrives, so generator placement matters.

**Fruit holds power** as in the original (`PlantNodePower.powerFruits`): each fruit holds 100 and costs nothing. A part at least 60% full feeds its emptiest fruit (15 a second) while that fruit is less full than the part, so new fruit start empty and brighten as they fill, and a garden's fruit only glow where their parts have power to spare. Fruit sends nothing on, and its effect (a leaf cutting its stem's upkeep, and so on) doesn't depend on its fill.

**Size follows fill**, as in the original (`PlantNodeView.intensityInterpolation`) but reworked for the larger stores (step 4). A node's scale and brightness run from 0.2 empty to 1 full along the square of its shown fill (`FillLookCurve`): flat near empty, so low nodes don't jump about, and steep near full, where a tended garden spends its time (about 70-105% full). Past full a node swells at half its overfill (`OverFillLook`), up to 1.5 times its size. The original's straight line, with a tenth past full, left a node at 75% and one at 95% looking alike, and an overfull stem barely moving. The shown fill eases after the real one, faster rising than falling. There's no artificial bounce: the clumps arriving are the motion.

**Power rules**

- The core is the main source. A generator produces half of the core's output. Core power upgrades come later, not in the MVP.
- Stems are cheap to maintain. Leaves cut a stem's upkeep: each takes a quarter off, so two leaves halve it. Leaves grow from growth blobs, like all fruit.
- A lab costs half as much again as a grove to keep (6 a second against 4).
- Generator, grove and lab fruits each raise their flower's output by their `FlowerBonus` (a tenth: a generator holds two fruit, so +20%; a grove or lab three, so +30%). A flower's upkeep is multiplied by 1 plus its fruits' `FlowerPowerFactor` (a leaf's is -0.25). Both are set on the fruit's own spec.
- The core has no fruit.

Fruit, once grown, stays. Groves are needed while the garden grows; if growth stalls, they stop being useful. The upgrade costs should be paced so a small number of groves always stays useful, keeping up with new stems and flowers.

**Grove tuning target.** Tune the grove's growth blob rate so one or two groves can just keep up with leaf demand from new stems as well as their share of passive buds. Each new stem has room for two leaves, so a full stem track's 26 new stems (4 to 30) mean about 52 leaves.

Values tuned for feel from the original game's (its per-tick numbers times 60). Each kind's numbers live in one entry of `NodeSpecs` (`godot/src/Core/NodeSpecs.cs`), as the original's `Nodes` config, with the shared base values in `NodeBase` (`PowerTransferPerSecond` is how fast a node can send power on); garden-wide knobs are in `Tuning`. Rates are per real second when full, and scale with fill:

| Node | Holds | Produces | Upkeep | Sends on |
| --- | --- | --- | --- | --- |
| Core | 800 | 24 | — | 43.2 |
| Generator | 200 | 12 | — | 25.8 |
| Stem | 150 | — | 3 (2.25 with one leaf, 1.5 with two) | 30 |
| Grove | 200 | — | 4 | 15 |
| Lab | 200 | — | 6 | 15 |
| Fruit | 100 | — | — | — |

Sanity check: the core alone keeps 8 bare stems full; the end-of-week-one garden (30 stems, 10 generators) makes 144 against 90 of bare stem upkeep, or 45 with every stem in two leaves, leaving room for groves and labs.

Tuning guide for later (Jeremy's, to discuss): transfer rates a little above the generation amounts; bigger stores to slow the overall fill speed, with the size curve reworked so nodes still visibly grow and shrink near the top of the range.

## Capacity

Capacity is a set of slot limits that cap growth until research raises them. When the garden is full, the player prunes to make room.

| Limit | Covers |
| --- | --- |
| Per-type caps | Structure and power only: stems and generators, each raised by buying upgrades. Groves, labs and other basic flowers are uncapped; they are limited by free link slots on stems and by power upkeep, so the player chooses the mix |
| Wildflower limit | One total for all wildflowers, raised in the core track and by Bloomlings. A wildflower with a capped base takes its base's slot too (a Tendril a stem's, a Pulsar a generator's). No per-kind caps (see Wildflowers) |
| Bloomling slots | Bloomlings planted or bloomed; a slot stays used after its Bloomling blooms, so each is one evolution |
| Local caps | Links per node and fruit per node. Stems are fixed at 3 links including the parent, so each stem supports a branching stem, a flower plus a continuation, or two flowers at a dead end. Big Stems (4 links) are a wildflower, unlocked by their evolution. The core starts with 1 link and gains one in the core track (4,000 genes); third and later links come only from evolutions |

A bloomed Bloomling becomes a wildflower and takes a wildflower slot, and its base's slot where it has a capped base (and adds one to each), so evolutions need no separate limit.

## Performance budget

Plan for a soft cap of **250 main nodes** in a fully matured garden, to be refined through play.

- Stress test: after optimisation, the system supports upwards of 300 main nodes with negligible idle overhead (previously around 220). A setting limits idle frame rate (15/20/30/60 fps, default 30) for further savings.
- Fruit adds negligible load: tested at 3 fruit per main node at 220 nodes. Fruit borrows its parent's push in the physics, so it stays out of the collision grid.
- The 250 soft cap leaves headroom for future blob and crawler load and weaker machines.
- The sum of all capacity limits at their maximum should stay within this budget, so the capacity system enforces it. With 3-link stems, a garden with S stems, C core links and I inline (2-link) flowers has at most 2S + C + I + 1 main nodes, so the stem cap effectively sets the garden's maximum size (about 124 stems for 250 nodes). Each large stem adds one more slot.

Evolutions stay within the budget because a bloomed Bloomling is a wildflower in a slot like any other, not an extra node.

### Benchmarks (anchor)

The current numbers, measured on Oct 26 2026. Later work is compared against these; if they prove too high in use, we optimise further.

Machine: i7-12700H, Windows 11. Idle at 30 fps, release-optimised C#. CPU is % of one core, median of six runs (from [spike-lite/README.md](../spike-lite/README.md)).

| Garden | CPU idle | Working set | Private memory |
| --- | --- | --- | --- |
| Empty | 4.1% (3.0–4.8) | 246 MB | 280 MB |
| 800 parts (two thirds fruit) | 6.4% (6.1–6.6, plus outliers when it left idle mode) | 260 MB | 283 MB |
| Hidden (screen locked or full-screen app) | about 1.5% | — | — |

- **Per frame at 800 parts:** about 0.85 ms physics, 0.3 ms drawing preparation, 0.3 ms renderer CPU, 0.5 ms GPU, in 8–10 draw calls at any size.
- **Physics stress:** 2000 parts take 1.2 ms a tick.
- **Where the idle cost goes:** most of it is waking to redraw and present a full-screen transparent window, which any engine pays. A bare Godot project with the same window costs about as much as the empty garden. A raylib shell measured the same CPU and only saved memory.

The first draft's aim of "well under 2% idle" isn't met. These benchmarks are the baseline instead. Known levers if it's needed: a lower idle frame rate (15 or 20 fps), or a smaller window than the full work area.

**Per state (Nov 15, step 6a).** Same machine, Godot 4.7.2 debug build (C# optimised), idle, % of one core, median of six runs (range), `--parts=300` for the mid-size garden. Measured while Jeremy used the PC, so a cell moves 1–2 points between sets with no code change; Ambient is the median of three runs.

| Garden | Active (30 fps) | Ambient, 30 fps | Ambient, 20 fps (new default) | Hidden or Minimised |
| --- | --- | --- | --- | --- |
| Empty | 4.4% (3.9–5.8) | 5.0% (4.8–5.4) | 2.6% (1.0–2.8) | 0.4% (0.2–1.6) |
| 300 parts | 7.6% (5.7–8.1) | 5.5% (5.5–5.7) | 4.6% (1.7–6.0) | 0.7% (0.4–1.0) |

Targets for the beta: Active at the benchmarks (about 4–5% empty, under 8% for a mid-size garden), Ambient under 5%, hidden under 1%. All are met. **Lever used:** Ambient idles at 20 fps by default (its own setting; a save keeps the rate it has). **Not done:** a window sized to the plant. A smaller window made no difference when tried (see godot/README.md, Performance), and it would touch click-through and drawing. Not explained: the same 300-part garden costs more in Active than in Ambient at 30 fps, though a frame's own work (`--fpslog`) is no larger; worth a look if testers report CPU.

**Crawlers (Dec 4, step 7c).** What moves and draws in each state:
- **Active:** every crawler moves and draws each frame, at the usual rates (idle 30 fps). Moving crawlers never count as activity, so they don't keep the widget out of its idle rate. The halos, the list and the rings show only while the Crawlers view is on.
- **Ambient:** the same as Active, at Ambient's 20 fps. The cards close as Ambient starts, so the Crawlers view, its halos and its window end with them.
- **Hidden or Minimised:** nothing draws and the rules pause, as for the garden. On return the time is caught up with the coarse step (Crawlers > Save and catch-up), so the crawlers keep living, eating and dying while unseen. The view keeps no keyframes from a catch-up.
- **Expected cost:** small. The drawing adds three instanced batches (halos, bodies, carried fruit) and O(n) work a frame. The rules cost what 7b measured: 10 starving crawlers add about 37 µs a step and 30 add about 118 µs, at 2.7 steps a second. **Not measured yet:** Jeremy deferred the visible CPU runs (0, 10 and 30 crawlers on a 300-part garden, in each state, as in step 6a). The script is in the session notes (`step7c-crawlers-on-screen/cpu7c.ps1`). Until it runs, this split rests on the code, not on numbers.

## Time model

Implemented in step 1.

- **Wall-clock driven.** Growth advances by real elapsed time, not frames.
- **Low-power idle.** When nothing is being touched or moving, rendering drops to the idle frame rate.
- **Catch-up on return.** The save stores when the garden was last seen; on launch the elapsed time is simulated, capped at **12 hours** (`Tuning.CatchUpCapSeconds`; Jeremy, Dec 10, after the beta: was 72 h, and a long catch-up froze a tester's window for seconds with no sign of why). It runs a slice each physics tick, at most 8 ms of real time (`Tuning.CatchUpBudgetSeconds`; `Garden.BeginCatchUp`, `ContinueCatchUp`, `EndCatchUp`), the same steps as all at once. Meanwhile nothing else steps the garden, every click falls through, and the core wears a ring that fills clockwise with the time grown, "Catching up" under it; the away note follows once it's done. A spell away that ends while one is still being caught up joins it, the two together still capped. Saved mid-way, the time not yet grown counts as not yet seen. The playtest log notes each one ("Caught up: 12h in 3.1 s"), to measure the cost on testers' machines. Time hidden behind a lock screen or full-screen app is caught up the same way when the garden shows again. So is time the computer slept with the garden showing: a jump of over a minute in the clock between two visibility checks counts as time away, caught up on waking (or folded into the hidden spell, when it wakes to the lock screen). (Playtest 2: a night asleep was lost.)
- **Absence never hurts.** Catch-up can't destroy nodes (bar a wildflower whose own life cycle ends it, such as Ember; see Wildflowers); the worst case is an overloaded garden running low, which the player fixes by pruning.
- **While you were away** (step 4): on return, a short note says what changed (new growth, power dips, and in step 5 Bloomlings bloomed, new wildflowers, Hub points and burned-out Embers), drawn from the tracking and the Almanac. The old "unlocks reached" went with the unlock track; since 5b it lists shaping tools gained from the garden's size.

## Growth and pruning

Once it has a grove, the garden grows passively until it fills its capacity; attentive players prune passive growth to make room and place buds where they want.

- **Passive growth** is random: it's wherever growth blobs land (see Economy, Blobs), with no check on power. Passive growth that drains the garden is the player's to prune. Once a garden has a grove, passive buds can be groves too; a garden with none grows nothing passively.
- **Manual buds** cost nothing. The cost is attention. The player picks the type (stem, generator, lab or grove) and the spot, and a bud starts there at once: the same silhouette inside its parent as a passive bud, holding its link and cap slot from the start. A part forms one bud at a time; a fruit forming there gives way to the player's bud. While a bud forms on a part, its kind's button in the part's toolbar keeps its colour and is ringed by a pulsing outline. When every link of a part is taken, a note over its bud buttons says so ("3/3 Connections Used"); prune stays beside it.
- **Cancel or change a bud** (Jeremy, Nov 3): while a bud forms on a part (passive or planted), its kind's toolbar button cancels it (its growth is lost, its link and slots free again) and another kind's button changes it to that kind, starting over as a new bud (it may grow wild again). Either takes a second tap of the same button: the first shows a hint over the toolbar ("Tap again to cancel", "Tap again to switch types"), which goes with the toolbar or another pick. A change needs room for the new kind, counting the old bud's room as free (`Garden.CancelBud`, `ChangeBud`).
- **Buds grow on their own.** Every node bud, passive or manual, grows slowly by itself, at a fixed rate scaled by its parent's fill, so buds on dim branches grow slower: about 2 minutes from speck to emergence at full fill (`Tuning.BudSelfGrowSeconds`, a draft), and none at all on an empty part. Growth blobs still speed a bud up and are absorbed at 100% as before (at full fill one blob is worth about 4 s of growing alone). Passive and manual buds differ only in how they start: a passive bud from a growth blob, a manual one from the player. Fruit never grows on its own, only from growth blobs, so groves keep their purpose.
- **Tuning the self-growth rate:** fast enough that a new player's first grove emerges within the opening minutes, slow enough that a grove-fed bud is noticeably faster. At the draft rate an ordinary bud takes about 2 minutes, and a bud beside a grove under one. **The first grove is faster:** while the garden has no grove (a new garden, or one that pruned its last), a grove bud grows four times as fast (`Tuning.FirstGroveSpeed`), so a new garden's first grove, planted at once, is out in about half a minute rather than two minutes of nothing happening (Jeremy, balance pass, Oct 29).
- **Pruning** frees capacity. A full garden can only grow where the player has cut.
- **Wildflowers** are not chosen: a new bud, planted or passive, may grow wild by chance (see Wildflowers). Pruning one frees its slot, and a later bud may roll a different kind in a different place.

**Pruning gives nothing back.** Its rewards are built in: it frees stem and generator capacity for deliberate growth, lowers power upkeep, reshapes the garden, and lets a new bud roll for a wildflower. With no return, passive growth can't be farmed. The cut itself must feel satisfying: every link in the pruned branch is cut, and its loose parts drift off as the plant's push (and their own) sends them away, fading out from the moment of the cut over a few seconds (`Tuning.CutFadeSeconds`, 5 s).

**Undo and passive growth.** Growth doesn't wait for an undo (Jeremy, Nov 1: the old freeze, no new passive buds anywhere while a prune could be undone, stalled all growth while he rerolled wildflowers). A bud or fruit, passive or planted, that takes the room a prune freed ends the chance to undo it.

Settled Oct 29 (Jeremy, step 3e), ruled out for manual planting:
- **No mote store or spending:** manual buds stay free; attention is the cost.
- **Not passive growth only:** the player keeps planting by hand.
- **The plant doesn't grow its own first grove,** and **the core makes no motes:** a grove can always be planted, and grows on its own like any bud.

## Tending commands

The player has eight basic commands.

1. **New sprout:** choose a basic node type and start a bud of it at a chosen spot; it forms and emerges on its own (see Growth and pruning). A part with room only for its parent's link (a generator, grove or lab) offers no buds in its toolbar, only prune.
2. **Prune:** remove any node and all of its children. No preview; undo restores the last prune only, within about 30 seconds (to be tuned). (Nov 3, Jeremy's playtest: undo is switched off for the player, `Tuning.UndoPruneOn`; the rules keep it.) With no undo, pruning asks first (Jeremy, Nov 7): the first tap shows "Tap again to prune 12 parts" (the part and every part on it, fruit left out) over the toolbar, as a forming bud's cancel does; the second prunes.
3. **Place a shaping tool** (Gravity Pot, Trellis, Gravity Well, Sway Controller) in build mode: a subtle overlay, placed, moved and turned anywhere (see Shaping the garden).
4. **Connect a node to a Gravity Pot or Trellis** in build mode, by dragging the node onto it: in a pot it moves to the pot and locks there, and the nodes linked to it (its parent and what grows straight out of it) are pushed gently in the pot's facing direction; on a trellis it's held on the trellis's line.
5. **Select evolution:** on a growing Bloomling, a radial menu of 3 random evolutions (see Progression).
6. **Zoom** in or out.
7. **Display mode:** Active (full opacity, controls visible, clickable, the default), Ambient (faded and click-through, except the core: it brightens and is ringed under the pointer, and a tap wakes the garden to Active with the core's menu open), or Minimised (hidden, to the tray: the widget has no taskbar button, Jeremy, Nov 3). Ambient and Minimise are slots in the core's menu; a hotkey toggles Active and Ambient, and brings a minimised garden back.
8. **Drag:** click and drag any node to tug the plant around on a spring. Purely tactile, no economy effect.

Undo covers only the most recent prune, and only while its room is still free: passive growth may take it (see Growth and pruning).

## Shaping the garden

Players keep a mature garden compact and give it form through zoom and shaping tools.

**Special views** (Jeremy, Nov 3): two switches draw over the plant, one at a time (on the Garden card since Dec 3, in or out of build mode, ending as the card closes; until then on the shaping bar, in build mode only): **Power**, each part's fill on a fixed scale (red empty, yellow half, green full, teal past full), and **Blob paths**, a line per blob kind (genes, growth, buffs) along each link, its colour's strength the share of that kind's busiest link (`Garden.Traffic`, by link and kind, counted only while the view is on, each blob step counting for `Tuning.TrafficSeconds`, the last 10 s of growth, then dropping out; drawn with a quadratic ease, so light traffic fades). While Blob paths is on (the power view keeps the plant as it is), the plant is a faded grey ghost under it (its parts and stems grey at a quarter opacity; no halos, fruit, link counts, blobs or flashes), and the path lines have a dark edge, so only the view's colours stand out. They help place labs and see where power runs short. On the bar's left, the **move handle** (four arrows, Nov 3): dragging it moves the whole garden at once, its shaping tools and the bar with it. Resizing (Size, or Ambient's own) works round the screen corner nearest the core (Jeremy, Nov 9, replacing Nov 3's tool anchors): that corner stays put and every distance from it grows or shrinks by the size's change, the core's, every part's and every shaping tool's alike, so the plant keeps its shape and its corner; growing, whatever would end up past the screen's edges is pulled back inside (`Garden.Rescale`).

- **Zoom:** the player can zoom the garden in or out.
- **Gravity Pots:** a node connected to a pot moves to it and locks in place; the nodes linked to it (its parent and what grows straight out of it) are pushed subtly in the pot's facing direction, and the rest of the plant follows them.
- Long branches can still spill back over, so a large garden may need several pots.
- Passive growth respects pots, so a direction set once keeps shaping the garden.
- Shaping tools are purely about shape, with no economy effect.

**Three shaping tools** (step 3a, done; since 5b they come with garden size, the highest number of main nodes ever reached, not gene thresholds: see Progression). They're overlays, not graph nodes, so they take no node slot and count against no cap but their own. The rules are in `godot/src/Core/Shaping.cs` and `Garden.cs` (Shaping), their strengths in `Tuning` (Shaping).

| Tool | What it does | Holds | Unlocks |
| --- | --- | --- | --- |
| Gravity Pot | The node dropped on it moves to the pot and is locked there; the pot is drawn over the plant as a flower pot the node sits in up to its middle: a rim straight across the node's middle and a round bowl just bigger than the node, on the side away from the way it faces. Only the main nodes linked to it (its parent, and those growing straight out of it) are pushed gently the way the pot faces; nodes further out just follow them through their links. New buds on the potted node head that way too | One node (dropping another swaps it) | 1 from the start, a second at 25 main nodes, +1 at 60, 100, then every 50 |
| Trellis | A straight line between two posts. The nodes dropped on it are held on the line but slide along it, so the plant's own push spaces them out, like an espalier wire | Any number | 1 at 15 main nodes, a second at 35 |
| Gravity Well | Pulls every node towards it, the core and fruit too, alike whatever their weight, like gravity. A free plant drifts to the well and settles round it; to keep the plant where it is, put its core in a pot, and it hangs towards the well instead. With two or more, each node feels only its nearest well (Jeremy, Nov 3), so a potted plant's branches lean each to their own; a free plant mostly settles round one | Nothing | 1 at 40 main nodes, a second at 100, a third at 150 (for later) |
| Sway Controller | Placed anywhere, it sets how much the wind sways the whole plant (Jeremy, Nov 3): a dial whose knob runs over the top, from its left end (no sway) through straight up (the usual) to its right end (three times as much, `Tuning.SwayMax`), the setting shown under it ("×1.5"). Several would multiply. Seen in build mode only, like the well; its blade of grass sways as much as it says | Nothing | 1 at 60 main nodes |

Fruit is never tied or pushed by a pot: it follows its node (a well pulls it along with everything else). A pruned node lets go of its tool; undoing the prune ties it again if the tool is still there (and a pot still free). Pruning or removing never refunds or costs anything.

**Build mode** is where the garden is arranged: the core menu's Build switch (or Ctrl+B with the garden focused) in Active mode; Build again, Done, Escape or leaving Active ends it.
- A dark, opaque disc fades in round the plant and its tools, catching every click on it, so arranging never clicks through to the desktop.
- A bar above the disc holds the three tools (each with how many more the caps allow, greyed, with the garden size that brings it, until then) and Done. Pressing a tool takes a new one off the bar and carries it until let go; a tap sets it down just under the bar.
- Drag a tool's body to move it, a pot's knob (just beyond its node) to turn it, a trellis's end posts to swing and stretch it. A potted node is locked, so dragging it moves its pot, in build mode or out (a tap still opens the node's toolbar). Handles come before nodes under the pointer, since a pot's knob sits where its branch grows. Tapping a tool opens a small toolbar with Remove; dragging a tool back onto the bar also puts it away.
- Dragging a node and letting go over a pot or trellis ties it there, and an empty pot let go over a node plants it. A tied node's toolbar gains Unhook.
- Each node that can have 2 or more links shows its links used against its most, "used/most" (a forming bud counts, as it holds one): white at 1/N (only its parent), yellow in between, red when full (N/N). So the player sees at a glance where there's room to bud (Jeremy, Oct 29).

**How they show.** A pale moonlight blue, no role's hue, in the parts' outline look (dark edge, crisp outline, dark fill): trellises and wells under the plant, pots over it. Each moves gently: chevrons rise past a holding pot's node, rings draw slowly in to a well. Faint while tending in Active mode (the pointer passes through them), where the well and a pot's chevrons are hidden altogether (the well keeps pulling), full in build mode, hidden in Ambient and Minimised. Saved with the garden, with what they hold (save version 7).

Settled Oct 29 (Jeremy):
- **Build mode is the gardening mode** from Jeremy's todo (the opaque radius for arranging the plant and its guides).
- **Passive growth carries on** while arranging; nothing pauses.
- **The backdrop may grow to fill the screen** round a very large plant and its tools.
- Outside build mode the tools stay inert, except that dragging a potted node moves its pot.

## Node roster

Nodes come in two tiers. Main nodes are called **stems** (the structure) and **flowers** (everything else: generators, groves, labs and wildflowers); they can be grown and pruned. **Fruits** grow on stems and flowers and add minor or enhancing effects. Most flowers have 1 link and end a branch; Amplifier, Resistor and Twin Star have 2 links and sit inline, continuing a branch.

| Group | Nodes | How they appear |
| --- | --- | --- |
| Fixed | Core | Always present, can't be pruned |
| Plantable | Stem, Generator (yellow), Grove (orange), Lab (purple) | Passive growth or manual buds; the first grove only by a manual bud |
| Wildflowers | 15 kinds (see Wildflowers) | Any new bud, planted or passive, can grow wild, within the wildflower limit; a bloomed Bloomling becomes one |
| Bloomling | Bloomling | Planted by hand from the toolbar, never passive (see Progression) |
| Hub | Hub | Planted by hand, one at a time; not a wildflower (see Progression) |
| Fruits | Leaf on stems and each flower's own fruit set | Grown by growth blobs |

Each flower type has its own set of fruits, all grown by growth blobs. Leaves on stems cut the stem's power upkeep; generator, grove and lab fruits raise their flower's efficiency (see Economy).

## Wildflowers

A new bud can turn into a special kind. That is **wild growth**, and the results are **wildflowers**. They are quirks, not upgrades: each trades something for something, and the player prunes what they don't want. (Settled Oct 30, step 5; slots, effects and fruit revised the same day by Jeremy's addendum. Every number here is a placeholder for playtesting.)

- **Any new bud can grow wild**, planted or passive. The chance is the same however many wildflower slots are free, and can differ by how the bud started: `PassiveWildChance` for a passive bud, `PlantedWildChance` for a planted one, both 25% (Jeremy, Nov 3; they were 5% and 4% per free slot). It is zero when no slot is free. The roll is made when the bud starts.
- **One total limit**, the wildflower limit, raised in the core track and by Bloomlings. A wildflower with a capped base counts as **both** its base type and a wildflower: a Tendril or Big Stem takes a stem slot too, a Pulsar, Twin Star or Ember a generator slot. The Amplifier, the Resistor and the passive-only kinds take only a wildflower slot; groves and labs are uncapped, so the grove and lab kinds do too.
- **No per-kind caps** for now (the data still supports them). The Pulsar Power, Twin Stars and Big Stem evolutions give their boost and their flower (they no longer unlock their kind: every kind grows from the start since Nov 3). A Bloomling's bloom adds +1 to the wildflower limit and +1 to its base type's cap, so its own flower costs nothing.
- **Pruning frees the slot.** A later bud may roll another wildflower, possibly a different kind in a different place.
- **Balance target:** one wildflower slot is worth about 0.65 labs, so each kind should be worth its base plus about that. Upkeep and transfer rate are the fine-tuning dials. Grove kinds are judged by feel (growth is rarely what a garden lacks), and the Amplifier, which scales with the labs beyond it, may well beat the target: it rewards a good shape.
- **Looks:** each kind has its own, more complex, radially symmetric shape. The base node's hue is kept, at most with a subtle shift. Passive-only kinds have no base and are white, and so are the Amplifier and the Resistor, the specialists (Jeremy's review, Oct 30). Shapes echo the base where that works (Pulsar is a 5-pointed star).
- **Unlocked** says when a kind can start to grow wild: every kind from the first wildflower slot since Nov 3 (Jeremy: unlocking the Big Stem, Pulsar and Twin Star by their evolutions was anticlimactic; the core track only adds slots). (They were **Evolution** kinds, unlocked once the matching evolution had been taken.) A bloomed Bloomling always becomes its evolution's own kind.

| Wildflower | Effect | Cost | Grows from | Unlocked | Fruit |
| --- | --- | --- | --- | --- | --- |
| Amplifier | 2 links; a gene or growth blob passing through has a 25% chance to double its value, once per blob (Nov 4: was 50%; on a core link it added about a quarter to the whole garden) | 1 wild | Stem | Start | 1 glow |
| Resistor | 2 links; gene, growth and buff blobs can't path onto it; low transfer | 1 wild | Stem | Start | 1 glow |
| Tendril | 3 links; long link (normal springiness since Nov 3), large store, fast transfer sent twice a step (steadier) | 1 wild, 1 stem | Stem | Start | 3 leaf |
| Big Stem | 4 links | 1 wild, 1 stem | Stem | Start | 2 leaf |
| Pulsar | About 2× a generator's power (20 a second; Nov 4: was 21, then 19); makes power up to 150% of its store, sending nothing, then sends 50% of its store at once | 1 wild, 1 generator | Generator | Start | 2 burr |
| Twin Star | 2 links; a little more than a generator's power (14 a second; Nov 4: was 12) | 1 wild, 1 generator | Generator | Start | 2 berry |
| Ember | 3× a generator's power at first (36 a second; Nov 4: was 30); what it can hold falls to nothing over 24 h, then it burns out | 1 wild, 1 generator | Generator | Start | None |
| Orchard (was Lumber Grove; renamed Dec 10) | A 0.2 growth blob every 2.8 s (Dec 10: was 3.5 s, to make up its fewer Berries; a grove: 0.1 every 3 s) | 1 wild | Grove | Start | 2 Berries (Dec 10: was 5 wood) |
| Seed Pod | 20 growth blobs of 0.2 every minute | 1 wild | Grove | Start | 3 berry |
| Wild Lab | A 2-gene blob every 6 s (a lab: 1 every 5 s) | 1 wild | Lab | Start | 6 research |
| Lichen | A 2-gene blob every 6 s; 4 leaves bring its upkeep to 0; sends no power on (but what it holds past full as a charge ends spills on at 15 a second: playtest 3, Jeremy, Dec 12) | 1 wild | Lab | Start | 4 leaf |
| Buffer | A buff blob every 4 s (Nov 4: was 5 s): the first part on its way that uses a buff (the core, generators, labs, groves and their wild kinds) and has none, or under 5 s of one left, is buffed and uses it up (Jeremy, Nov 4; it used to buff every such part it passed. The aim: kept fed, it holds about 6 parts buffed, worth about 3 labs, for a drain of about 1 lab's, 5 a second since Nov 4): 50% more (150% of its output) for 30 s; reaches 6 links (Nov 4: was 5) | 1 wild | Passive only | Start | 2 glow |
| Comet Bloom | Active 10 minutes: every gene and growth blob is worth double and buffs last twice as long; then dormant, fading over 6 h, and withers | 1 wild | Passive only | Start | 2 glow |
| Moonflower | Buds within 5 links twice as likely to grow wild; wildflowers within 5 links that use a boost (as a buff: the generator, grove and lab kinds) make 25% more, and a Buffer sends 25% more buff motes (Dec 5) (their card shows its mark) | 1 wild | Passive only | Start | 3 glow |
| Shrine (Dec 10, 7g design) | Crawlers within 3 links earn 50% more wisdom (the best Shrine in range applies, no stacking); upkeep 8 | 1 wild | Home | Start | 1 Berry |
| Wild Home (Dec 10, 7g design; working name) | 5 Berries, upkeep 16: more fruit on one node for more power | 1 wild | Home | Start | 5 Berries |
| ~~Nebula Bloom~~ | Retired Nov 3: no longer grows (one in an older garden keeps working) | | | | |

**Numbers** (Jeremy's table, Nov 3; in `WildFlowers.cs` as data). Store, power made (+) or upkeep (−) a second, power weight, transfer a second: Amplifier 150, −12, 1.1, 20; Resistor 150, −6, 1.1, 10; Tendril 300, −6, 1.1, 60; Big Stem 250, −6, 1.1, 25; Pulsar 200, +20 (Nov 3: the table's 24 made it more than twice a generator, as it works at full output past full; Nov 4: 21 to 19, as it never dips below full while a generator slows as it fills, then 20 after the balance test), 0.9, bursts; Twin Star 200, +14 (Nov 4: was 12), 1.3 (Nov 4: was 1.1), 42; Ember 200, +36 (Nov 4: was 30), 1.3 (Nov 4: was 1), 54; Lumber Grove 300, −7, 1, 15; Seed Pod 400, −5, 1, 15; Wild Lab 300, −12, 1, 15; Lichen 150, −6, 1, 0; Buffer 150, −5 (Nov 4: was −10, to sit further from the generators), 1, 15; Comet Bloom 200, −6, 1, 15; Moonflower 400, −10, 1, 15. The basic kinds are unchanged: core 800, +24, 1.5, 44; stem 150, −3, 1.1, 30; generator 200, +12, 1.3 (Nov 4: was 1), 26; lab 200, −6, 1, 15; grove 200, −4, 1, 15; fruit 100. A blob's **value** (`NodeSpec.BlobValue`) is what it carries against a basic one: 0.2 growth or 2 genes is a value of 2. The Amplifier now doubles a blob's value instead of making a second blob (a triple with its Hub milestone).

**Fruit:** every fruit gives +10% to its parent's main effect (burr, research, berry, and **wood**, which gains a crawler use later; Dec 4: wood becomes the orange **Berries**, the crawlers' food, and the grove's berry is renamed **Watts**, see Crawlers), except leaves (−25% upkeep each) and **glow**, a white fruit that grows like any other and launches buff blobs like a small Buffer (a quarter of its rate; buffs don't stack).

The Comet Bloom (Nov 3) pays in its first 10 minutes; an attentive player prunes it once it's dormant, for the slot, as with a fading Ember.

Home leaves the pool: crawlers bring their own home node (step 7). (Dec 10, 7g design: the Home comes back with two wild variants, the Shrine and the Wild Home; see Crawlers, Decided in the 7g design.) The Hub is no longer a rare; it is planted (see Progression). Resistor, Amplifier and Buffer are the grey/white specialists in the visual language, the garden's modifiers of flow and output now that spells are cut.

Ember and Comet Bloom end themselves, the one exception to "never destroys anything" (decided Oct 30): only a wildflower's own life cycle ends it, never neglect; its slot is freed and the away note says so. An Ember rewards attention: pruned once it falls below a plain generator, around day 1.5, it averaged about 1.5 generators, and its slot is free for what grows next; neglected, it just fades out.

**Built in 5d** (where its numbers differ from the Nov 3 table above, the table holds) (Oct 30; the rules in `godot/src/Core/WildFlowers.cs` and `Garden.cs` (Wildflowers), every number a first pass in `Tuning`, Wildflowers). Details settled in the build, for Jeremy to review:
- **The roll.** A bud's basic kind is rolled first, as before (so it still needs room under its own cap), then whether it grows wild. With no free slot no dice are thrown, so a garden without slots grows exactly as it did. If it does grow wild, its kind is picked among the kinds that can stand in for its basic kind, plus the passive-only kinds for a passive bud; a planted bud never becomes a passive-only kind. For a passive bud the pick is weighted toward its base's own kinds (decided Oct 30, built in 5c; first built evenly, which made a grove bud a passive-only kind two times in three): when both groups have kinds that can grow, a passive bud picks among its base's own kinds two times in three (`Tuning.PassiveBaseShare`) and among the passive-only kinds the rest, alike within each group. A wild bud forms as its own silhouette from the start, so the player sees what's coming. The forming bud's toolbar button still pulses for its base kind. (So an Amplifier or Resistor can't appear while the stem cap is full: accepted.)
- **Slots.** A wildflower and a wild bud each hold their slots (and their base's where they take one); undoing a prune needs them back. The garden card counts a Tendril or Big Stem among its stems, a Pulsar, Twin Star or Ember among its generators. `Garden.UnlockWild(kind)` adds an Evolution kind to the pool (5c calls it as the evolution blooms); `Garden.WildCaps` holds per-kind caps, none set.
- **Amplifier:** each Amplifier a gene or growth blob passes doubles it a quarter of the time (`AmplifyChance`), at most once a blob, so blobs stay whole genes and chains don't compound: a 25% chance to double (Jeremy's wording, Oct 31, replacing "50% larger"; 50% until Nov 4, when the balance test found it the best wildflower by far: Jeremy is fine with it staying best in slot, as it's tricky to place and doesn't stack). (Since Nov 3 it doubles the blob's value rather than sending a second blob.)
- **Resistor:** never one of a blob's choices of where to go next, from either side, so no hop is wasted; a blob with nowhere else to go ends. The garden card's gene reach counts this exactly; its gene rate also counts an Amplifier's doubling (or tripling) where a blob passes one, and an active Comet Bloom's 2×, as deliveries do (Jeremy, Nov 7). At the base of a lab-free branch it keeps gene blobs from wandering in; labs and passive growth beyond it are cut off. It sends power on at 6 a second (a stem 30).
- **Buffer:** 900 buff blobs an hour (one every 4 s; Nov 4: was 720, and 240 before that), white; a glow fruit 60. A buff blob wanders like the others for 6 links (9 once past an Amplifier; Nov 4: was 5) and a glow's starts on the part it hangs from; the first part on its way that uses a buff and has none, or under 5 s left, takes it (it's used up) and makes 50% more power and blobs for the next 30 s. A buffed power maker also sends power on 50% faster, so it can send what it makes (Jeremy, Nov 7; a Moonflower's light on a wild generator raises its transfer as much as its power too; Best Generation and Burr fruit raise the power alone, on purpose). Its drain is 5 a second (Nov 4: was 10). The balance test (Wildflowers, Balance test) counts the power its buffed generators make.
- **Tendril:** its links, to its parent and to its own branches, 2.5 times as long (0.3 as springy until Nov 3, normal since); holds 600 (a stem 150), sends on at 20 (a stem 30). **Big Stem:** 4 links, transfer 15. **Twin Star:** 9.6 a second, 2 links.
- **Pulsar:** makes 18 a second until it holds 150% of its store (swelling past full as it goes), then sends half of it at once (Nov 3; first built as a hidden charge released every 20 s, then a burst at full). Meanwhile it counts as full, so no neighbour sends it power.
- **Ember:** 24 a second at first, falling in a straight line to 0 over 3 days, drawn darker as it goes; it burns out at 0. **Comet Bloom:** 3,840 blobs as it appears (1,440 gene and 2,400 growth blobs, mixed as a lab's and a grove's are), a wider, brighter halo, withers after a day. An ending leaves like a prune (the part drifts off and fades) but isn't one: nothing to undo, not counted as pruned. The part's card counts down ("Burns out in: 2d 4h").
- **Lumber Grove:** 2,400 growth blobs an hour at 6 upkeep. **Seed Pod:** 1,800 an hour, leaving 60 at once (every 2 minutes at full fill). **Wild Lab:** 720 gene blobs an hour and 5 research each counting double. **Lichen:** 576 gene blobs an hour at upkeep 3.
- **Moonflower:** each within 5 links of a bud's part makes the chance twice as high (`MoonflowerBoost` 1, adding up); wildflowers within 5 links of one that take buffs (the generator, grove and lab kinds; not the other passive-only kinds) make 25% more (`MoonlitBonus`, not stacking). **The Buffer too** (Jeremy, Dec 5): a lit Buffer sends 25% more buff motes.
- **Nebula Bloom:** `NebulaReach` (5) and `NebulaFill` (2), inert in 5d, read by 5c's Bloomlings (see Built in 5c).
- **Discovery:** a kind is discovered the first time it grows (`Tracking.Discovered`, with the age). A wildflower's discovery is the journal's moment ("Wildflower discovered: Tendril", in a pale gold) in place of "First tendril emerged"; an ending is one too ("An Ember burned out"). The **Codex** tab lists the discovered kinds under Parts, Wildflowers and Fruit, in the order found, each with when ("Found day 2, 14:03") and its Effect line (a wildflower's quirk after it). (5c, Jeremy, Oct 31: each kind is a card, two to a row, with its shape and name in its hue, the description, then when it was found.) A save from before 5d counts what it grew as found at its start.
- **Part cards:** a wildflower's quirk under its name (what it trades, and the base slot it takes); Growth or Genes by what it sends.
- **Away note:** the basic parts grown as before (fruit apart since Nov 3: "12 new parts grew: 8 stems and 4 groves.", then "30 fruits grew."), then "Wildflowers grew: an Ember and 2 Tendrils.", each discovery on a line of its own in the pale gold ("Wildflower discovered: Ember (see the Codex)."), then "An Ember burned out." These moments aren't repeated among the three listed.
- **Looks** (revised after Jeremy's review of the first sheet): Amplifier a white plus, Resistor a white minus, Tendril a Big Stem's lobed disc with three bumps, Big Stem four lobes, Pulsar a five-pointed star, Twin Star two pentagons, Ember five flame petals, Lumber Grove two squares (an eight-pointed star; "ok, not the best"), Seed Pod a plain oval, Wild Lab two triangles, Lichen a scalloped hexagon at a stem's size, Buffer a solid eight-pointed burst (its glow fruit too), Comet Bloom a white six-toothed gear (the Resistor's first shape, kept as an idea), Moonflower six petals, Nebula Bloom three curling arms (the Tendril's first shape). They come from one atlas texture, drawn in a batch of its own per layer, so every wildflower together costs one draw call for the parts and one for their buds. Hues are the base's, shifted a little; the passive-only kinds are white. Glow is a small white burst, wood a brown diamond.
- **Save:** still version 9 (not shipped to players), with optional fields: each part's life and charge, the Evolution kinds unlocked, any per-kind caps, the discoveries and the endings.

### Balance test (Nov 4)

`BalanceTests` (run by hand: `BALANCE=1 dotnet test -c Release --filter-method "*HandBuiltSweep*"`, or `*HandBuiltWild*` with `BALANCE_STAGE=stems,generators,core links,groves` for one stage) puts each wildflower into the best garden it can find at a stage, against the best with none: no Bloomlings, no Hub, a grove kept, every part's fruit out. Each garden settles an hour and is measured an hour (genes reaching the core); none may overload (buffed generators count). The search: 30-odd starting gardens built by rule (10-12 stems, 2-4 generators, even or lopsided), the wildflower tried in every placement, the search run from the best three; the baseline gets every wildflower's garden without it too. A stage is the pacing run's typical unlocks for the day with a stem more, a generator more and both, averaged (one stage alone is knife-edge: a link or a few power short of a lab).

| Average vs none | Day 1 (12/4) | Day 2 (16/6) | Day 3 (19/8) |
|---|---|---|---|
| Lichen | +9% | +9% | +6% |
| Buffer | +8% | +9% | +6% |
| Amplifier | +6% | +8% | +7% |
| Wild Lab | +5% | +8% | +6% |
| Pulsar | +5% | +6% | +4% |
| Ember | +6% | +5% | +4% |
| Twin Star | +2% | +5% | +3% |
| Big Stem | +2% | +5% | +2% |
| Tendril | +1% | +1% | 0% |

Before the last changes (Pulsar 20, Ember 36, Twin Star 14, all a little higher now). Jeremy, Nov 4: **balanced enough.** Big Stem is left as is: its extra link pays only with spare power, which real gardens have more often than these tight ones; Tendril is a utility pick. Findings along the way: the best garden is a balanced tree (each core link a side of stems forking evenly, generators one to a small branch beside a lab, the grove at a far tip); a lab on a core link costs about 30% (it halves the way in); and genes grow slowly with unlocks before the Hub (day 1 to 3: stems +58%, generators ×2, genes +12%), as gene motes wander and only two core links take them in.


## Progression

Nothing resets: every upgrade applies immediately and permanently. Step 5 (Oct 30) replaced the automatic week-long unlock track with **spending**. Every number below is a placeholder for playtesting.

| Upgrade type | Example | Where it lives |
| --- | --- | --- |
| Linear / numeric | +1 stem cap, +1 generator cap, wildflower limit | The three gene tracks in the Expansions panel |
| Mechanic change / unlock / bundled change | Core power ×1.5, Big Stem unlocked, labs ×1.5 genes at ×1.5 upkeep | Bloomlings: evolutions |
| Shaping tools | Gravity Pot, Trellis, Gravity Well, Sway Controller | Garden size |
| Per-kind boosts | +20% (basic) or +30% (wild) to a kind's main effect, milestones | The Hub's points |

*History:* through step 4, genes reaching the core raised caps automatically along one fixed track of about a week (nine thresholds up to 330,000 genes), with only about 55-70k genes a day arriving from day 2, since 40-60% of blobs reach the core by day 3.

### Upgrade tracks (5b)

**Genes are spent.** Labs' gene blobs still end at the core, which adds them to the garden's gene balance. (5a: `Garden.GeneBalance`, beside `Garden.Genes`, the genes earned over the garden's life, which never drop; spending takes from the balance alone. 5b replaced the old unlock track, which counted genes earned.) The core menu's **Expansions** slot opens a panel with three columns (Stems, Generators, Core), each showing **only its next upgrade and its cost**. An affordable upgrade rings the core and dots the Expansions slot (see Alerts, under Information display). A new garden starts with the core at 1 link, 4 stems, 1 generator, no Bloomling slot and 1 Gravity Pot (the starting slot dropped in the balance pass, Nov 1: a holdover from testing).

- **Stems (+1 cap each):** 100, 150, 250, 450, 750, 1,150, 6,000, 8,000, 10,000, 12,000, 14,000, 16,500, 19,000, 22,000, 25,000, 28,000, 31,200, 38,200, 46,250, 55,400, 65,750, 77,350, 90,300, 104,650, 120,450, 137,800, 156,750, 177,400, 199,800, 224,000, 250,100, 278,150, 308,250, 340,450, 374,800, 411,400, 450,300, 491,600, 535,350, 581,600, 630,450, 681,950, 735,000 (43 upgrades, to 47 stems). Jeremy, Nov 9, after playtest 2 (23 upgrades on day 1, in 18 hours): the first six kept for the opening, then 7-16 dearer (they were 3,000 … 20,100, 25,200), the rest as Nov 4's with one more at the end. Nov 4: the first 13 as Nov 1's, then dearer, to 681,950 from 508,050.
- **Generators (+1 cap each):** 1,000, 2,000, 17,000, 31,000, 50,000, 76,000, 131,000, 209,000, 313,000, 448,000, 616,000, 823,000, 1,070,000, 1,471,000, then on to 6,929,000 (Nov 9: rescaled with the dearer stems, each keeping its ratio to the stem bought beside it; before that Jeremy's eased 1,000, 2,000, 10,000, 20,000, 32,000, 62,000, 110,000 … 6,406,000; 43 upgrades, to 44 generators). Jeremy, Nov 8, after playtest 2: generators felt cheap in both a power-surplus and a power-short build (the next one always under an hour's genes away), so from the third each eases up to about twice the stem a garden buys beside it by the sixth, at 3 stems a generator (it was 0.56–0.95× from the fifth). Was Nov 4's 1,000, 2,000, 8,000, 11,000, 15,000, 20,000, 31,000, 55,000 … 2,912,000, and Nov 1's 1,000, 2,000, 3,000, 5,000, 9,000 … 2,515,000. In the 7-day pacing run, paired (16 seeds, wild kinds, offers and picks on their own dice, so both runs see the same ones) against Nov 4's: genes by day 5 unchanged (medium 396k, 395k before); by day 7 medium 583k (was 684k, −15%; per seed 0.55–1.16×, better in 5 of 16), best 670k (824k, −19%; better in 2 of 16); the Hub mean day 6.2 and 6.4 (6.0, 5.7), not reached by day 7 in 1 and 2 of 16 gardens. (Run before the Nov 9 rescale with the dearer stems.) The best player then runs overloaded 13–21 hours a day on days 3–6: it doesn't save up for a generator (to fix in the sim). Unpaired 8-seed runs first tried twice the stem from the third and 1.5 times; they were too noisy to rank. The full lists are in `Tuning` (Research).
- **Core**, in order:

(Jeremy, Nov 9: the first three, which bring in a wildflower, a core link and a Bloomling one after another for a new player, stay as they were; the ramp starts after them.)

| Upgrade | Cost |
| --- | --- |
| Wildflower limit +1 | 1,500 |
| Core link +1 | 2,500 |
| Bloomling slot +1 | 3,500 |
| Wildflower limit +1 | 8,000 (Nov 9: was 6,000) |
| Bloomling slot +1 | 14,000 (was 10,000) |
| Wildflower limit +1 | 22,000 (was 16,000) |
| Bloomling slot +1 | 34,000 (was 31,000) |
| Wildflower limit +1 | 48,000 (was 46,000) |
| Hub | 56,000 (Nov 4: was 66,000) |
| Bloomling slot +1, then wildflower limit +1, by turns (the Home Node after 250,000: see Crawlers) | 138,000, 250,000, then after the Home Node's 300,000: 431,000, 572,000, 723,000, 884,000, 1,055,000, 1,236,000, 1,427,000, 1,628,000, 1,839,000, then each step 10,000 wider than the last, to 9,452,000 (Jeremy, Dec 16: the step after the Home Node +131,000, then +141,000, +151,000 … as before; was 682,000, 823,000 … 9,703,000, a jump of 382,000 after the Home Node) |

Pacing run, Nov 4 (best player): with Bloomling 3 at 29,000 and Wildflower 4 at 40,000, five of eight gardens sank between days 5 and 7 (labs 1-9% full), most with a third Bloomling (90,000 power to bloom) still filling: a Bloomling drains its neighbours and every part works by its fill, so the garden can spiral down. Reverted; the Bloomling drain is on Jeremy's list. Jeremy, Nov 4 (activity pacing): stems 7-14 and generators 3-5 dearer so day 1 ends at about 10 stems, 3 generators and the core link (was 12 and 4), and the Hub 56,000 so it's out at about the end of day 5 (was day 6.3); costs from day 5 on unchanged. Jeremy's balance pass (Nov 1) set these: the core link and the first Bloomling slot early, the Hub ninth (172,500 genes to it since the Hub went to 56,000, Nov 4; 182,500 before), then 34 Bloomling slots and wildflower limits by turns (43 upgrades in all). Third and later core links come only from evolutions (Second Path). Groves and labs stay uncapped, limited by free links and power upkeep.

**Built in 5b** (`Garden.Buy`, `Garden.Next`; the costs are data in `Tuning`, Research). Buying spends the balance and raises the cap at once; the core ripples in the genes' purple. The wildflower limit, Bloomling slots and the Hub were counters in `Capacity` until 5c, 5d and the Hub's step give them mechanics (5d gave the wildflower limit its, 5c the Bloomling slots theirs, the Hub's step the Hub its). The levels bought go in the save, still version 9 (5a's v9 shipped on master, and the new field is optional): a 5a save, which has none, keeps its caps and reads them as the stem and generator upgrades bought (a second core link as the core track bought up to it). The Expansions panel is a window like the Almanac's (its header dragged, ✕ or the slot to close): the balance in its header ("1,600 genes"), then a card per track in its role's hue (stems green, generators yellow, the core a light neutral grey, Jeremy's pick), each with a glyph of its part (a stem's node and links, a generator's pentagon, the ringed core) and only the next upgrade ("+1 stem", "Unlock wildflowers" then "+1 max wildflowers" (Jeremy, Dec 1), "+1 core link", "Unlock Bloomlings" then "+1 max Bloomlings" (Dec 1), "Hub"; the (i) hints for stems and generators read "Increases the maximum number of stems (generators) you can grow."), its cost beside a gene dot, and **Buy**, filled with the hue. While the balance falls short the button is dim and says how many more genes it needs ("300 more"), over a fill in the hue that grows left to right as the balance nears the cost; beside each title an (i) shows, the moment the pointer is on it (no tooltip delay), a hint of what the next upgrade does ("Increases the total number of stems you can add to your garden", "Lets special, rare wildflowers grow instead of normal stems or flowers": `Upgrade.Does`); a card the balance covers glows softly, breathing. A finished track reads "All bought", its glyph ticked. No caps or counts show (Jeremy, Oct 30: the garden card has those). An affordable upgrade's alert came after (see Alerts, under Information display).

All three tracks share one gene income, and the stem and generator tracks will probably need trimming in playtesting.

**Caps on what is held to spend** (Jeremy, playtest 3, Dec 12). Each balance stops growing at a cap:
- **Genes:** the next upgrade of all three tracks added together (`Garden.GeneCap`; a finished track adds nothing).
- **Hub points:** 4 (`Tuning.HubPointCap`; Jeremy, Dec 15; 5 on Dec 13, first 3). At the cap the Hub's pool stops filling at once, and starts again when a point is spent.
- **Wisdom:** the next three skill nodes' costs added together (`Colony.WisdomCap`; 0 once the map is complete).

A balance already over its cap (an older save, or a Hub reset's refund) is kept until spent; it just grows no more. The lifetime totals (`Genes`, `HubGenes`, `WisdomEarned`) and the history still count everything that arrived. The caps apply while away too, and the away note says when one filled: "Genes reached their limit after 2h 10m." (likewise "Hub points reached their limit", "Wisdom reached its limit"), only if it wasn't full as the player left. They show as "x / max" in the headers of the Expansions panel ("1,600 / 4,500 genes"), the Hub panel ("2 / 4 points"), the skill map and the Crawlers window ("Wisdom: 30 / 70"). A full one is drawn in its alert ring's colour (genes `Gene`, the Hub's ink, the Home's ink).

**Shaping tools come from garden size**, counted as the highest number of main nodes (not fruit) ever reached, so pruning never takes a tool away. The save keeps that peak. (5a: it counts the core too, so a new garden is size 1 and its first stem makes 2; `Tracking.MostMainNodes`, exported as `most_main_nodes`.)

| Main nodes reached | Tool |
| --- | --- |
| Start | 1 Gravity Pot |
| 15 | Trellis |
| 25 | Second Gravity Pot |
| 35 | Second Trellis (playtest 3, Jeremy, Dec 13: "some time before 50 nodes") |
| 40 | Gravity Well |
| 60 | Sway Controller |
| 60, 100, then every 50 | +1 Gravity Pot |
| 100, 150 | Second and third Gravity Well |

**Wording, settled in the build (5b):**
- **The build bar:** a tool not yet gained is greyed, its tooltip saying "Trellis: comes at garden size 15 (now 9: the most stems and flowers it has had, the core too)"; one gained says "Another at garden size 60" while more will come.
- **A tool gained** is a journal moment, "Garden size 15: Unlocked the Trellis", "Garden size 25: Unlocked the second Gravity Pot" (Jeremy, Dec 1; it was "Trellis gained at garden size 15"), in the tools' moonlight blue. Live, a short note in that blue says it ("Garden size 15: Unlocked the Trellis. Place it in Tending mode."); after time away, the away note lists it first among the moments.
- **Purchases in the journal:** "Second core link bought" and "Hub bought", in the genes' purple. Stems, generators, wildflower and Bloomling slots bought aren't moments.
- **The totals export** swaps `unlocks_reached` for `upgrades_bought`, with `stems_bought`, `generators_bought` and `core_bought`.
- The garden card's lines are under Information display.

**Pacing assumption.** The timings assume a smart player actively tending (see Vision and pillars). The pacing simulation scripts one: it watches the first hour (a check-in every minute), then checks in every two hours while awake; it plants the first grove and lab at once, keeps labs within four links of the core (further out, most of their gene blobs wander off), fills the stem cap nearest the core and the generator cap where the plant is hungriest, keeps a grove per 15 stems, and prunes passive groves past that and labs that run dry or drain the garden. Passive growth fills every free link within minutes of an upgrade or a prune. A garden with no labs makes no genes, and one with no grove doesn't grow. Since 5b it also spends at each check-in: while the garden is short of power and its generators are all grown, it buys (or saves for) the next generator; otherwise the cheapest next upgrade across the tracks, again and again while the balance covers it, except that when the next core upgrade costs at most twice the next stem it saves for that instead (Jeremy, Nov 1) (`SmartPlayer.Research`; `PacingTests.TrackPacing`, run by hand with `PACING=1`). Since Nov 1 it also plants a Bloomling in every free Bloomling slot (once the first lab is out, and never on the last free link) and picks each Bloomling's evolution at random from its offers (the medium player; see Three players below); the run logs the evolutions chosen. It prunes wildflowers that don't pay for their link, passive or bloomed (pruning a bloomed flower keeps its effect), at a branch's end only, and lets the freed slot reroll: a Resistor, Moonflower, Nebula Bloom or Buffer always, an Amplifier more than four links out, an Ember once it fades below a generator; Wild Labs and Lichens follow the labs' rules, Lumber Groves and Seed Pods count as groves (plain groves pruned first), and Pulsars, Twin Stars, Tendrils, Big Stems and Comet Blooms stay (`SmartPlayer.PruneWild`). The report adds, each day, the longest awake wait between upgrades and the upgrades bought at the first check-in after the night, and the Hub's mean, whose target (Jeremy, Nov 1) is after day 5.

**Simulated pacing (playtest notes, Nov 3; median of 8 seeds over 14 days, against the same run of the Nov 1 build: wild chance a flat 25%, motes 25% slower, Hub 20/s, Amplifier 20/s, Resistor 10/s, Ember twice a generator's transfer).** Slower from day 2: 20 stems day 4.3 (was 3.5), the Hub day 6 (was 5; mean day 5.9, was 5.3), 10 generators day 11 (was 7.3), 30 stems not by day 14 (was day 12), 455,150 genes earned day 8.2 (was 5.7). The opening hours barely move (first generator 2 h, core link 10 h, 5 generators 24 h, third Bloomling slot 28 h). Most likely the 25% wild chance: the simulated player prunes and rerolls more wildflowers, and wild Stem and Generator kinds take their base slots.

**Simulated pacing, the build for the next playtest (Nov 3, later; median of 8 seeds over 14 days: everything above, plus the wildflower and evolution tables, transfer following the fill, Pulsar 21, Rapid Evolution ×1.5/×1.2, and Jeremy's new generator costs).** Faster than the run above, close to the Nov 1 build: first generator 2 h, first wildflower slot 4 h, core link 10 h, 10 stems 8 h, 5 generators 26 h, third Bloomling slot 28 h, 20 stems day 3.5, the Hub day 4.5 (mean 4.5, every garden between day 4 and 5: the target, after day 5, is missed again), 455,150 genes earned day 5.4, 10 generators day 7, 30 stems day 11; 15 generators and 40 stems not by day 14. The longest awake wait between upgrades grows from 4 h on day 1 to 16 h by day 8; from day 7 about one upgrade waits after each night. Not split out: how much is the generator costs (dearer, so slower) against the other changes (transfer following the fill made an overloaded garden earn more in the recovery experiment).

**With Jeremy's Nov 4 costs (all three tracks; same build otherwise).** Unchanged to 10 stems (first generator 2 h, core link 10 h, 10 stems 8 h); 5 generators 26 h, third Bloomling slot 24 h (was 28 h: the cheaper fifth core step). Then slower: 20 stems day 4 (was 3.5), the Hub day 6 (was 4.5; mean day 6, range day 5 to 9: the target, after day 5, met), 455,150 genes earned day 6.2 (was 5.4), 10 generators day 11 (was 7; one garden not by day 14), 30 stems day 13.2 (was 11). The longest awake wait between upgrades reaches 10 h by day 4 and 16 h by day 8; from day 10 most mornings have nothing waiting. Intended (Jeremy, Nov 4): once the Hub is out, its levels take over as the thing to spend on, so Research can slow down.

**With the Hub in play (Nov 4; same costs).** The simulated player now grows the Hub once bought, prunes about half the garden and regrows it half on the Hub's side, keeps the genes about half to each, and buys Hub levels by value per point (`SmartPlayer`, The Hub). It also no longer starts a grove or a lab on every free link at once (buds forming now count), so earlier runs had a clumsier player. Median of 8: Hub grown day 7 (day 4.5 to 10), first level day 7.1, 10 levels day 8.1, 20 day 9.1, 40 day 11.3; by day 14 most Hubs are complete or a day or two short (about 92 points). Genes made (core and Hub) by day 14: 2.1 to 13.7 million (median about 4.5 million; yesterday's run, without Hub levels, about 1.8 million to the core): the Hub's levels snowball. Hub's share of genes 38–56% from day 6. Overloads come in the opening days (median 3 h on day 1, 5.7 h on day 2, the worst gardens all day), none after day 7. Stems to generators bought about 2.5–3.5 to 1. Hub levels bought, all seeds: Generator and Lab most, then Stem and Grove, Twin Star and Big Stem least. Wildflowers kept reflect the player's prune rules (Lumber Groves kept, Buffers and Moonflowers always pruned), not their worth. One seed (1) lags far behind the rest (genes 504,290 by day 10, against a median of 1.23 million; it had a single grove by day 7), not looked into further.

**Simulated pacing (balance pass, Nov 1, last run; median of 8 seeds over 7 days: the costs above, no starting Bloomling slot, Bloomlings at 10,000 ×3, wildflowers pruned, lab and generator evolutions reaching their wildflowers).** First stem 12 minutes in, first generator 2 h, 10 stems 8 h, second core link 10 h, 5 generators 24 h, third Bloomling slot 30 h, 20 stems day 3.5, the Hub's median start of day 5 (its mean 91 h over the 7 of 8 gardens that reached it, short of the after-day-5 target; range day 4 to not by day 8), 10 generators day 7.3. Genes earned run about 47k on day 1, then 100-140k a day (757k by the end of day 7, range 307k-1.1M). A garden ends week one with 20-28 stems, 8-12 generators, 2-3 core links, 3 evolutions (the first chosen around 24 h) and 5-9 wildflowers, with 4-14 labs. The longest awake wait between upgrades grows from 3 h on day 1 to 8 h on days 4-5 and 10-12 h on days 6-7; the morning check-in buys 6 on day 2, then 1-3.

**Three players (Nov 4, after the balance tests).** (Nov 9: every player counts a wild generator kind, a Twin Star or Pulsar, as filling a generator slot, and treats labs under half full as short of power, so it saves for its next generator and plants no more labs; before, a garden with a Twin Star sat at a quarter full with its genes unspent. Best player overloaded 9-22 hours a day on days 2-7 before, 4-11 after.) `PLAYER=bad|medium|best` with `PACING=1` picks the simulated player (`SmartPlayer.Style`; medium is the player above). **Best** picks evolutions by the balance test's ranking (Second Path, Rapid Evolution, Smart Motes, Wild Bloom, Best Generation, Resonant Frequency, Core Growth, Long Stemmed, More Power; Best Generation next after Rapid Evolution), keeps a Buffer within four links, and puts generators one to a stem. **Bad** picks in the reverse order, keeps every wildflower where it grew, puts labs on core links and at any depth, puts generators side by side, and spends Hub points on any path. Evolution offers and wildflowers still come from each garden's own seeded rolls (not scripted), so the players see different options. Median of 8 over 14 days, at the costs before the dearer day 1: genes to the core by day 7 / 10 / 14, best 860k / 1.72M / 2.90M, medium 677k / 1.15M / 2.16M, bad 657k / 1.24M / 2.44M; core and Hub together by day 14, best 4.81M, medium 4.07M, bad 3.85M; Hub grown about day 6.2–6.5 for all; Hub points by day 14, best and medium 48, bad 43 (one bad garden never grew a Hub). Skill shows (best 18% ahead of medium) but bad trails medium only 5%: keeping every wildflower makes up for its blunders. Maintenance: one bad garden stayed overloaded around the clock for most of the two weeks; the best player was overloaded about 19 h on day 2 (likely Rapid Evolution's drain with a kept Buffer), recovering by day 3.

**Dearer day 1 (Nov 4, best player, 7 days).** With stems 7–14 and generators 3–5 dearer and the Hub at 56,000 (Progression, Upgrade tracks): day 1 ends at 10 stems, 3 generators and the core link (was 12 and 4), with 3 core-track upgrades; then about 14 stems and 5 generators by day 2, 17 and 6–7 by day 3, 19–20 and 7–8 by day 4, 21 and 8 by day 5; core-track upgrades one or two a day through day 5, the Hub out at about the end of day 5 (was day 6.3). Genes by day 1 / 3 / 5 / 7: 34k / 216k / 462k / 674k (was 53k / 266k / 511k / 860k); 10 Hub points day 7.9 (was 7.3).

**Simulated pacing (5b, Oct 30; median of 8 seeds over 14 days, at the first generators' earlier 1,500, 2,500 and 3,500, before Jeremy lowered them; the 456,650 genes below are that total, now 455,150).** First stem 12 minutes in; first generator 6 h; second core link 30 h (day 2); 20 stems day 3.3; last generator day 8.5; last stem day 9; the Hub day 11.2 (range 10.4-12.1), when the 456,650 genes for stems, generators and the core up to the Hub have been earned (day 11.1). Genes earned run about 30k on day 1, then 45-50k a day (315k by the end of day 7), every garden kept at 80-90% fill. So the full stem and generator tracks fit in about nine days, a little past the old week one, and the Hub lands around day 11, about three days later than Review decision 6's 7-8 days. A player buying only the cheapest upgrade did much worse (one generator until day 2, half the gardens overloaded, the Hub not reached by day 14 in most): saving for a generator while short of power is the sensible play the costs assume, and the alerts design may want to nudge it. To retune at the real-week check.

**Long-term pacing: TBD.** Week one has to feel right first; pacing beyond it gets planned once it does.

### Bloomlings and evolutions (5c)

**Renamed** (Jeremy, Dec 15): this part was the seedling until Dec 15; it is the **Bloomling** now ("bloomling hints that it will need to bloom into something"; "Wildling" clashed with "wild"), which frees "seedling" for the prestige plant. Its slots are Bloomling slots; the evolutions keep their name. Code, text and this doc use the new name; a save from before still loads (`SaveJson` reads the old `Seedling` kind and checklist items, `Capacity` and `TrackingSave` their old `Seedlings` key, and its journal lines, first and playtest-log events read the new name). The export's columns are `bloomlings_bloomed` and `bloomling_slots` (were `seedlings_bloomed`, `seedling_slots`) and its events' kind `Bloomling` (was `Seedling`).

- **Slots.** A garden starts with none (Nov 1); they are bought in the core track, the first at 3,500 genes. A slot stays used after its Bloomling blooms (counted in the garden's data, from the evolutions chosen), so each slot is exactly one evolution.
- **Planting.** Bloomlings never grow passively. The player plants them from the toolbar, like a bud.
- **Filling.** A Bloomling fills with **power**, not genes, and its fill is simply its power against its store (Jeremy, Oct 31: no separate intake parameter). It has no upkeep, a heavy power weight (so its neighbours favour it) and no transfer rate (it never sends power on): it only takes power in. Its store is 200 before the choice; full, selecting it opens a radial menu with **3 random evolutions**. Choosing one raises its store to the target, 10,000 for the first bloom, then ×3 each time (30,000, 90,000 and so on; Jeremy, Nov 1, from 1,000 and ×5, under which blooms took minutes); full again, it blooms.
- **Evolution record** (Jeremy, Oct 31). The Almanac lists the garden's evolutions, each with its current level and when it was chosen. Nothing shows on the core for now: marker fruits read as flowers bare and as UI buttons in bubbles, and gems set into the core's rim didn't read well either. To revisit if needed.
- **Bloom.** The effect applies immediately and permanently, and the Bloomling becomes the evolution's wildflower with a flashy effect, which also adds +1 to the wildflower limit and +1 to its base type's cap (so the flower, which takes both slots, costs nothing). Pruning the flower removes only the flower, never the effect. All effects, including bundled changes, are net positives with mild drawbacks, so no choice is regretted.
- **Repeats.** Evolutions can be taken again ("Build your Core II"). Levels II, III and later give exactly the same effect as level I, never diminished, and stack additively: each level adds the same share of the base (Build your Core ×1.5, ×2.0, ×2.5; Rapid Evolution genes ×2, ×3, ×4 with upkeep ×1.8, ×2.6, ×3.4). Repeats unlock once the garden has 5 evolutions; each evolution's repeat limit is set in data (Jeremy, Oct 31).
- **Flower evolutions** (Pulsar Power, Twin Stars, Big Stem) give a small boost to their base type (until Nov 3 they also unlocked their kind as a wildflower; every kind grows from the start now).
- The original skill tree (see [ORIGINAL_SYSTEMS.md §9](ORIGINAL_SYSTEMS.md)) stays the content pool for later evolutions.

| Evolution | Effect | Becomes |
| --- | --- | --- |
| Build your Core | Core power ×2, core transfer ×2, core store ×1.5 (Nov 3) | Ember |
| Second Path | Core link +1, core transfer ×2 | Amplifier |
| Long Stemmed | Stem, Big Stem and Tendril transfer ×2 and store ×2; only offered once repeats unlock (after 5 evolutions) | Tendril |
| Smart Particles | Blobs avoid dead ends: 50% of the time at level I, always at level II (max level II) | Resistor |
| Rapid Evolution | Lab, Wild Lab and Lichen gene blobs' size ×1.5, their upkeep ×1.5 (Nov 3: ×2 upkeep starved the plant; Nov 4: ×2 genes at ×1.2 was +86% in the balance test, ×1.5 at ×1.5 is +28%, with the drain making it trade a stem for a generator) | Wild Lab |
| More Power | Generator cap +2; generator, Twin Star and Ember transfer ×2 | Lichen |
| Pulsar Power | Every generator kind's power ×2 (generators, Pulsars, Twin Stars, Embers) | Pulsar |
| ~~Twin Stars~~ | Retired Nov 3 (never offered; one already taken keeps its effect) | Twin Star |
| ~~Big Stem~~ | Retired Nov 3 (as Twin Stars) | Big Stem |
| Wild Bloom | Wildflower limit +2; Pulsar, Twin Star, Ember, Lumber Grove, Seed Pod, Wild Lab, Lichen and Buffer +25% | Moonflower |
| Resonant Frequency | Buffs 200% of the output (from 150%) | Buffer |

(Balance update, Jeremy, Oct 31: Second Path and Long Stemmed swapped flowers; Long Stemmed held back; Smart Particles in two levels; Rapid Evolution's upkeep ×1.8; Pulsar Power +10%. Watch More Power and Pulsar Power in play as likely default picks.)

**Built in 5c** (Oct 31; the rules in `godot/src/Core/Evolutions.cs` and `Garden.cs` (Bloomlings and evolutions), every number a placeholder in `Tuning` (Bloomlings) or the evolution table's data). Details settled in the build, for Jeremy to review:
- **Planting.** The Bloomling is a fifth bud button in a part's toolbar (a pale green sprout: a round seed with two pointed leaves), shown only while a Bloomling slot is free (Jeremy, Oct 31; first greyed instead), or while one forms on that part. It forms as a bud (never growing wild) and emerges as a small one-link flower at the end of its branch. Slots used are the evolutions chosen, plus Bloomlings yet to choose and Bloomling buds forming.
- **Filling** (revised by Jeremy, Oct 31; the first build took power in as an upkeep capped at 3 a second): the Bloomling's own spec has no upkeep, a power weight of 1.5, the core's (Jeremy, Dec 1: 1.4 then 1.5 both felt fine in play, 1.5 kept; Nov 4 to Dec 1 it was 1.2) and a transfer rate of 0, so it never sends power on. Its store is 200 (the spec's), then its evolution's target (`PlantNode.Store`), and its card's Power line ("Power: 640 / 1000") is its progress. A part sends it power as it would any neighbour less full than itself, so it fills as fast as its neighbours send and, like any part (and as in the TS game), only as full as they are: a garden running at 80% leaves it short of its choice or bloom. Kept so for now (Jeremy, Oct 31); if playtesting shows Bloomlings stalling, the TS game's Weight spell priority (a node below full takes power from any sender above 25%) or weight counting in the "less full" test are the options. Full at 200, it rolls its 3 offers then, from the garden's own dice, so tapping again shows the same three and a catch-up rolls alike; full of its target, it blooms. A Bloomling's power isn't counted in the garden card's Power, the history's stored power or the away note's dip.
- **Nebula Bloom** now works: power reaching a Bloomling within 5 links of one counts twice (not stacking).
- **The choice.** Tapping a waiting Bloomling opens a half ring of three discs under it (over it if the ring and its card don't fit below; the Bloomling's toolbar then goes below), in the core menu's look. Each shows the shape of the flower it blooms into, in its role hue (a repeat marked II or III); the one under the pointer shows a small card: the name ("More Power II"), the level's effect ("Generator cap +2") and "Blooms into a Lichen" ("; Pulsars can then grow wild" for an unlock). A waiting Bloomling's alert rings it in its hue (see Alerts, under Information display).
- **Targets** count the evolutions chosen before (10,000 × 3^n), so two Bloomlings growing at once get 10,000 and 30,000 in the order chosen.
- **Evolution record** (Oct 31; three looks on the core were tried and dropped: marker fruits in the flowers' own shapes, the same in pale bubbles, and round gems set into the core's rim). The **Almanac's Evolutions tab** shows every level chosen, in the order chosen, as cards two to a row (Jeremy, Oct 31): "Pulsar Power" and then "Pulsar Power II" each get one. A card holds the shape of the flower it blooms into and the name, in its theme's role hue (power yellow: Build your Core, More Power, Pulsar Power, Twin Stars; structure green: Second Path, Long Stemmed, Big Stem; genes purple: Rapid Evolution; white: Smart Particles, Wild Bloom), its effect in all at that level ("Generators' power ×1.2"), and "Chosen day 2, 14:03". Bloomling slots are counted from `Garden.Evolved`. Each evolution keeps when it was chosen (`ChosenAt`, saved).
- **Bloom.** The effect applies at once, the journal says "Second Path bloomed into an Amplifier", and the Bloomling is swapped for the flower where it stands, full from the power it held. The flashy effect (first pass, 2.4 s): a white flash swelling off the flower, twelve rays turning out from it, and three rings in its hue widening to six times its size, one after another. A catch-up shows none. The wildflower limit rises by 1, and the base cap by 1 where the flower takes that slot (stems for a Tendril or Big Stem, generators for an Ember, Pulsar or Twin Star); the Amplifier, Resistor, Wild Lab, Lichen and Moonflower take only a wildflower slot, so they add only that.
- **Effects** (each level adds level I's effect again, `EvolutionLevel.At`; different evolutions multiply; multipliers touch the basic kind, and for the lab and the generator their wildflowers too (Jeremy, Nov 1: Rapid Evolution reaches Wild Labs and Lichens, Pulsar Power and Twin Stars every Pulsar, Twin Star and Ember), so a Tendril or Big Stem keeps its own numbers). Repeat limits are this build's placeholders:

| Evolution | Level I | Limit |
| --- | --- | --- |
| Build your Core | Core power ×2, transfer ×2, store ×1.5 (×3, ×3, ×2; ×4, ×4, ×2.5) | III |
| Second Path | Core link +1, core transfer ×2 (+2 and ×3; +3 and ×4) | III |
| Long Stemmed | Stem kinds' transfer and store ×2 (×3) (offered from 5 evolutions) | II |
| Smart Particles | Blobs avoid dead ends 50% of the time (always at II) | II |
| Rapid Evolution | Lab kinds' gene blob size ×1.5 at ×1.5 upkeep (×2 at ×2, ×2.5 at ×2.5) | III |
| More Power | Generator cap +2, transfer ×2 but the Pulsar's (+4 and ×3; +6 and ×4) | III |
| Pulsar Power | Every generator kind's power ×2 (×3, ×4) | III |
| Twin Stars | Retired | — |
| Big Stem | Retired | — |
| Wild Bloom | Wildflower limit +2, listed wild kinds +25% (+4 and +50%; +6 and +75%) | III |
| Resonant Frequency | Buffs 200% of the output (250%, 300%) | III |

- **Repeats** are offered only once the garden has chosen 5 evolutions; a level's count includes those still growing, so two Bloomlings can't take the same level. The choice menu and the Almanac show an evolution's effect in all at its level ("Core power ×2").
- **Smart Particles:** at each step, half the time at level I and always at level II, a blob doesn't step into a dead end (a part with nowhere to go on but back) unless it could be taken in there: for a gene blob only the core, for a growth blob a part with something forming or room to start something, for a buff blob a part not yet buffed. With nowhere else to go it turns back as before. The garden card's gene reach follows the same rule, at the same odds.
- **Pruning a Bloomling.** Before its choice, its slot frees. After, its evolution waits (its slot stays, and the core's card says "Next Bloomling: Second Path"): the next Bloomling to emerge takes it up, starting empty like any new part (an undo brings the pruned one back with its power). Pruning the bloomed flower takes only the flower.
- **Choosing as it fills** (Jeremy, Nov 3): a Bloomling selected while it fills (its card open) offers its evolutions the moment it's full, without another tap. Closed by Escape or a click elsewhere, they wait for a tap as before.
- **Respec** (Jeremy, Nov 3). A bloomed evolution's card in the Almanac's Evolutions tab has a bin icon, which asks once more ("Delete?", for 3 s). It takes the evolution back (`Garden.Respec`): its effect and the caps it raised go (Apply in reverse), its unlock if no other bloomed evolution of its kind holds it, and it leaves the record, so its Bloomling slot is free for a new Bloomling, whose bloom target falls back a step. Later levels of its kind step down. Its flower stays; if the lowered caps leave the garden over a cap, it stays over until the player prunes. The journal notes it.
- **Away note:** "A Bloomling bloomed: Second Path, now an Amplifier." first (several on one line), before the parts grown. **Journal:** "Evolution chosen: Second Path" and the bloom, in the Bloomling's pale green. **Export:** `evolutions_chosen`, `bloomlings_bloomed`, `bloomling_slots`.
- **Save:** still version 9, with optional fields: the evolutions chosen (kind, level, target, bloomed and when) and each Bloomling's offers and evolution (its power is saved as any part's). A loaded garden works its multipliers out again; its caps are in the saved capacity.
- **Dev aids:** `--evolve=NAME[,NAME]` (chosen and bloomed at once, the flower on the deepest free link), `--bloomling`, `--seedfill=N` (its power), `--choose=N` (each waiting Bloomling takes its Nth offer), `--bloom` (each chosen Bloomling filled, so it blooms and its burst shows) and `--tap=bloomling` (the choice menu open, its first card showing). Shots: `--fresh --grove --seedfill=200 --tap=bloomling` for the menu, `--seedfill=200 --choose=0 --bloom --at=12,40,90` for the burst, `--evolve=` with some and `--almanac=evolutions` for the Almanac's list.

**Balance test (Nov 4).** `EvolutionSweep` (`BALANCE=1 dotnet test -c Release --filter-method "*EvolutionSweep*"`; `BALANCE_CASES` for a few) runs the wildflower test's search for each evolution's effect alone at level I, at day 2 (16/6, 17/6, 16/7, 17/7: 2 core links, a grove, no Hub, no wildflower slot), its flower left out but the base slot it would take granted, and one stem's slot tradeable for a generator's or back (about the same cost at day 2). Wild Bloom gets two Lichens; Resonant Frequency a Buffer, against a Buffer alone. Average against no evolution:

| Evolution | vs none |
|---|---|
| Second Path | +30% |
| Rapid Evolution (×1.5 genes, ×1.5 drain) | +28% (+86% at ×2 genes, ×1.2 drain: changed) |
| Smart Motes | +27% |
| Wild Bloom (two Lichens) | +23% |
| Resonant Frequency + Buffer | +22% (its own share +13%; the Buffer alone +8%) |
| Best Generation | +17% |
| Long Stemmed | +4% |
| Core Growth | +4% |
| More Power | 0% |

The genes reaching the core are limited by delivery (gene motes wandering to two core links), not power or links: a lab added to a day-2 garden is worth about a quarter of an average one, so evolutions that improve delivery or each mote's worth win, and those that add power (to run more labs) are weak; moving day 2's unlocks from 16/6 to 17/5 changed nothing. Jeremy, Nov 4: **good enough**; the power evolutions stay weaker (their worth is also filling Bloomlings and regrowing, which this test doesn't see), and with Rapid Evolution's drain, one makes sense as a second pick.


### The Hub

- **Unlocked** in the core track (60,000 genes) and **planted by hand** from the toolbar like a Bloomling. It is not a wildflower; one at a time. It reads as a stem in the visual language, in its own shade of green, but takes no stem slot and counts against no stem cap.
- It **catches gene blobs like the core**, into **its own pool**, converted to **hub points**: 1 point every N genes, with N rising each time.
- **Its own upgrade panel**, opened from a button on its toolbar (Jeremy, Oct 31: first built to open as the Hub was tapped), has **a path for every node type**, basic and wild, and one for the Hub itself (20 paths). Undiscovered kinds show "???"; a kind is discovered the first time it grows in the garden.
- Each upgrade raises the Hub's own power upkeep, by 2 a second (Jeremy, Nov 8: was 0.5, about 4% of a big garden's power at 29 levels). And the gene paths (Lab, Wild Lab, Lichen) raise those labs' drain by as much as their genes, as Rapid Evolution does, so a garden built on gene levels needs the power to match (Jeremy, Nov 8, after playtest 2: a power surplus had nowhere to go but Wild Labs).

**Step 5 addendum: Hub paths** (Jeremy, Oct 31; every number a placeholder for playtesting).
- **Structure.** The Hub is meant to be finished. Basic kinds have 5 levels (milestones at 3 and 5, costing 1, 1, 2, 1, 3 points); wildflowers and the Hub's own path 3 levels (a milestone at 3, costing 1, 1, 2). Milestone levels include the normal per-level boost. 96 points in all. (**Flag, Dec 10:** the paths as listed added up to 92, which the point curve below uses; the 7g design added three Home paths, 16 points, so **108** since Built in 7g. See Crawlers, Decided in the 7g design.)
- **Point curve** (Jeremy, Nov 9, after playtest 2): the Lth point costs 3,000 × 1.025^(L−1) × L^0.77 genes, rounded to the nearest thousand: 3,000, 5,000, 7,000, 9,000, 11,000 … the 10th 22,000, the 20th 48,000, the 34th 102,000, the 46th 174,000, the 92nd 923,000; the first 34 take 1.53 million genes, about 1.9 times Nov 4's 801,000 (34 points are what Jeremy's build wanted, bought out by day 3.5 in playtest 2; his 1.35 million caught would now buy about 32), the first 46 3.2 million, all 92 24.8 million. Not yet run in the pacing sim. Was (Nov 4): the Lth point costs 3,000 × 1.033^(L−1) × √L genes, rounded to the nearest thousand: 3,000, 4,000, 6,000, 7,000, 8,000 … the 10th 13,000, the 23rd 29,000, the 46th 88,000, the 92nd 552,000; the first 46 take 1.6 million genes, all 92 13.7 million. The first points come at once; about half the 92 by day 14 in the pacing run (×1.03 gave a median of 46–52, ×1.035 42–44; after the Nov 4 balance changes, 48 for the best and medium players, 43 for the bad one; the dearer day-1 costs after that slow the garden, about 10–20% fewer genes through day 7, so expect fewer: not yet re-run over 14 days); after that steep, as crawlers bring another economy past day 14. (Was linear, 3,000 then 400 more each; ×1.10 a point was also tried, with a far steeper end.)
- **Family boosts:** wild paths also boost their family. Stem, generator, grove and lab kinds boost their base type; the Amplifier, Resistor and passive-only kinds boost core power (+20% a level).
- **The Hub's own path:** it starts with 3 links and gains +1 a level, up to 6. Level 3 also cuts the upkeep each Hub upgrade adds by 20%.
- **The Home's paths** (Jeremy, Dec 10, the 7g design): a basic path for the Home (5 levels) and wild paths for the Shrine and the Wild Home (3 levels each), not listed in the tables below. Rules and numbers in Crawlers, Decided in the 7g design. The Lumber Grove's path below is now the Orchard's.

| Kind | Per level | Level 3 | Level 5 |
| --- | --- | --- | --- |
| Stem | +20% transfer | Stem max power +150 (Nov 3; was buds self-growing twice as fast) | Stem cap +2 |
| Generator | +20% power | Power transfer ×1.5 | Output ranges 50–100% with stored power, instead of 0–100% |
| Grove | +20% growth | +1 berry slot | +2 berry slots |
| Lab | +20% genes and drain (Nov 8) | Gene blobs that fade give 25% of their genes to the core, every gene blob from any source (Nov 3); the panel says "Faded motes give the core 25%" (Nov 9, to fit its row) | The same, 50% |

| Wildflower | Per level | Level 3 milestone |
| --- | --- | --- |
| Amplifier | +10% chance to double; core +20% power | 20% chance to triple |
| Resistor | +1 glow; core +20% power | +1 link |
| Tendril | +30% transfer; stems +10% transfer | +1 link |
| Big Stem | +30% transfer; stems +10% transfer (Nov 3) | +1 link |
| Pulsar | +30% power; generators +10% power | Power store ×1.5, transfer +50% |
| Twin Star | +30% power; generators +10% power | Transfer +50% |
| Ember | +30% power; generators +10% power | Burns 50% longer (fades over 4.5 days) |
| Orchard (was Lumber Grove, Dec 10) | +30% growth; groves +10% growth | Upkeep −50% |
| Seed Pod | +30% growth; groves +10% growth | Buds its blobs start are twice as likely to grow wild (Nov 3) |
| Wild Lab | +30% genes and drain; labs +10% genes and drain (Nov 8) | Max power +100: steadier (Nov 3) |
| Lichen | +30% genes and drain; labs +10% genes and drain (Nov 8) | With all 4 leaves, makes 3 power a second and sends at 3 (Nov 3) |
| Buffer | All buffs +10 points of the output (Nov 3: added, so 150% becomes 180% at level 3, and with Resonant Frequency I 230%) | Buffs last +10 s |
| Comet Bloom | Active 2 minutes longer; core +20% power (Nov 3) | Lingers half as long once dormant |
| Moonflower | Wildflowers near it +5% more; core +20% power (Nov 3) | Range from 5 links to 6 |
| ~~Nebula Bloom~~ | Retired Nov 3: no path | — |
| Hub | +1 link (3 to 6) | The upkeep each Hub upgrade adds −20% |
- If pruned, its upgrades go dormant until a new Hub is planted. A respec option comes later.

**Built: the Hub** (Oct 31; the rules in `godot/src/Core/Hubs.cs` and `Garden.cs` (The Hub), every number a placeholder in `Tuning` (The Hub) or the paths' data). Details settled in the build, for Jeremy to review:
- **Planting.** Once bought, the Hub is a sixth bud button in a part's toolbar (its shape, in its green), shown only while one can be planted (bought, none planted or forming; Jeremy, Oct 31), or while it forms on that part. It forms as a bud, never growing wild. Undoing its prune needs no other Hub planted since.
- **The part.** Large and heavy (radius 25, mass and force 20; Jeremy's values, Oct 31), with a stem's 3 links (so it can sit inline; up to 6 on its own path), in its own teal green (`0x2ED89A`), drawn as an inward-scalloped dodecagon: twelve points joined by arcs curving in (Jeremy, Nov 3; first a wheel, a hub and rim joined by six spokes). It holds 2,000 power (ten times a stem's 200 base) and sends it on at 20 a second (Nov 3; was 15). It takes no stem slot. Upkeep 3 a second (a stem's), plus 0.5 for every level bought (0.4 once its own path reaches level 3).
- **Catching genes.** A gene blob stepping onto the Hub is taken in, as at the core, into the Hub's pool; it never reaches the gene balance or the history's genes. Smart Particles treat the Hub as a taker, like the core, and the garden card's gene reach counts what the Hub takes as lost to the core. So where the Hub stands decides its share: inline between the labs and the core it takes nearly all; on a side branch, about the blobs that wander in. Complete (every path at its top level), it takes nothing in: gene blobs walk through it like any part, and Smart Particles and the gene reach treat it so.
- **Points.** The pool turns into a point every N genes, N being 3,000 for the first and 400 more for each after (3,000, 3,400, 3,800 ...; first built at 250 and +50, before the addendum). Points and pool are kept through a prune.
- **The panel.** Tapping the Hub shows its card and toolbar, as any part; the toolbar has an upgrades button (two rising chevrons, lit while the panel is open) that opens and closes the panel, as the core menu's Expansions slot does (a window like the Expansions panel: dragged by its header, closed by that button or its ✕; it closes if the Hub is pruned). The header shows the points to spend, under it the pool's bar to the next point on two lines (Jeremy, Nov 7): "120 / 350 (in 25m)" and "(5.5 genes/s)", the rate genes find the Hub now. Then a row per path, in two columns, Parts, Wildflowers and the Hub's own: the kind's shape and name in its hue, what its next level gives ("Next: +20% genes", or its milestone; at the top "Complete:" and a line for all it gives: each level's share times the levels, then every milestone; Jeremy, Nov 7), a pip a level (5 or 3; a milestone's ringed), and the next level's button ("1 pt", "2 pts", "Max"). A kind not yet grown shows "???", "Not found in the garden yet", with no hue, pips or button. The row's tooltip has each level's effect and the milestones, as the longest lines clip in the row. Discovery is `Tracking.Discovered`, which already held the basic kinds (a part's first growth adds it).
- **Paths and effects** (rebuilt for the addendum; `Hubs.Paths`, data). A path's per-level shares add up (Lab level 3: ×1.6 genes), family shares add to the kind's own (a stem's transfer with Stem 2 and Tendril 1: ×1.5), and the sum multiplies the evolutions' effects. Upkeep shares take off (Big Stem 3: ×0.1). Milestones multiply on top. Read in the build:
  - The Amplifier's levels add to its chance (50%, 60%, 70%, 80%); with its milestone a fifth of all blobs passing are tripled, within that chance (so at level 3: 20% tripled, 60% doubled).
  - "All buffs +10% stronger": each buff's 50% becomes 55%, from Buffers and glow fruit alike.
  - The generators' level 5: output is 50% plus 50% of their fill, instead of their fill.
  - The labs' level 5: basic labs' gene blobs go 40 links instead of 30, and are shown moving a third faster.
  - The Grove's "+2 berry slots" at level 5 adds to level 3's (+3 in all).
  - Comet Bloom: its life is 6 hours instead of 24 ("lingers": the slot frees sooner).
  - A milestone's links (Resistor, Tendril, Big Stem, the Hub's own) go when the Hub sleeps: a part keeps its branches, but has no room for more.
- **Dormant.** Pruned, the levels stay bought but give nothing (the parts' boosts are worked out again without them) and none can be bought; the next Hub planted wakes them at once.
- **Card, journal, away note.** The Hub's card adds "Hub points: 4" and "Next point: 230 more genes" under its Drain (Nov 7: no Pool line, the panel shows it). The journal logs "First Hub planted"; the away note says "The Hub earned 3 points (5 to spend).", after the genes that reached the core. Export: `hub_genes`, `hub_points_earned`, `hub_levels`.
- **Save:** still version 9, with an optional `Hub` field: the pool, points to spend, points earned, genes caught and the levels. A loaded garden works the levels' effects out again once its parts are in.
- **Respec** (Jeremy, Nov 3): the panel's **Reset levels** (asking once more) sets every path back to 0 and refunds the points spent but `Tuning.HubRespecCost` (1, a level's worth) (`Garden.RespecHub`).
- **Dev aids:** `--hub` (planted at once, bought if it wasn't), `--hubpoints=N`, `--hubbuy=KIND[,KIND]` (a level of each named) and `--hubpanel` (tapped: card and panel). Shot: `--fresh --grove --wild=Tendril,Ember --hub --hubpoints=9 --hubbuy=Lab,Lab,Stem,Grove,Tendril --hubpanel`.
- **Alert:** points that cover a level ring the Hub in its green (see Alerts, under Information display).

## Crawlers

Crawlers are step 7, started Dec 4 (Jeremy, with a chat agent). **They are a 1:1 port of the old TypeScript game's crawlers** (Jeremy, Dec 4: "the design of crawlers from the previous version was perfect"). The old code is the spec wherever this section is silent: `src/engine/Mechanics/CrawlerCommands/*`, `Parts/CrawlerModel.ts`, `data/CrawlerData.ts`, `data/NodeData.ts` (home), `GameController.ts` and `docs/ORIGINAL_SYSTEMS.md` section 10. Numbers are the old per-tick values (the old game ran 60 ticks a second); convert them to per-second data in `Tuning`. When they arrive, they should feel like the garden coming alive.

**Unlock.** A core track step, **Home Node**, unlocks them (Jeremy, Nov 8, after playtest 2). It goes wherever the garden plateaus, about the 250,000 step, and the exact step waits for the Hub's repacing. It stays a gene purchase in the core track, and unlocks the Home as a new flower kind (see Homes).

### What is ported unchanged

- **Life.** A crawler starts at health 1 and loses 0.0002 a tick (about 83 s from full to empty). It dies at 0 or less. **The clock is to be retuned** (Jeremy, Dec 4): every crawler gets a much longer lifespan than the old 83 s, as food here comes only from growth blobs (one Berry a minute a crawler at the old rate), not from steady fruit regrowth. Tune the drain and `eatRatio` together in the sim so a stable garden feeds its crawlers with room to spare (see the pillar Never punishing); the old per-tick numbers below are the ratios to keep, not the speed. Eating a food fruit gives the fruit's power × `eatRatio` 0.0065 (a 100-power fruit: +0.65).
- **Brain** (Jeremy, Dec 5: replaced the old lowest-score-wins, which locked a crawler onto whichever job scored lowest). When a command ends, a crawler below 0.5 health always eats; otherwise the next command is **rolled by weight**: each command's chance is its weight ÷ the total of the weights, and a weight of 0 is never picked (none weighing anything: Idle). Wander, Idle and Research are the baseline. The old jitter is gone, as the roll replaces it. Its body tints to the current command's colour over 500 ms. A new crawler starts on Idle.
- **Preference.** Each crawler gets one random command from its type's `preferenceList` ("Loves to X"), which triples that command's weight (Jeremy, Dec 5: ×3, first ×2; was −0.10 off its score; ×5 with the Devotion node, Dec 16). The list starts as Wander only; each job learned adds itself (see Wisdom and the skill map), so more jobs dilute the pool. A child rolls its own preference at random (the old code didn't inherit it); Execute and Breed together are how the player shapes the colony (Jeremy, Dec 4): cull the crawlers whose preferences you don't want, and breed for new rolls.
- **Movement.** A crawler walks the links at 0.01 of a link a tick (0.5× when wandering), standing at a node between steps. It claims the fruit it is walking to, so two never take the same one. A harvestable fruit is one more than 60% full (`Config.NODE.FRUIT_THRESHOLD`) and unclaimed.
- **Pathfinding** (Jeremy, Dec 4: "A* might be overkill, leave the algorithm up to Opus"). The spec is the behaviour: the nearest node that satisfies a condition, by hops along the links, or no path. No path is what sends a crawler to Frustrated or Starving. The garden is a mostly tree-shaped graph of at most about 250 nodes with equal links, so a breadth-first search gives the same answers (a hint, not a requirement).

| Command | Colour | Weight (Dec 5; ×3 if loved) | What it does |
| --- | --- | --- | --- |
| Wander | green | 10 | 1 to 2 random hops (`wanderRepeat` 2), at half speed |
| Idle | dark green | 10 | 1 to 3 loops about the node (`idleRepeat` 3) |
| Eat | blue | not rolled: always below half its full health (0.5; Sturdy raises it) | Walk to the nearest ripe Berry, grab it (1 s), eat it; then eat on there, Berry after Berry, until no unclaimed Berry is left or it is past full health (Jeremy, Dec 10) |
| Frustrated | red | set only by a failed path or a vanished target | Jitters in place 3 times (`frustratedRepeat`) |
| Starving | dark blue | set only when Eat finds no food | Walks to the nearest Berry-bearer and idles there |
| Research (Librarians) | purple | 20 × the share of the Notes (the lab's fruit) the garden's labs can hold that are ripe (0 with none; Jeremy, Dec 5: 20, was 30, "too common") | Carries a Note to the core; delivers fruit power × `researchRatio` 0.1 as genes (Jeremy, Dec 6: was 0.5, then 0.1, 0.2, and back to 0.1 once 3 crawlers a Home showed Research's true value: +76% / +77% / +40% with 1 Home at 0.2, FOODGATE=8) |
| Charge (was Power, its crawlers the Wattkeepers, until playtest 3, Dec 15: Jeremy, "use charge everywhere"; `CommandKind.Power` in code) | yellow | 0 with no ripe Watts anywhere. Otherwise 60 × the share of the parts it may charge that are not charged now: any part a Buffer's buff could raise, or a Buffer (Jeremy, Dec 6; replacing Dec 5's carrying to low parts and Bloomlings) | Carries a Watts to the nearest of those not charged (worked out again once grabbed; with none left, hands it over where it stands); delivers fruit power × `powerRatio` 1 (was 2) and charges the part for 4 minutes (Jeremy, Dec 6: first 30 s): it then takes power up to, holds, and works at up to 130% of its store (a lab of 200 to 260; Jeremy, Dec 6: was 125%), in the transfer rules and in its output |
| Breed (Handmaidens) | light blue | By the food supply (Jeremy, Dec 5: groves, not Homes, feed crawlers): 10 × (1 − (C + 1) × d × 1.25 ÷ S), at least 0. S is the Berries the growth blobs reaching a Berry-bearer over the last hour could grow, d what one crawler eats in an hour (about 40), C the crawlers alive. Also 0 when C ≥ the ripe Berries, and for 10 minutes after any crawler went Starving or starved | Eats Berries as Eat does, again and again, until it is past its breeding health (1.25), and ends: the next step it breeds (one child a Breed; Jeremy, Dec 5, replacing the old `BREED_AT` 1.5, see Built in 7d (jobs)) |
| Dance (Worshippers) | light yellow | 5 + 20 × (1 − the garden's fill: its parts' power over what they hold, fruit left out); 0 once it is full (Jeremy, Dec 9; was 5 + 40 × what the core is missing) | A pure powering job (Jeremy, Dec 9): walks to the core and dances on it for 7 s, all the while adding half the core's full power gen a second (Jeremy, Dec 10; was a quarter), split evenly over every part (not fruit); a full part's neighbours take it on (was 1/20 of the core's store a second, into the core: Dec 5) |
| Bless (Shaman; the old Buff) | white | 60 while another crawler not blessed now stands on the Shaman's part or the next one, else 0 (Jeremy, Dec 10; was the old score 2 with none on its node or arriving, else 1 − 0.1 × those crawlers) | Casts 2 s where it stands on one of them (the crawler isn't paused): 25% faster for 30 s, 35% with Bless II (was the old ×1.5 for 10 s) |
| Buff (Shaman; new) | white | By the links to the nearest part that takes a buff and has none (or under 5 s of one): 60 at 1 or less, 40 at 2, 20 at 3, else 0 (Jeremy, Dec 10) | Walks to a part that uses a buff and has none (or under 5 s of one), and buffs it by the Buffer's rule (buffs don't stack) |
| Execute (Shaman) | grey | 100 while a flagged crawler waits that no other Shaman is after, else 0 (Jeremy, Dec 10; was the old score 0 if one is flagged, else 9) | The Shaman **walks to** the flagged crawler (Jeremy, Dec 4: it seeks), see Execute |
| Tend (new) | brown | 60 × the share of the garden's fruit slots without a fruit; 0 with none missing or no grove (Jeremy, Dec 10; was 60 × empty slots and buds forming, Dec 5) | Meant to be weaker than the other jobs (Jeremy, Dec 10): walks to the nearest grove not being tended (else the nearest) and for 7 s bobs about it while the grove sends growth blobs twice as fast. (Was Dec 5: 3 s at a part forming something, then three growth blobs' worth into it.) With Tend Refresh, a bloom's decay is also a target (see the skill map) |
| Ponder (new) | pink-purple (playtest 3; was deep purple) | 10 | Thinks for 10 s, wandering one slow hop to a random neighbour in that time (playtest 3, Jeremy: standing "looks broken"; it stands only with nowhere to go): earns +0.5 wisdom a minute on top of every crawler's +1 while it does |

Every row is a weight now (the Shaman's since 7e, Jeremy, Dec 10), against the baseline of Wander 10, Idle 10 and Research up to 20 (Dec 5). Loved: ×3.

- **Breeding.** A crawler whose health goes over `breedThreshold` (1.25) halves its health and spawns a child at its node (a random available type under its `maxCount`). Without Handmaidens, a crawler eats only below 0.5 health and reaches about 1.15 at most, so it never breeds.
- **Types.** Crawler: health 1, drain 0.0002, speed 0.01, breed 1.25 (1.6 since Dec 10, 1.25 with Breed II: see the nodes). Elite (the old chieftain; named Elite since Dec 10, Jeremy): health 1.5, drain 0.00015, speed 0.015, at most 1, a stat variant (Leadership). Shaman (the name stays, Jeremy, Dec 4): health 1, drain 0.00013, speed 0.007, breed 10, at most 1, commands Wander, Idle, Eat, Frustrated, Starving and Bless, with **Buff** and **Execute** added by their own skill nodes. Elite and Shaman appear through spawning or breeding, once their skill is learned, as the old `determineNextCrawler` picked a random available type under its `maxCount`.
- **Carrying.** A carried fruit is pulled along by the crawler (`fruitSpeed` 0.95), and the fruit is used up on delivery, so it removes the part's +10% until it regrows. A fruit being carried is lost if the crawler dies.
- **Tooltip,** now the crawler's card (see Display): the name in the preference's colour, health in the health gradient, move (speed × 1000), the action in its command's colour ("Frustrated by X" when it has a cause), "Loves to X".

### Decided Dec 4 (Jeremy)

- **Fruit and names.** The grove's current fruit, the berry, is renamed **Watts** (what Power carries); Twin Star and Seed Pod bear it too and follow the rename. The orange **Berries** replace wood and are crawler food; they grow on the **Home** and on the Lumber Grove (the old wood's +10% to its parent's main effect stays with them). Code names must be changed in that order (berry to Watts first). The Almanac's shared fruit card ("Berry, Burr, Note, Wood") is reworded to match. Fruit still holds 100 power and fills as before.
- **Eating.** Eat and Breed seek the nearest ripe Berry on any part, not only a Home. Starving walks to the nearest Berry-bearer.
- **Homes.** A Home is a **new flower kind** (Jeremy, Dec 4), beside grove, lab and generator: planted from a part's bud buttons like them, forming as a bud does, circle, blue, 1 link, 3 Berries. It has **no cap** of its own (only the node budget), and is unlocked by the core track's Home Node. It **needs a Hub entry** and has **two wildflower variants**, the Shrine and the Wild Home (both designed Dec 10: see Decided in the 7g design). It needs upkeep like other parts; the old Home's drain was 6 a second, to be set in `NodeSpecs`. **A crawler spawns when a Home is built, if crawlers are fewer than Homes** (Jeremy, Dec 4: this replaces the old rule, where a Home finishing a fruit spawned one). A dead crawler is replaced only by building another Home or by Handmaidens breeding; the player can prune an empty Home and regrow it (Jeremy, Dec 4). If play shows that is too harsh, consider one crawler respawning at an empty Home after a delay.
  - **Built in 7a** (Dec 4, no crawlers yet): `NodeKind.Home`, a basic flower in the Codex's Flowers section and the toolbar's buds (after the grove), blue `0x0093FC`, radius 15, upkeep the grove's 4 a second (a draft: the old home drained as the old grove did, the "6 a second" of the old units), no Hub path and never wild (both changed Dec 10: see Decided in the 7g design; the upkeep draft too). The Home Node is the core track's step after the 250,000 wildflower slot at a placeholder 300,000 genes (`Tuning.HomeStep`), a journal moment when bought; the bud button shows only once it is. Renames: `NodeKind.Berry` is `Watts`, `Wood` is `Berries` (an orange `0xE07000` pentagon, the old food, named "Berry"); a save from before loads them by their old names (`SaveJson`), and a core count past the Home Node's place moves up one, the Home coming with it (no version bump).
- **Pruning kills crawlers** (Jeremy, Dec 4: "yes"): a crawler standing on a deleted node, or whose next step is deleted, dies, as in the old game, and whatever it was carrying is lost. Prune undo has been off since Nov 3, so deaths are at once.
- **Dance.** The core has no fruit, so a dancing crawler puts power into the core's own store: the old 0.25 a tick over 420 ticks, scaled to the core's size in the sim. The fill-based score stays (crawlers dance more when the core is low).
- **Research delivery.** Genes go to the core's gene balance only, for now (not the Hub's pool).
- **Execute returns as a skill-map node** (Jeremy, Dec 4), beside the Shaman, with its original language (no softening: "die" and "death" are fine wording everywhere, Jeremy, Dec 4). It adds a **Flag** button to the crawler's card; a flagged crawler is marked, and the flag is final (no un-flagging; since playtest 3, Dec 14, it can be taken back until a Shaman starts the job, see Built in 7e). The Shaman then **seeks** it (Jeremy, Dec 4; the old code acted only when they met) and Execute works as in the old code: the victim trembles in place (Get Executed, red), the Shaman hops on it, its health drops to −100 and it fades, and the Shaman returns and rests about half a second. Reasoning: with Handmaidens breeding, culling lets the player choose which preferences live.
- **Wattkeepers** is the name for the old Woodcutters, for now (a crawler learned from the Power node).
- **The job list** (Jeremy, Dec 4). Base: Wander, Idle, Eat (and Frustrated, Starving). Learned: Research, Power, Breed, Dance, **Tend** (grows fruit or speeds up a forming node; it folds in the idea of a Nurse) and **Ponder** (bonus wisdom). The **Shaman** has **Bless** (the old Buff: speeds up a crawler), **Buff** (buffs a part) and **Execute**. **Cut:** Prune (crawlers cutting finished blooms), Gather (feeding another crawler), Dream (a wild-chance upgrade to Tend), Rest and Sow. Research delivers to the core only.

### Wisdom and the skill map

Jobs and upgrades are not bought with genes (Jeremy, Dec 4: a method unlike the gene tracks and the Hub). The colony earns **wisdom**: **+1 a minute for each living crawler** (a starving one counts while alive). Wisdom is spent on a **skill map**: a **finite graph of 49 nodes** (the ring, Jeremy, Dec 16; it replaced his first sketch, `docs/crawler-skill-map.png`, of 41), **no respec**, bought one node at a time from a node next to one already owned (the hub, Crawlers, is owned from the start). Learning a job adds its command to every crawler and adds it to the preference pool (dilution accepted; Devotion-style culling with Execute is the counter). Everything on the map is an existing number from the old crawler data or a small rule on the jobs above; nothing is a new system.

**Cost.** **The nth purchase costs 2 × n³ wisdom, at least 5** (Jeremy, playtest 3, Dec 15; `Tuning.SkillCostScale`, `SkillCostPower`, `SkillMinCost`): 5, 16, 54, 128 … 2,000 for the 10th, 9,826 for the 17th, 39,366 for the 27th, 137,842 for the 41st, 235,298 for the 49th; the whole map about 3.0 million (1.48 million before the ring's 8 new nodes, Dec 16). At ~20 crawlers (about 1,600 wisdom an hour) the 17th takes about 6 h and the 27th about a day, as a Hub point and a core unlock do at that stage; the whole map was about 5 weeks at 41 nodes, and is about twice that at 49 (not yet measured). Every node costs the same, so a node's value varies and not its price, and the order doesn't change the total. *Before:* c × 1.025^(n−1) × n^0.77 with c 120 (2 crawler-hours), about 800 × c for the map; in playtest 3 it was under an hour a skill at 16 skills, and the wisdom cap (the next three costs) threw away about half the wisdom earned. It also replaces the Dec 12 early ramp (5, 10, 20 … doubling until it met that curve at the 9th).

**The nodes** (49; "job" nodes are unlocks, and the rest boost):

| Group | Nodes | Count | Effect (Jeremy, Dec 10; a chain's levels add on the base) |
| --- | --- | --- | --- |
| Research | Research, II, III | 3 | Unlocks the job; then **Notes give 15% more genes** each (×1.15, ×1.30; Jeremy, Dec 10: 15, down from his first 25) |
| Ponder | Ponder, II, III | 3 | Unlocks the job; then **Ponder's bonus wisdom +40%** each (0.5 a minute to 0.7, 0.9; the base 1 a minute unchanged) |
| Charge | Charge, II, III | 3 | Unlocks the job ("crawlers carry Watts to a part and charge it: for 4 minutes it holds and works at up to 130% of its power"); then **a charge +5 points** each (+30% to +35%, +40%) |
| Dance | Dance, II, III | 3 | Unlocks the job; then **a dance spreads 25 points more of the core's gen** each (50% to 75%, 100%); its length unchanged |
| Tend | Tend, II, III | 3 | Unlocks the job; then **a tended grove's blobs +25%** each (×2 to ×2.25, ×2.5) |
| Breed | Breed, II | 2 | Unlocks the job: crawlers **breed past 160% of full health**; Breed II, **past 125%** |
| Shaman | Shaman, Bless II | 2 | The Shaman type with Bless: **one crawler 25% faster for 30 s; it takes the Shaman 2 s** (the target isn't paused). Bless II: **+10% speed** (7e) |
| Buff | Buff | 1 | The Shaman gains Buff: **walks onto a part and buffs it, taking 2 s** (7e) |
| Execute | Execute | 1 | The Shaman gains Execute, and crawlers a Flag button: **it walks to the crawler; 2 s to perform** (7e) |
| Extra Shaman | Extra Shaman | 1 | Shamans, at most +1 (7e) |
| Elite | Elite | 1 | The stronger crawler (limit 1): **50% more base health and speed, hungry at 75% of the base rate; it can't get the Breed job** (7e) |
| Elite | Elite Speed, Elite Health | 2 | **The Elite's speed +50%; its health +50%** (7e) |
| Extra Elite | Extra Elite | 1 | Elites, at most +1 (7e) |
| Tend Refresh | Tend Refresh | 1 | A crawler **tending an Ember or a Comet Bloom pauses its decay** while it tends (Jeremy, Dec 4: instead of refreshing it); they become Tend targets (7e) |
| Idle to Ponder | Idle to Ponder | 1 | **Wander −5, Idle −5, Ponder +10** to their weights (10, 10, 10 to 5, 5, 20; before a love's ×3) |
| Wisdom | Wisdom+ | 1 | **+20% base wisdom gain** (1 a minute a crawler to 1.2; Jeremy, Dec 4, kept Dec 10) |
| Sturdy | I, II, III | 3 | **Full health +15%** each (1.15, 1.30, 1.45): a crawler is born with it, eats below half of it and breeds past 160% (125%) of it |
| Speed | I, II, III | 3 | **Speed +10%** each |
| Eating | I, II, III | 3 | **A full Berry +10 health points** each (65 to 75, 85, 95) (the sketch labels them II, III, IV; the first is Eating I) |
| Longevity | I, II, III | 3 | **The drain −10%** each (×0.9, 0.8, 0.7) |
| Research | Learning | 1 | **Each Note carried to the core also gives 0.5 wisdom** (Dec 16) |
| Dance | Chorus | 1 | **A dance spreads 10% more for each other crawler dancing on the core at that moment**, up to +40% (Dec 16) |
| Execute | Last rites | 1 | **An executed crawler leaves a ripe Berry** on the nearest part that bears Berries and has room (a Home), **and the colony gains 30 minutes of its base wisdom** (Dec 16) |
| Strong backs | I, II | 2 | A crawler carrying a fruit (a Note, a Watts) **walks 30% slower** (a base rule, Dec 16); Strong backs **cuts that to 15%, then none** (70% to 85%, 100%; Jeremy, Dec 16, was −20% and +20 points each) |
| Greenstep | I, II | 2 | **A part a crawler walks onto sends power 15% faster** each (15%, 30%) **for 10 s**; walking it again starts the 10 s over; no stacking (Dec 16) |
| Devotion | Devotion | 1 | **A loved job weighs ×5 instead of ×3** (Dec 16) |

**The graph: the ring** (Jeremy, Dec 16; before, the edges of his sketch, Dance and Tend swapped in playtest 3). Eight groups in a ring round the hub, a passive between each two: **Research** → Greenstep → **Tend** → Strong backs → **Charge** → Speed → **Shaman** → Devotion → **Dance** → Sturdy → **Elite** → Longevity → **Breed** → Eating → **Ponder** → Wisdom+ → back to Research.
- The hub touches only the four main jobs, Research, Charge, Dance and Breed (on a cross: up, right, down, left), so the first purchase is one of those.
- Each second job (on a diagonal) hangs off one main job, always the next one round, a pinwheel: Research to Ponder, Charge to Tend, Dance to the Shaman, Breed to the Elite. Off the main job itself, not its level II: links run both ways, so a level II link would let a player reach Research II without Research.
- From the other side a second job is reached through a passive, the crossroads: Breed → Eating I → Ponder, Research → Greenstep I → Tend, Charge → Speed I → Shaman, Dance → Sturdy I → Elite.
- The other passive sits between a second job and its parent, open from either: Strong backs (Tend, Charge), Devotion (Shaman, Dance), Longevity (Elite, Breed), Wisdom+ (Ponder, Research).
- The chains: Research to II (then III, and Learning off II); Charge to II (then III); Dance to II (then III, and Chorus off II); Breed to II; Ponder to II (then III) and Idle to Ponder; Tend to II (then III) and Tend Refresh; the Shaman to Buff, Execute (then Last rites) and Bless II (then Extra Shaman); the Elite to Elite Speed and Elite Health (both to Extra Elite); each passive's I to its II (then III).

So every second job is two purchases from the hub (its parent, then itself), or three by the crossroads. Job nodes are drawn in the command colours (purple Research, pink-purple Ponder and pale yellow Dance as their crawlers since playtest 3, Dec 15, gold Power, brown Tend, blue Breed; since Dec 16 the Shaman's group nearly white, the Elite's a darker grey, Strong backs a soft yellow and Wisdom+ in Ponder's colour), the boosts in lighter tints of their branch. About 40 nodes fit a Hub-sized panel; legibility at widget size is the risk to test first.

**Prototype** (Dec 4, branch `claude/skillmap-proto-2bf0c9`, for Jeremy's review; not merged). The graph, the cost curve (`Tuning.SkillBaseCost` 120, a draft) and the buy rule are in `SkillMap.cs`, with tests; no effects. `SkillMapPanel.cs` draws the map from the sketch's coordinates (a few nudged so names don't collide) in a window about the Hub panel's width (about 680 × 920 px at 100%; at 130% its spacing shrinks to fit the screen, the nodes and words keep their size). Owned nodes are filled in the branch's colour, buyable ones ringed in it, locked ones dark; tapping or hovering one shows its name, effect and cost under the map. Three label styles to compare: names under the jobs and each chain's first node with II and III inside (the default), every name under its node, or short codes inside (Res, Pon, I→P). Opened only by the dev flag `--skillmap[=none|early|mid|late|all]` (with `--skillsel`, `--skillhover`, `--skilllabels`, `--wisdom`, `--wisdomrate`). Superseded Dec 10: the map is in play (see Built in 7d (the skill map)).

**Display.** The Crawlers list header reads "Wisdom: 134 (+4/min)"; the map opens from there or from a Home's card. An affordable node alerts as other things do (see Alerts). Journal line per node bought; away note "The crawlers gained 240 wisdom."; export: wisdom earned and spent.

**Away time.** Wisdom needs the count of crawlers alive across the whole absence, and crawlers can starve while away, so catch-up has to track survival (see Catch-up).

### Display

- **The Crawlers view.** A third switch at the foot of the Garden card, beside Power and Mote paths (one view at a time, ending as the card closes); shown only once a crawler exists. While on, each crawler has the old soft yellow halo (a 50% yellow circle, `CrawlerView.highlight`), and a **list** opens in a window of its own (Jeremy, Dec 4: popped out of the info panel, as the Mote paths window), dragged by its header, its ✕ ending the view: a row per crawler with its type, health as a percentage in the health gradient, its action in its command's colour and "Loves to X" in the preference's colour, updating live, lowest health first (the old list had no order). Hovering a row rings that crawler in the garden; tapping a row selects it and opens its card. **The plant is not faded** (Jeremy, Dec 4: try it, and fade if it is too busy). The list lives only in this view (Jeremy).
- **Crawler card** (the old tooltip): name, health, move, action, "Loves to". **Home card:** its crawlers and Berries; **Garden card:** a Crawlers count.
- **Body colour** follows the current command, not the preference (Jeremy, Dec 4). The only colour the preference gets is the name and the "Loves to" line on the card and list.
- **Almanac.** Codex entries for Crawler, Elite, Shaman and Home, with the fruit card reworded for Watts and Berries; journal lines for the first Home, the first crawler and each skill learned; away note: "N crawlers carried X genes to the core.", births and deaths, wisdom.
- **Tracking.** Crawlers born and lost, fruit eaten, genes carried, power delivered, wisdom earned and spent.

**Built in 7c** (Dec 4, branch `claude/strange-haibt-25ad02`):
- **Bodies.** `GardenView.Crawlers.cs` draws a body as the old sprite: a circle of radius 4 (garden units), with the parts' dark edge and a small glint so it reads as a creature, not a mote. At a small Size it never draws under 3.5 screen pixels of radius.
  - A newborn starts orange, as the old sprite did, then tints to its command's colour over 500 ms (`CommandLook`). Tend's brown is a draft; Ponder is pink-purple `0xD26FD8` (Jeremy, playtest 3).
  - It walks along the stems and loops out and back from its part. While Frustrated it trembles a little on top of its quick loops.
  - A grabbed Berry is pulled in behind it (0.95 of the gap kept each 1/60 s) and shrinks to nothing as it's eaten (the old 500 ms Back.In). A Berry dropped by a frustrated or dying crawler fades over a second.
  - A dying crawler darkens and fades over a second where it was last drawn.
  - Eat is the only base command that carries anything, and it stands while it does: until Research and Power (7d), no crawler walks with a fruit.
- **Easing.** The rules run in economy steps, so the colony reports each pose change within a step with its exact time (`Colony.Moved`: a phase begun, a link walked, a step's end). The view draws one step (0.375 s) behind, easing between those keyframes. Walks follow the link, loops are worked out exactly, and positions come from the parts' blended positions each frame, so crawlers ride the plant as it sways. A test holds the keyframes in order inside each step, and another shows that watching changes nothing.
- **The Crawlers view.** A third switch on the Garden card, "Crawlers", shown while a crawler lives (or while the view is on). It works as Power and Mote paths do: one at a time, ending as the card closes.
  - While it's on, each crawler has the old halo, a circle of radius 10 in 50% yellow with a soft rim.
  - The list (`CrawlerList`) sits in the Crawlers window (`CrawlersWindow`), which opens the first time beside the info panel, then where it was left; its header counts the crawlers live. Each row: type, health %, action, "Loves to X", lowest health first, refreshed four times a second. Past 12 rows it scrolls.
  - Hovering a row rings its crawler; tapping it selects the crawler (its row on the pressed ground) and opens its card.
  - The plant isn't faded. With 6 to 10 crawlers it read fine in screenshots; judging 30 is left to the playtest.
- **Cards.**
  - Crawler card (in the part card's place): heading in the preference's ink, then Health (gradient: `Danger` to `Text`), Move, Action (the command's ink), and Loves to (the preference's ink). Command colours in text use their ink (`KindInk`), as kind hues do.
  - A crawler is tapped in the garden on press: its body plus 2 units, ahead of the part under it, since crawlers stand on parts. Crawlers or parts, never both (Jeremy, playtest 3): in the Crawlers view only crawlers are hovered and tapped (a press on a part does nothing, and a crawler's card stays open); in every other view only parts. Tapping it again puts the card away. A dead crawler's card says it died.
  - Home card: no rows of its own since playtest 3 (Jeremy: it doesn't need them). 7c gave it "Crawlers here" (the crawlers on it now) and "Berries (ripe)" (its Berries, the ripe ones in brackets).
  - Garden card: "Crawlers", the living count, once a Home stands or a crawler lives.
- **Dev aids:** `--crawlers=N[,HEALTH]`, `--view=crawlers` (Info on, the view and its list), `--inspect=crawler` and `--inspect=home` (see godot/README.md).

### Save and catch-up

- **Save.** A `Crawlers` field, as the old `ICrawlerSave`: type, preference, health and the node it stands on (plus the Execute flag). The current command and a carried fruit are not saved: a loaded crawler starts on Idle. Homes are ordinary parts; also saved: wisdom (balance and earned), the skill map's purchases and the jobs learned. Settled in 7f: optional fields on version 9 (see Built in 7f).
- **Catch-up.** Per-tick walking can't be simulated over a 72-hour absence. Use a coarse step in which a command resolves whole: the same scores and the same costs and deliveries, with the walk time worked out from path length. It must keep crawler survival, so wisdom and deaths in the away note are honest, and so it must also model Berries regrowing from growth blobs.

### Built in 7b

*Dec 4, branch `claude/crawlers-7b-ef2191`, headless (Core and tests, nothing drawn).* `Core/Crawlers.cs`: the base crawler type, its health and drain, its preference (Wander only), the brain (lowest score wins, ties to the first in the type's list) and the five base commands, ported from the old code. Each command is a class (`Command.All`) holding no state of its own, so it fills the crawler's plan with phases (walk a path, loop about a part, stand still), each ending with an action. Research, Power, Breed, Dance, Tend, Ponder, Bless, Buff and Execute are already in `CommandKind`, and 7d and 7e add each one as a class and a type's `Commands` entry. Crawlers walk only main parts, never fruit. Paths are a breadth-first search, and the neighbours are tried in a fixed order: parent first, then branches. Wander picks a random neighbour, as the doc says (the old code took the first link). The dice belong to the colony, seeded from the garden's seed. Numbers are in `Tuning` (Crawler…), per second.

- **Clock.** The crawlers run in the economy's steps (0.375 s), and each phase carries its leftover time into the next, so their clock is exact whatever the step. 7c eases the bodies between steps. In a catch-up (`Colony.Coarse`) a walk resolves whole: its time is its length ÷ the speed, and the crawler stands where it set off until it arrives. Scores, claims, loops, grabbing, eating and the drain run as live.
- **Rules.** A crawler is born at a Home as the Home finishes growing (an emerging bud, `GrowBranch` or `--home`) when there are fewer crawlers than Homes. A prune or a wildflower ending kills any crawler on a removed part or stepping onto one. A grabbed Berry leaves the plant at once, so its slot frees and growth blobs can regrow it, and it is used up when eaten. A path that crosses a part cut later makes the crawler Frustrated ("stepping"), and it drops what it carried.
- **Save.** `GardenSave.Crawlers`, an optional field on version 9 (7f settles the version): type, preference, health, the part it stands on, and `Flagged`, reserved for Execute. It's null when there are none. A loaded crawler starts on Idle, on the core if its part is missing.
- **The tuning target** (Jeremy, Dec 4): **one grove feeds one crawler, with a margin.** Food is not meant to be plentiful. Homes need groves, about one each.
- **The test garden** (`FoodGateTests`). A garden that the pacing runs' Medium player has tended for 7 days from planting (seeds 1 to 3): about 18 stems, 7 generators, 10 labs, the Hub, 50 main parts and 120 fruit, every link used. **One grove** (`OneGrove`): the garden cut down to a single basic grove. Every other part that sends growth blobs or bears Berries is swapped for a lab, so an untended garden can't grow a second grove. Then a Home goes in place of the lab nearest the grove ("near", 2 to 4 links away) or farthest from it ("far", 10 to 16). Each of the 8 groves is tried in turn, its Home's crawler born with it, and the garden is then left alone. **The full garden** (`Stable`): the same 7-day garden with all its 5 to 7 grove kinds and K Homes.
- **One grove's supply.** A Home near the grove, its Berries picked as they ripen, grows **43 to 92 Berries an hour (63 on average)**. A far Home grows about 7, because blobs wander at random and fade after 30 links, so **a Home must stand within a few links of its grove.** In the full garden, with several groves and nothing else for the blobs to fill, a Home grows 125 to 300 an hour.
- **Lifespan: 140 s from full to empty** (Jeremy, Dec 4, changed from 3 minutes; `Tuning.CrawlerLifeSeconds` 140; about 1.7 times slower than the old 83 s). A crawler eats about **40 Berries an hour**: 1.6 times the average grove's 63, but under the weakest well-powered groves (43 and 58). In the one-grove sweep at 140 s (`FOODGATE=3`, a day alone), **3 of 8 groves lost their crawler** (the dim one and two weaker well-powered ones), against 1 of 8 at 3 minutes and up; at 2 groves to 2 crawlers, 7 of 16 starved. So at 140 s a weak grove needs help (a second grove, or a Home closer in) to keep its crawler, which the pillar Never punishing asks a stable garden to do. The numbers below are the 3-minute run's.
- **At 3 minutes** (the first pick; the drain 1/180 a second, about 2.2 times slower than the old 83 s). Only the drain moved: Eat below 0.5 health, +0.65 a full Berry (`EatRatio`) and breeding past 1.25 keep their old values. So a crawler eats a Berry about every 2 minutes, **31 Berries an hour**: a margin of 2.0 times on the average grove and 1.4 times on the weakest well-powered one. In a day alone, one grove fed its crawler at every lifespan from 3 minutes up. At 2 minutes (46 an hour) three of eight starved, so one grove feeds one crawler down to about 3 minutes. One grove also fed **two** crawlers at 3 to 10 minutes. The options were **3 minutes** (chosen), **4 minutes** (23 an hour, 2.7× on average, 1.9× at worst) and **6 minutes** (15 an hour, 4.1×, 2.8×). Every far Home's crawler starved at every lifespan: born full, it died before its Home's first Berry ripened.
- **Risks the sim found.** (1) **Power, not motes.** A Home on a dim branch sat at about 52% power: in the full garden two of 31 lab spots, both on the Hub's far side, and in the one-grove sweep one grove of 8. A part feeds its fruit only from 60%, so its Berries hung at 0% and never ripened, and the crawler starves beside its food. Possible answers (not built): a heavier power weight for Homes (as Bloomlings have), or the Home card saying its Berries aren't ripening. (2) **Distance.** A Home far from every grove can't feed its crawler, and a newborn crawler starts with an empty Home. The Home card, or the bud button's hint, could say so. (3) **Pruning.** The pacing player's routine prunes (moving labs, making room) killed all three crawlers in each full garden within three days. Crawlers wander everywhere, and a dead one is not replaced. Real players will see them (7c), but a respawn after a delay (already noted under Homes) may be needed.
- **Catch-up against live, over 72 hours.** The stable gardens at an 83 s life: all crawlers alive in both, with 15,458 / 15,307 / 15,423 Berries eaten live against 15,460 / 15,232 / 15,477 caught up. At 4 minutes: 5,318 / 5,175 / 5,120 against 5,316 / 5,166 / 5,119. A test holds the small garden to equal survivors and deaths and Berries eaten within 5%.
- **Cost** (a 250-part garden, Debug build, i7-12700H). An economy step costs about 33 µs without crawlers. Ten crawlers with no food in reach (a path search for every Eat and Starving) add about 37 µs a step, thirty add about 118 µs. Fed crawlers add under 1 µs each, and the coarse step costs about as much as the fine one. A 72-hour catch-up of the stable garden takes about 9 to 15 s in all, almost all of it the garden's own economy.

### Built in 7d (carrying)

*Dec 4, branch `claude/crawlers-7d-carry-90ec57`.* The two carrying jobs, Research and Power, and the jobs learned. Breed, Dance, Tend, Ponder, the Shaman, buying on the skill map and wisdom come later.
- **Jobs learned.** `Colony.Learn(job)` is what the skill map will call. A job learned joins every crawler's commands after its type's own (`Colony.CommandsOf`; ties still go to the base commands), and joins the preference pool (`Colony.PreferencesOf`). Newborns may roll it; a crawler alive keeps the love it was born with. Only jobs with a command so far can be learned (`Colony.IsJob`: Research and Power for now); the Shaman's are its own (`CrawlerType.LearnsJobs`). Saved as `GardenSave.Jobs`, an optional field on version 9 (null when none), in the order learned.
- **One carry, two jobs** (`CarryCommand`, after the old ResearchCommand and PowerCommand). The crawler walks to the nearest part bearing a ripe fruit of its kind, claiming one as it sets off. It grabs it (1 s; the fruit leaves the plant at once, so its part loses the +10% until another grows), walks it to the nearest part it may deliver to, hands it over (0.5 s, the old tween) and delivers. No ripe fruit in reach: Frustrated. The scores have no jitter, as in the old code.
- **Research** (purple). It scores 20 with no ripe Note. Otherwise it scores 1.15 − min(1, ripe Notes ÷ the Notes every Note-bearing part can hold) × 0.5, −0.10 when loved. It carries a Note to the core and delivers its power × 0.5 as genes through `Garden.Deliver`, so they count as any gene reaching the core does: the balance, the lifetime total and the tracking history (the hourly genes in exports and the Bloomling log). They never reach the Hub. The old command carried to the Bloomling, and scored 20 without one; here the core is the goal, and it's always there.
- **Power** (yellow). It scores 20 with no ripe Watts. Otherwise it takes the lower of two scores, −0.10 when loved: the nearest Bloomling's 0.25 + 0.85 × its fill, or the nearest part under 50% weighted fill's 0.5 + that fill (fill × `PowerWeight`). It carries a Watts to the nearest Bloomling at 120% or less, or to a part (not a Stem, as in the old code, so a Big Stem counts) under 70% weighted fill. It adds the fruit's power × 2 to that part's power, uncapped as in the old code (past full, it flows on). With nowhere to take it, it hands the Watts over where it stands. That follows the old `cancelPath`'s intent: the old code nulled the fruit just before, so its Watts was in fact lost.
- **Losing it.** A crawler that dies (starved, or pruned under it) loses what it carries. So does one whose path is cut ahead of it: it is Frustrated "(path cut)", and the fruit fades where it was dropped. The fruit is never put back.
- **On screen.** A carried fruit trails its crawler along the stems (the old `fruitSpeed`: 0.95 of the gap kept each 1/60 s). It shrinks to nothing as it is delivered, as a meal does (`Phase.UsesUp`).
- **Catch-up.** The jobs are made of the same phases as Eat (walk, stand), so a coarse step resolves them whole with no new rules. `FoodGateTests.ACatchUpAgreesWithLivingThroughItWhileCarrying` runs the small garden with a lab, both jobs learned, live and caught up over 72 hours (seeds 1 to 4). It has two cases:
  - **As it is.** Survivors 8 / 8, starved 4 / 4, Berries eaten 30,720 / 30,716, Notes delivered 22,344 / 22,352. No Watts are carried: nothing there drops under half full.
  - **With a sink.** A Bloomling whose evolution needs 1,000,000 power, and crawlers that never tire. The sink drains the Homes, so their Berries stop ripening. Notes 20,150 / 20,210, Watts 6,447 / 6,408.
  - The test holds survivors and deaths equal, and the counts within 5%.
- **What play may show** (from the sims, for Jeremy's playtest):
  - With ripe Notes on the labs, Research scores 0.65 to 1.15 and beats Wander and Idle (1 to 1.15) almost always. Six crawlers taught both jobs spent nearly all their time researching, and none wandered.
- **Superseded Dec 5** (Jeremy): crawlers only researched and ate, as above, so the lowest-score pick became a roll by weight, with Research and Power reweighed (see Brain and the command table). The two notes above give the 7d scores as built.
  - Power has work only where a part falls under half full for its weight, or where a Bloomling is still filling (0.25 + 0.85 × fill beats Wander below about 88%). In a well-powered garden its crawlers rarely move a Watts.
  - Notes give 50 genes each (draft, see Open).
  - The Garden card's gene rate is worked out from the labs' blobs and the plant's shape, not counted from deliveries, so it doesn't include the crawlers' genes. Adding them would need a rate counted over recent minutes.
- **Dev aid:** `--jobs=research,power` or `--jobs=all` teaches the jobs at once (see godot/README.md). On a `--profile` save they stay learned.

### Built in 7d (jobs)

*Dec 5, branch `claude/crawlers-7d-jobs-a0f29b`.* The other four learned jobs, Breed, Dance, Tend and Ponder, with their weights (Jeremy, Dec 5; see the command table), and a minimal wisdom counter. The Shaman's jobs, the skill map's buying and Tend Refresh come later.
- **Weights changed with them** (Jeremy, Dec 5): a loved command is **×3** (was ×2), and Research's weight is **20** × the share of Notes ripe (was 30, "too common"). In the stable garden (seeds 1 to 3, 3 or 6 Homes near the groves, an hour sampled: `FOODGATE=4`) the core sat at 97 to 99%, 12 to 29 Berries ripe, 1 to 7 fruit forming and no buds (the garden at its caps), and 30 to 87% of the Notes ripe.
- **Breed** (`BreedCommand`). It eats as Eat does, Berry after Berry, until it is past its breeding health (1.25), and ends; the next step the colony's rule halves its health and a child is born. One child a Breed (Jeremy, Dec 5): the old command ate on to `BREED_AT` 1.5, but the halving at 1.25 came first, so it would breed again and again while Berries lasted. No Berry in reach: Frustrated.
- **Breed's weight: the food supply** (Jeremy, Dec 5: "building more homes doesn't support more crawlers, building more groves does"; the rule needn't be one a player reads, as long as it makes sense). The colony counts the growth blobs that reach a Berry-bearer (a Home or Lumber Grove) powered enough to ripen fruit (60%), the first one on each blob's walk, whether or not it has room (`Garden.Walk`, `Colony.FoodBlob`), minute by minute over the last hour on the garden's clock. A blob is 1/10 of a Berry, so that is the Berries the garden could grow for its crawlers (`FoodSupply`). Berries actually grown can't be the measure: a fed colony keeps its Homes full, and full Homes grow nothing, so it reads what is eaten and never more. Demand is a crawler's drain ÷ a full Berry's worth (`BerriesNeeded`), so Longevity and Eating will raise the colony's size by themselves. The weight fades to 0 as the colony nears S ÷ (d × 1.25). **The Starving brake:** for 10 minutes after any crawler goes Starving or starves, none breeds. The blob count and the brake's clock are saved (`GardenSave.Food`, optional on 9).
- **Dance** (`DanceCommand`). It walks to the core and hops on it 7 times, a second each; each hop adds 1/20 of the core's store (the old 0.25 a tick, 15 a second, into the old core's 300). On an 800 core that is 40 a second, 280 a dance, uncapped (Jeremy, Dec 5): past full, the core sends it on. A dancer that dies mid-dance gives only the hops it finished.
- **Tend** (`TendCommand`). It walks to the nearest part forming a fruit or a bud, stands 3 s, then adds 0.3 growth (three growth blobs) through the garden's own growth rule (`Garden.Tend`), so it can complete the fruit or bud. If it finished or was cancelled on the way, nothing. Its weight's share: the empty fruit slots plus the buds forming, over the garden's fruit slots (Jeremy, Dec 5: "empty fruit + links"; read as buds forming, since a free link in a capped garden can't grow).
- **Ponder** (`PonderCommand`). It stands 10 s where it is.
- **Wisdom** (`Colony.Wisdom`, `WisdomEarned`). Every living crawler earns 1 a minute; a pondering one earns 0.5 a minute more for the time it stands. Earned within the economy steps, so a catch-up counts it as living through it would. Saved as `GardenSave.Wisdom` and `WisdomEarned`, optional fields on version 9 (null before any is earned). No spending yet. The Crawlers window's header reads "5 live · Wisdom: 134 (+5/min)".
- **Plumbing.** All six jobs are `Colony.IsJob`, so `--jobs=all` teaches them. They are made of the same phases (walk, stand), so the coarse catch-up resolves them whole with no new rules.
- **Catch-up against live** (`FoodGateTests.ACatchUpAgreesWithLivingThroughItWithEveryJob`, the small garden with a lab, all six jobs, seeds 1 to 4, 72 hours). Survivors and deaths agree exactly, births and the counts within 5%:
  - **As it is:** alive 11 / 11, starved 1 / 1, bred 0 / 0 (the small garden's supply feeds no more), Berries eaten 37,544 / 37,741, Notes 14,833 / 14,840, Watts 21,870 / 21,876, dances 16,440 / 16,445, tends 96,543 / 97,266, wisdom 52,336 / 52,507.
  - **With the sink** (crawlers that never tire): alive 36 / 36, bred 24 / 24, Notes 31,682 / 31,627, Watts 74,053 / 74,111, dances 69,018 / 69,078, tends 195,319 / 195,542, wisdom 177,438 / 177,441.
- **Breed against the food gate** (`FOODGATE=5`, `FoodGateTests.BreedFoodGate`, 72 hours alone, caught up; "most" is the most alive at once, sampled each hour).
  - **First, the rule as first agreed** (10 × R ÷ (R + 2C), 0 when C ≥ R) **overran the food.** It counted the Berries ripe now, a stock of 12 to 29 in the stable garden, not the supply. The colony grew to about the stock, then starved in waves. In the stable gardens: Breed alone 22 / 19 / 14 alive, 69 starved; all six 18 / 12 / 10 alive, 281 starved. One grove: no crawler left in 8 of 8. A cap of 2 × Homes fed the stable gardens, but Homes don't make food (Jeremy), so the rule became the supply above. Counting Berries actually grown bred nothing at all (see why above).
  - **The supply rule:**

  | 72 h alone | One grove (8 gardens, 1 Home, 1 crawler) | Stable garden (3 gardens, 3 Homes) |
  | --- | --- | --- |
  | No jobs | 5 of 8 gardens keep their crawler, 3 starved | 3 / 3 / 3 alive, none starved |
  | Breed, margin 1.25 | 4 of 8 keep one or two: 20 bred, 23 starved | **16 / 14 / 12 alive, 33 bred, none starved** |
  | All six, margin 1.25 | none left in 8 of 8 (5 bred, 13 starved) | **9 / 9 / 8 alive, 17 bred, none starved** |
  | Breed, margin 1.5 | 4 of 8 keep one: 14 bred, 18 starved | 13 / 11 / 10 alive, 25 bred, none starved |
  | All six, margin 1.5 | 1 of 8 keeps one | 8 / 8 / 7 alive, 14 bred, none starved |

  - **A stable garden feeds its breeding colony** at either margin: 3 crawlers grow to 8 to 16 over three days with none starved. The count was still rising at 72 hours in most gardens, slowly (about one birth every 4 to 5 hours).
  - With all six jobs the colony stays smaller: crawlers spend their time on jobs, and Breed is one weight among eight.
  - **One grove** mostly can't afford a second crawler (two need 2 × 40 × 1.25 = 99 Berries an hour of supply, and one grove gives 43 to 92), but a strong grove breeds now and then and the pair can starve together: 4 of 8 one-grove gardens lost every crawler, against 3 of 8 with no jobs.
  - **With all six jobs, one grove loses its crawler** almost always (8 of 8 at 1.25), with or without breeding (5 bred in all). Not traced; one guess is Power carrying the only grove's Watts away, which slows its growth blobs.

### Built in 7d (the skill map)

*Dec 10, branch `claude/crawlers-7d-skillmap-e42751`.* The skill map in play: opened, bought, saved, alerted and journalled. What the nodes do is in Built in 7d (the skill effects), below.
- **Owned and bought.** The colony holds the purchases (`Colony.Skills`, a `SkillState`: the rules only, the wisdom is `Colony.Wisdom`). `Garden.BuySkill(node)` buys a node next to one owned if the wisdom covers the next node's cost, takes that from the balance (not from `WisdomEarned`, a lifetime total), and logs it. **The read path** for the jobs and stats is `Colony.Owns(Skill)` (the hub always owned).
- **Save.** `GardenSave.Skills`, the nodes bought in order (the hub left out), an optional field on version 9 (null when none). A loaded colony owns them and pays the next node's price.
- **Opening it.** A Home's toolbar has a skill-map button (a small graph: a hub ring with nodes off it), lit while the map is open, as the Hub's upgrades button is. The Crawlers window's header has the same glyph as a control before its ✕ ("Skill map: spend wisdom"). Either opens and closes it; it opens in the middle of the screen the first time, then where it was left. Its header reads the colony's "Wisdom: 134 (+5/min)".
- **Buying in the panel.** Tapping a node selects it (its name, effect and cost under the map); a buyable node shows **Buy**, dimmed while the wisdom falls short ("Cost 120 wisdom · 40 more"); a second tap on a selected node also buys it. With nothing selected the strip reads "3 / 41 learned" and the next node's cost, or "Every node learned".
- **The alert** (see Alerts): while `Colony.SkillAffordable`, a ring in the Home's ink on the oldest Home (where the map opens). One Home, not every Home, so a colony of many Homes doesn't flicker; the Crawlers window's button has no dot.
- **Journal.** "Skill learned: Research" (`JournalKind.Learned`, in the Home's ink in the Almanac), and a playtest-log event with the cost and the wisdom left. The away note shows nothing new (nodes are bought only by the player).
- **Dev aid:** `--skillmap[=PRESET]` now opens the real map, first granting the colony PRESET's nodes unpaid (none, the default, early, mid, late or all; saved on a `--profile` save); `--wisdom=N` sets the colony's wisdom; `--skillsel`, `--skillhover` and `--skilllabels` as before; `--wisdomrate` is gone.
- **Done in 7f:** the export's wisdom spent, and the away note's "The crawlers gained 240 wisdom." (see Built in 7f).

- **Prettier (Dec 15, Jeremy, after playtest 3: "make skill map more pretty").** Of three mocked looks (lit paths, vines, tidy rings) Jeremy picked **vines**: the links are gentle curves, all bending the same way round the hub, drawn in their two nodes' colours (full between owned nodes, half to a buyable one, faint among the locked); each branch sits on a soft round wash of its colour, stronger as more of it is learned (the names' patches take the wash's colour under them); a locked node is faintly ringed in its branch's colour; and the hub is a flower, a leaf-shaped petal for each of its four jobs, evenly spaced a quarter turn apart and turned as near as they go to their jobs ("even out the petals"), filled once that job is learned, outlined until then, round a dark heart. Layout, labels, costs and rules unchanged (`SkillMapPanel.cs`).
- **The ring (Dec 16, Jeremy).** The graph above, with 8 new nodes (Learning, Chorus, Last rites, Strong backs I and II, Greenstep I and II, Devotion) and the base rule that carrying slows a crawler. Laid out as an angle and a distance from the hub for each node (`SkillGraph.Ring`), each nudged by a fixed roll of its own, up to 6° round and 16 units out or in, so the map looks grown rather than drawn (Jeremy: "too tidy and symmetric"); of three stronger mocks (wild jitter, a swirl, uneven slots) Jeremy kept this one. A few nodes are then placed by hand, from his markup (`SkillGraph.Placed`): Research II forks (Learning up-left, Research III up-right), Longevity out to the left of Breed, the Elite's group a square, Speed running out to the right, and the Shaman's Bless II straight down with Extra Shaman off it and Buff between, clear of the Execute link; Greenstep up and Tend's chain and Strong backs II out to the right, to make room for names; and a few names pinned to a side (`SkillGraph.NameSide`: Greenstep I, Speed I, Strong backs I, Devotion and the Elite to the right, Breed and Elite Health below, Longevity I and Extra Elite to the left, Learning above; the Elite and its square nudged left, Tend Refresh inward); the Shaman's group a cool near-white so it parts from Dance; the hub's flower has eight petals: a large one for each main job and a small one behind, between them, for each second job. The rules: `Crawler.CarryScale` (set from `Colony.CarryScale`, as Speed), `PlantNode.Trodden` (Greenstep: set as a crawler walks onto a part, a whole coarse walk's parts as it arrives; counted down with the economy; raises `Garden.TransferPerSecond`; not saved), `Colony.LoveFactor`, `Colony.ChorusScale`, and Learning and Last rites in the Research delivery and `Colony.Kill`. Tests: `RingSkillsTests`, and `SkillMapTests` for the graph. Not measured: the pacing of a map twice as dear, and what carrying at 70% does to the gene flow and Charge.

### Built in 7d (the skill effects)

*Dec 10, same branch.* Jeremy's numbers for every node (the table under Wisdom and the skill map), built for all but the 7e nodes. They are in `Tuning` (`Skill…`) and read through `Colony` (its SKILLS section), each a chain's levels added on the base (II and III: twice the step, not compounded). A node granted without paying (a loaded save, `--skillmap=PRESET`) has its effects too (`Colony.Grant`).
- **Jobs.** Research, Ponder, Power, Dance, Tend and Breed each teach their job (`Colony.JobOf`, then `Colony.Learn`, as `--jobs` does).
- **Job boosts.** Research II, III: `Colony.NoteRatio` (0.1 × 1.15, × 1.30). Ponder II, III: `PonderWisdomPerMinute` (0.5, 0.7, 0.9). Power II, III: `ChargeBonusNow`, set on the part as it's charged. Dance II, III: `DanceShareNow`. Tend II, III: `TendBoost`, set on the grove as it's tended (`PlantNode.TendBoost`). Wisdom+: `BaseWisdomPerMinute` (1.2). Idle to Ponder: `WanderWeight`, `IdleWeight`, `PonderWeight`.
- **Full health** (Jeremy, Dec 10). A crawler's full health is its type's (1) × Sturdy (`Colony.MaxHealth`; 1.15, 1.30, 1.45). A crawler born at a Home starts with it; it eats below half of it (`EatBelow`) and breeds past 160% of it, 125% with Breed II (`BreedAbove`). The drain stays a fixed amount a second (Longevity slows it), so a sturdier crawler lives longer between meals. The list and card still show health against 1 ("115%").
- **Breeding: 1.6, and only by the Breed job** (Jeremy, Dec 10: Breed at 160%, Breed II at 125%; was 1.25). Before, nothing but Breed could take a crawler past 1.25, since one Berry from under 0.5 peaks about 1.15. With Eat eating on (below), a crawler can now pass 1.6 by eating (0.35 + 0.65 = 1.0, then a second Berry: 1.65). So only a Breed breeds (Jeremy, Dec 10: "only on Breed"): a Breed that ends past the line marks the crawler (`Crawler.BreedDue`, not saved), and the colony's rule halves it and a child is born the next step, as before, once. A crawler past the line by eating doesn't breed, so every birth goes through Breed's food rule. A Elite never gets the Breed job (7e).
- **Eat eats on** (Jeremy, Dec 10). At the part it reached, after each Berry, it eats another while it is at or under full health and an unclaimed ripe Berry is left there. Breed already ate on, from part to part, to its line.
- **Speed** (`Crawler.SpeedScale`, set by the colony on every crawler as a node is gained, and on each one born or loaded). **Eating** (`Colony.EatRatio`: a full Berry 0.65 + 0.10 each). **Longevity** (`LongevityScale` on the drain). Breed's food rule follows both: `BerriesNeeded` is the drain ÷ a Berry's worth, so Longevity and Eating raise the colony the supply feeds by themselves.
- **Inert until 7e:** the Shaman, Bless II, Buff, Execute, Extra Shaman, the Elite, Elite Speed, Elite Health, Extra Elite and Tend Refresh. Built in 7e (below).
- **Tests:** `SkillEffectsTests` (each effect, the chains adding, the thresholds with Sturdy, only the Breed job breeds, speed on alive, born and loaded crawlers), and `CrawlerTests` for eating on.
- **Not measured:** none of this has been run in the sims (`FOODGATE`, the node-worth aid). Breeding at 1.6 should make colonies smaller than in the tables above, which were run at 1.25.

### Built in 7e

*Dec 10, branch `claude/crawlers-7e-35a950`.* The Shaman and the Elite (the old Chieftain, renamed by Jeremy, Dec 10: its nodes Elite, Elite Speed, Elite Health, Extra Elite; a save holding the old names loads them as these), and the rest of the skill map: every node now acts. Numbers in `Tuning` (THE SHAMAN AND THE CHIEFTAIN), read through `Colony.Owns`.
- **The types** (`CrawlerTypes.Elite`, `Shaman`), from the old CrawlerData. **Elite:** 1.5 health, 0.75 of the drain (hungry at 75% of the rate), 1.5 the speed; it learns every job but Breed (`CrawlerType.NeverLearns`: not in its commands or its loves). **Shaman:** 1 health, 0.65 of the drain, 0.7 the speed; commands Wander, Idle, Eat, Frustrated, Starving and Bless, then Buff and Execute once owned; it may love Wander, Bless, or Buff once owned (Execute isn't lovable); it learns none of the colony's jobs and never breeds. Wander and Idle repeat once, as the old Shaman's.
- **Being born** (`Colony.NextType`, the old `determineNextCrawler`). A crawler born at a Home or by a Breed is a random type of those available: the base crawler always, the Elite and the Shaman once owned and while fewer than their count live (1, +1 with Extra Elite or Extra Shaman). The dice are rolled only with a choice to make, so a colony without them runs as before.
- **Elite Speed and Elite Health:** the Elite's own +50% each (speed 1.5 to 2.25 the base crawler's, full health 1.5 to 2.25), with Speed and Sturdy on top. A reading of "+50%"; the other reading, added on the base crawler's (1.5 to 2.0), is a one-number change.
- **Bless** (Jeremy, Dec 10): weight 60 while another crawler not blessed now stands on the Shaman's part or the next one (×3 loved), else 0. The Shaman casts 2 s where it stands on one of them (one on its own part first), the crawler isn't paused, and if alive it is then 25% faster for 30 s (35% with Bless II). Not saved.
- **Buff** (Jeremy, Dec 10): weight by the links to the nearest part that takes a buff and has none, or under 5 s of one: 60 at 1 link or less, 40 at 2, 20 at 3, else 0. It walks there and in 2 s buffs it as a Buffer's mote would (`Garden.Buffs`: 30 s, the Hub's and Comet's rules included).
- **Execute** (Jeremy, Dec 10: weight 100, rolled, while a flagged crawler waits that no other Shaman is after). The **Execute** button (called Flag, and on the crawler's card, until playtest 3, Dec 14) is a faint ✕ at the end of each row of the Crawlers list (with Execute owned; on a Shaman too since playtest 3, Dec 14: no other Shaman seeks it, and once its job ends it turns red, Get Executed, its action reading "Sepuku", trembles 2 s and dies Executed by its own hand), red once marked; one click marks it, with no confirm step (Jeremy, playtest 3, Dec 14: the confirm widened it into a word and resized the panel) (`Garden.FlagCrawler`, a playtest-log event). A second click takes the mark back until a Shaman starts the job: until one has chosen it, or, for a marked Shaman, until it takes Get Executed (Jeremy, playtest 3, Dec 14; `Colony.CanUnflag`, `Garden.UnflagCrawler`, an "Unflagged" playtest-log event). The Shaman picks the nearest flagged crawler and follows it a link at a time; the victim carries on with its job, and when it next picks it takes Get Executed (red) and waits where it stands while that Shaman is after it, trembling only once the Shaman is within 2 links (Jeremy, playtest 3, Dec 14: before, it dropped its job at once and trembled from the start). On its part, the Shaman waits for that (0.5 s at a time), then takes 2 s (it hops on it twice), the victim's health goes to −100 and the colony's rule kills it the next step (`DeathCause.Executed`, which isn't starving, so Breed's brake ignores it), and the Shaman loops back and rests 0.55 s. A Shaman that turns to anything else (hunger, a cut path) or dies lets its victim go, and another may seek it. The card says "Executed by the Shaman"; a marked crawler's card has an "Execute: marked" row in `Danger`, and in the Crawlers list its type is in `Danger` and its ✕ red.
- **Tend Refresh** (Jeremy, Dec 10: the whole life clock). An Ember or a Comet Bloom joins Tend's targets (untended first, nearest first, with the groves), and while one is tended its life clock stops (the Comet's 10 active minutes too). Tend's weight is unchanged (the share of fruit missing).
- **On screen.** A blessed crawler's card shows "Blessed: +25% speed, 24s". A Shaman casting Bless shakes a little, as Frustrated does; a victim trembles the same way.
- **Catch-up** (`FoodGateTests.ACatchUpAgreesWithLivingThroughItWithTheShaman`: the small garden with a lab, crawlers that never tire, a Shaman and a Elite, one crawler flagged, seeds 1 to 4, 24 hours): alive 16 / 16, executed 4 / 4, blessed 15,791 / 15,368, buffs 26,404 / 26,377, Notes 8,355 / 8,337. A blessing doesn't re-time a walk already under way in a coarse step, which is why blessings run about 3% short there. The known failing case (`WithEveryJob`, `sink: False`) is unchanged: alive 9 / 12, starved 27 / 19, bred 24 / 19.
- **Tests:** `ShamanTests` (the types and their counts, the Elite's stats and boosts and no Breed, the Shaman's commands and loves, Bless, Buff's weights and its buff, Execute and its flag, a victim let go, the save, Tend Refresh).
- **Dev aids:** `--shaman` and `--elite` (the node granted, and Buff and Execute for the Shaman; one born at the first Home), `--flag` (the first base crawler flagged).
- **Not measured:** what the Shaman and the Elite are worth (`FOODGATE=9`'s node-worth aid hasn't been run with them). With Bless at 60, or 180 loved, a Shaman with crawlers near it blesses most of the time.

### Built in 7f

*Dec 10, branch `claude/crawlers-7f-1e7ada`.* The crawlers in the records: the save version settled, the journal, the Codex, the away note, the playtest log and the export.
- **Save: still version 9, every crawler field optional.** `SaveFile.Version` must match exactly, so a bump to 10 would set aside every save from 7a to 7e (and every save of the playtests). The crawler fields have been optional on 9 since 7b, and a save without them is a garden with no crawlers. New in 7f, also optional: `GardenSave.CrawlerTotals` (`ColonyTotalsSave`: born, bred, deaths by cause, Berries eaten, Notes and Watts carried with their genes and power, dances and their power, tends, blessings, the Shaman's buffs, executions; null before any crawler was born or died), `TrackingSave.CrawlersFound` (each crawler type's first birth), and ten crawler columns on each hourly `Snapshot` (0 in older ones). A save from before 7f counts its crawlers' types as found as it loads (no journal moment) and its totals start at 0. The Chieftain's old name loads as the Elite in `CrawlersFound` too.
- **Journal.** Already there: "Home Node bought", "First home emerged" (a kind's first) and "Skill learned: X" (7d). New: each type's first birth, "First crawler born", "First Elite born", "First Shaman born" (`JournalKind.First`). A save's crawlers are not births.
- **Codex.** A **Crawlers** section after Fruit, for the types born so far, in the order first born: a circle in the newborn's orange (a body's colour after that is its command's, not its type's), the type's words (`CrawlerType.Description`) and "First born day 2, 14:05". The Home's words lost "will": "Where crawlers live: one is born as it grows, while crawlers are fewer than Homes."
  - Crawler: "Born at a Home. Eats Berries, and earns wisdom for the skill map while it lives. Works the jobs the colony has learned, and loves one of them. Dies if it can't find food."
  - Elite: "A stronger crawler: half again the health and speed, and hungry at three quarters of the rate. It can't learn Breed. One at a time, two with Extra Elite."
  - Shaman: "A slow, long-lived crawler that works for the others: it blesses crawlers near it with speed, and with its skills buffs parts and executes the crawlers you flag. It never breeds. One at a time, two with Extra Shaman."
- **Away note** (after the Hub's points, before the journal's moments): "2 crawlers were born.", "A crawler starved." / "The Shaman executed 2 crawlers." / "A crawler died with the part it stood on." (away, only a wildflower's end takes a part), "The crawlers carried 1,234 genes to the core.", "The crawlers gained 240 wisdom.", and "A new skill can be learned: open the skill map from a Home." when one became affordable while away (not when it already was). The genes carried are also in "genes reached the core".
- **Playtest log** (`-events.csv`): an event `Crawler` for each birth and death: "Born: a crawler that loves to Research at a home, 4 alive", "Bred: …", "Starved: an Elite that loves to Tend, 3 alive", "Executed: …", "Pruned: …". With the 7d "Skill" and 7e "Flagged" events.
- **Export.** `-hourly.csv` adds homes, crawlers, crawlers_born, crawlers_died, berries_eaten, crawler_genes, crawler_power, wisdom, wisdom_earned and skills_learned. The totals add crawlers_now (and by type), crawlers_born, _bred, _died, _starved, _pruned, _executed, berries_eaten, notes_carried, crawler_genes, watts_carried, crawler_power, dances, dance_power, tends, blessings, shaman_buffs, executions, wisdom, wisdom_earned, wisdom_spent, skills_learned and jobs_learned.
- **Tests:** `RecordsTests` (the firsts and the Codex's types, the log's births and deaths, the away note's lines, the export's columns, the round trip, and a save from before 7f loading).
  `CrawlerTests.CrawlersSurviveTheSaveAndStartOnIdle` now expects the saved birth count back (was 0). The known failing case (`WithEveryJob`, `sink: False`) is unchanged: alive 9 / 12, starved 27 / 19, bred 24 / 19.
- **Not checked on screen:** the Codex's Crawlers section and the away note's new lines haven't been seen in the game (no visible run was made).

### Balance goals (Jeremy, Dec 9-10)

- **A crawler is worth about one node.** Measured against a node with every Hub path at its top level, and a crawler with no skill-map upgrades. Crawlers unlock after the Hub, so they only meet mature gardens. They should let more labs exist and make the whole garden more efficient, not replace its standard parts.
- **The Home and grove requirements stay as they are for the base crawler unlock.** Crawlers against nodes, with the Homes and groves they need counted in, is balanced later.
- **Where the jobs stand** (`FOODGATE=9`, `FoodGateTests.NodeWorthAid`, Dec 10). The test garden is the smart player's 7-day garden, seeds 1-3, with the Hub maxed. A Home takes a lab's place, with 3 crawlers that never tire. Each job is compared with the same Home and no job, over 6 hours and 3 sets of crawler dice. Worth is in average parts per crawler, by the genes reaching the core and Hub:
  - **Research** (0.1): **+1.1**. Crawlers research about 37% of the time.
  - **Power** (charge +30% for 4 minutes): **about +1**, from a single run per seed.
  - **Dance** (half the core's gen a second, split evenly over every part while it dances; weight 5 + 20 × (1 − garden fill)): **+0.5**, "close enough". Crawlers dance about 30% of the time.
  - **Tend** is meant to be weaker than the rest. It doubles a grove's growth blobs for 7 s, weighed by the fruit missing. Alone it has no work, since nothing empties the fruit slots. It earns its keep beside the jobs that take fruit.
- **The garden's own noise is large.** One run's worth swings by about ±0.5 node per crawler, because any change sends the garden's own dice down another path. Judge from the mean over seeds and dice (`NODEREPEATS`), never one run. The aid's controls show that crawlers don't touch the garden except through their jobs: Dance with no power matches no job exactly.
- **Not saved, on purpose** (Jeremy, Dec 10): a Wattkeeper's charge and a tend under way are lost on reload.
- **Left failing** (Jeremy, Dec 10): `ACatchUpAgreesWithLivingThroughItWithEveryJob` (`sink: False`). Alive, eaten and every job's count agree. Starved and bred differ, about 19 / 9, since Dance spreads its power through the garden. **Wider since the skill effects** (breeding at 1.6, Eat eating on; same branch): fine against coarse, alive 9 / 12, starved 27 / 19, bred 24 / 19, eaten 38,342 / 44,341, Notes 14,761 / 17,264, Watts 14,054 / 16,707, dances 30,576 / 38,890, tends 81,976 / 92,777, wisdom 47,390 / 55,086. The sink case still agrees (alive 36 / 36, bred 24 / 24). Not traced.

### Decided in the 7g design (Jeremy, Dec 10)

The Home's Hub path, its two wildflower variants and the Orchard, designed in a chat before the build. Every number is a placeholder for the sim tuning pass and the playtest. Built Dec 10 (see Built in 7g, below).

**The Home's Hub path** (basic: 5 levels, milestones at 3 and 5, costing 1, 1, 2, 1, 3 points).
- **Upkeep.** The Home's base upkeep rises from the 7a draft's 4 a second to **10** (a draft; Jeremy, Dec 10, after 8 gave a floor of 1.6, too cheap); each level takes **8% of the base** (0.8 a second) off, so a Home with its own path maxed costs 6. The point: with the base at 4 a level saved nothing worth buying.
- **Berries.** Base 3, **+1 at level 3 and +1 at level 5** (5 in all; the milestones' levels include the 10% as well).
- **No growth boost** (Jeremy: growth stays with the groves, which aren't built in large numbers).
- **Not duplicating the skill map:** the path doesn't touch crawler stats (Sturdy, Speed, Eating and Longevity are the skill map's).

**Shrine** (wild Home; a wildflower slot; 3 levels, costing 1, 1, 2).
- **Effect.** Crawlers within **3 links** of a Shrine earn **50% more wisdom**. **Level path:** +10 points a level (60%, 70%, 80%), and **level 3 adds a link of range** (3 to 4; Moonflower's precedent). It bears **1 Berry**; upkeep **8**.
- **Stacking** (assumed, not yet confirmed by Jeremy): a crawler gets the best Shrine in range, not the sum, as buffs don't stack; more Shrines widen coverage, never the bonus.
- **Applies to** all of a crawler's wisdom, the base 1 a minute and Ponder's bonus alike (assumed).
- **Worth** (a guess, to measure): a Shrine by a busy Home might be about +15% to +30% wisdom overall, near one Wisdom+ node. The skill map is finite, so more wisdom finishes it sooner and nothing runs away.
- **To build:** wisdom now depends on where a crawler stands, so catch-up must count the share of its time within range and be checked against the fine sim; the crawler card needs a "Shrine in range" line, and the range might be drawn as the Moonflower's is.

**Wild Home** (working name; wild Home; a wildflower slot; 3 levels, costing 1, 1, 2).
- **Effect.** **5 Berries, upkeep 16 at every level** (Jeremy, Dec 10: the upkeep doesn't rise). Each level **+1 Berry**, with level 3 giving **+2 Berries in all**: Berries 5, 6, 7, **9 at the top**.
- **The trade** (Jeremy): more fruit on one node for more power, instead of two nodes for slightly less power. Kept deliberately.
- **Flags.** Against two basic Homes it is far dearer once those are levelled: 16 power for 9 Berries, against 9 for 10 Berries from two Homes at the family-boosted floor of 4.5, so "slightly less power" holds only roughly (16 against 20 unlevelled, 9 maxed). The lever, if it proves too dear in play, is the Wild Home's flat upkeep. And 9 Berries around one node is more than any part has (Wild Lab 6): check how it looks. Jeremy said earlier "we can't go up to 8 fruit" for the basic Home; this variant goes past it by choice.

**Family boosts** (Jeremy, Dec 10): each level of the Shrine's path and of the Wild Home's path takes a further **2.5% of base** off basic Homes' upkeep (7.5% each at level 3). With the basic path's 40% that is **55% off at most: 10 × (1 − 0.55) = 4.5 a second** (Jeremy, Dec 10: 4.5, confirmed). Shares add on the base. A first try at 5% a level and a base of 8 gave a floor of 1.6, which Jeremy found too cheap, since upkeep is the main brake on Home count besides food and the node budget. The variants' own upkeep (the Shrine's 8, the Wild Home's 16) isn't reduced.

**Orchard** (the Lumber Grove, renamed; Jeremy's call that 5 Berries on a grove is too strong).
- **2 Berries** (was 5). Its +10% a fruit to growth falls from +50% to +20%, so its base rate rises ×1.25 to keep the same total with every fruit ripe: **one 0.2 blob every 2.8 s** (was 3.5 s), upkeep unchanged (6). Its Hub path keeps its numbers, under the new name.
- **Doc flag:** the Nov 3 table's 3.5 s gives about 1,030 blobs an hour, while the 5d notes say "2,400 growth blobs an hour"; the table wins.
- **To do in the build:** the rename through the code, the Almanac, the Codex, the Hub panel and the export; an older save loads the old name (as wood and berry did).

**The wild pool.** A Home bud can now grow wild (the 25% roll) and picks one of the two variants, each taking a wildflower slot; a variant counts as a Home for the rule that a crawler is born when crawlers are fewer than Homes (assumed). Whether passive buds can be Homes needs checking.

**Points.** The three new paths add 8 + 4 + 4 = 16, so 108 in all (the doc's "96" was already 92; see the Hub).

**Conflicts flagged, not resolved.**
- The balance goal "the Home and grove requirements stay as they are for the base crawler unlock" against the Home's base upkeep going from 4 to 10: the first Home costs two and a half times what 7a's food gate assumed.
- The Orchard's fewer Berries and the Home's changed upkeep shift the food gate (Food supply, below) and need the sim to be run again.
- The 7a note "never wild, no Hub path" and the Wildflowers section's "Home leaves the pool" are overtaken; edited with pointers.

**Parked** (not in this design): a **Den** (crawlers resting there regain health), a **Brood Home** (counts as two Homes for the spawn rule: an extra crawler; the riskiest), a Shrine that gives wisdom **when crawlers eat there** (can't be steered), **faster or cheaper Berries** on the Home (growth stays with the groves), a newborn **health bonus** on the Home (overlaps Sturdy), and the beta's open point that players should know the Hub is coming before it unlocks (not redesigned here).

**After the design:** a sim tuning pass (crawler ratios, the skill map's cost c, the food gate again with the Orchard and the Home's upkeep, a Shrine's worth, the catch-up check for range) and a personal playtest.

### Built in 7g

*Dec 10, branch `claude/crawlers-7g-build-36e838`.* The design above, built. Numbers in `Tuning` (THE HOME AND ITS WILDFLOWERS, and the Orchard's under WILD FLOWERS); the paths are data in `Hubs.Paths`. Jeremy's answers in the build (Dec 10):
- **The Home's upkeep is 10**, as designed, although the balance goal keeps the base unlock's requirements (the first flagged conflict). The food gate waits for the tuning pass (the second).
- **The three assumptions hold:** a crawler gets the best Shrine in reach, not the sum; the bonus raises all its wisdom, the base and Ponder's; a Shrine or a Wild Home counts as a Home for births.
- **The variants copy the Home's numbers** but their upkeep and Berries: store 200, transfer 15, 1 link, radius 15, weight 1.
- **Looks:** the Shrine is a four-pointed sparkle in a paler blue (`0x6CC4FF`), the Wild Home the Home's circle ringed by five round lobes, a berry cluster, in a deeper blue (`0x1F64E0`). Drafts.

What was built:
- **The Orchard.** `NodeKind.Orchard`, named "Orchard" everywhere: the code, the Codex, the Hub panel, the journal, the away note and the export's columns (`hub_level_orchard`, `grown_orchard`, `wild_now_orchard`). It bears 2 Berries and sends a blob every 2.8 s (`OrchardBerries`, `OrchardBlobSeconds`); its upkeep stays the code's 7 (the design says "unchanged (6)": the Nov 3 table's −7 is what was built). An older save loads `LumberGrove` as the Orchard, as a part, a Hub level or a discovery (`SaveJson`), and its old journal lines read the new name.
- **The Home's path** (5 levels, 1, 1, 2, 1, 3 points). Each level takes 8% of the base off its drain (`HomeUpkeepCut`, a Hub upkeep share as the others are); levels 3 and 5 add a Berry each. With its path maxed a Home drains 6.
- **The Shrine** (`NodeKind.Shrine`, 1 Berry, upkeep 8). Each economy step, the colony works out the parts within reach of any Shrine (`Garden.ShrineLit`: 3 links, 4 at its path's level 3). A crawler standing on one of them earns `Garden.ShrineBonus` more of its base wisdom and of Ponder's (50%, +10 points a path level). A walking crawler counts at the part it last stood on. In a catch-up that is the part it set off from, until it arrives. Its path is +10% wisdom a level and Homes −2.5% drain, with level 3 giving a link more of reach. The crawler card has a "Shrine in range: +50% wisdom" row in the Shrine's ink, and the Crawlers window's "+x/min" counts the bonus. The reach isn't drawn: the Moonflower's isn't either, so neither has a precedent to follow.
- **The Wild Home** (`NodeKind.WildHome`, 5 Berries, upkeep 16 at every level). Its path gives +1 Berry a level and +1 more at level 3 (6, 7, 9), and takes 2.5% off basic Homes' drain a level.
- **Family cuts.** The Shrine's and the Wild Home's paths each take 2.5% of the base off basic Homes a level (`HomeFamilyCut`). Shares add on the base, so with all three paths maxed a Home drains 10 × 0.45 = 4.5. The variants' own drain isn't cut.
- **The wild pool.** A planted Home bud may grow wild at the planted chance while a wildflower slot is free, into a Shrine or a Wild Home, evenly. **Passive buds are never Homes** (a passive branch is a stem, generator, lab or grove), so the variants come only from planting: that answers "needs checking" above. `NodeSpec.IsHome` (a Home or either variant) is what births, the Home card, its skill-map button, the skill alert's Home and the export's `homes` read.
- **Points:** 22 paths, **108 points** (`Hubs.TotalPoints`). A Hub that was complete before 7g has three paths to fill again, so it catches genes again.
- **The panel's complete lines:** "−40% drain", "+3 Berries" (a Berry's plural is handled as the link's is).
- **Save:** still version 9. The new kinds and their levels save by name.
- **Tests:** `HomePathTests` covers:
  - the Orchard and an older save's Lumber Grove;
  - the Home's upkeep and path by level;
  - every path maxed giving 4.5;
  - 108 points and the complete lines;
  - the Wild Home's Berries by level;
  - the Shrine's spec, reach, bonus, path, no stacking, Ponder, and a dormant Hub;
  - a planted Home bud growing into either variant, and births counting them;
  - the save.

  `ACatchUpEarnsAShrinesWisdomAsLivingThroughItDoes` has crawlers that never tire wander a line with a Shrine at one end, seeds 1-3, for 4 hours. The test holds the Shrine's gain, lived through, between 5% and 50%, and the catch-up within 5% of living through it. `HomeTests.APlantedHomeGrowsWildOnlyIntoItsOwnKinds` replaces "never grows wild", and `HubTests` counts 108.
- **The food-gate fixtures** (Jeremy, Dec 10: "power the fixtures, flag the balance"). At upkeep 10, the small garden's three Homes drained more than its branch could carry, so no Berry ripened and every crawler starved. So `FoodGateTests.Small` now stands its last two Homes on side stems, each beside a generator. The catch-up tests check agreement, not balance.
- **Left failing:**
  - **`OneGroveFeedsOneCrawler`**, the balance item for the tuning pass: the one-grove garden's crawler starves once in 3 days away at upkeep 10.
  - **The known case `ACatchUpAgreesWithLivingThroughItWithEveryJob` (`sink: False`)** has moved with the new fixture and upkeep: alive 18 / 19, starved 20 / 9, bred 26 / 16, fine against coarse. It was 9 / 12, 27 / 19 and 24 / 19.
  - **Its sink case and the other catch-up tests pass on the new fixture:** with every job, alive 36 / 36, bred 24 / 24; carrying, alive 12 / 12; the Shaman's, executed 4 / 4.
- **Seen on screen** (`--screenshot`, a throwaway profile): the sparkle and the cluster in the garden, the crawler card's Shrine row, and the Hub panel's Home, Shrine, Wild Home and Orchard rows. The Shrine's and the Orchard's next-level lines clip in their rows, as long lines do; the row's tooltip has them whole.
- **Not built** (parked above): the Den, the Brood Home, a Shrine paying for eating, faster or cheaper Berries on the Home, a newborn health bonus.

### Open

- **Breed's margin:** 1.25 (`Tuning.CrawlerBreedMargin`; Jeremy, Dec 5: kept over 1.5, which made colonies about a fifth smaller).
- **Dance and the core's transfer** (Jeremy, Dec 5): a dance could also raise the core's transfer for a while, so its power reaches the plant sooner. A candidate for Dance II or III.
- Save version: settled in 7f, optional fields on 9 (see Built in 7f).
- **Food supply** (the main balance question): Berries come only from growth blobs landing on Homes and Lumber Groves (about 7 blobs a fruit). The sim must show a stable garden feeding its crawlers indefinitely, away time included, with the retuned lifespan.
- **Performance:** decided in 7c (see Performance budget, Crawlers): they move and draw in Active and Ambient, and nothing runs while hidden (caught up on return). The CPU runs against the idle targets are still to do.
- **The Home's Hub path and wildflower variants:** designed and built Dec 10 (see Decided in the 7g design and Built in 7g); the sim tuning pass and the playtest remain.
- Numbers to scale in the sim: the crawlers' lifespan (health drain against `eatRatio`), the research ratio (50 genes a fruit is small against costs in the hundreds of thousands), the power ratio, the Home's upkeep, dance power, the map's base cost c, Wisdom+ (+20%), Ponder's bonus, and Tend's growth per visit; and whether unlimited Homes make wisdom run away.
- Tend Refresh: settled in 7e (Jeremy, Dec 10: the whole life clock, the Comet's active spell included). Whether a crawler can hold one forever is left to play: a tend lasts 7 s and Tend's weight is still the missing fruit.
- Parked: the old achievements (Overpopulation, 15 crawlers: eating gives +10% health; Genocide, 100 deaths: +10% speed) wait for the achievements step after a go. **Later layer, not in the current design:** a crawler society with buildings, ownership, automatic pruning and consuming, and rebellions to quell; today's crawlers should leave room for it without building it.

## Desktop widget

| Feature | Priority | State |
| --- | --- | --- |
| Frameless window, transparent background | Must | Done (prototype) |
| Always on top | Must | Done (prototype; a toggle in the Developer settings) |
| Click-through (Ambient mode) | Must | Done (prototype; step 3d leaves the core clickable, to wake the garden) |
| Low idle CPU / memory, pause while hidden | Must | Done (prototype) |
| Display modes: Active / Ambient / Minimised, hotkey | Must | Done (step 2, revised in 3d). Active (default) is full opacity with the toolbar, the card and the core's menu; Ambient fades the window to 55% (its opacity, size and idle frame rate are settings of their own since Nov 3: Settings > Ambient) and lets every click through but on the core, which brightens and is ringed under the pointer and wakes the garden on a tap; Minimised hides the window (on Windows the widget is a tool window, in the tray alone, since Nov 3) and pauses the garden like a locked screen (caught up on return). Ambient and Minimise are in the core's menu; Ctrl+Alt+G toggles Active and Ambient from anywhere (Windows) and restores a minimised garden, as does the tray icon |
| Remembers size and position | Must | Plant scale saved; the overlay covers the work area and Minimised is a plain minimise, so there is no window position to keep. The display mode isn't saved: every launch starts in Active |
| Tray icon: show/hide, settings | Should | Done (step 2). Click to show or hide (Minimised); right-click for the settings |
| Core menu | Must | Done (step 3d). A half ring of icon buttons under the core: Info, Build, Ambient, Minimise, Settings. See Information display |
| Cards: a part's, and the garden's | Must | Done (step 3b, revised in 3d). A tapped part's card, and above it the garden's while the core menu's Info is on, in a spot of their own beside the plant. See Information display |
| Undo pill | Must | Done (step 2). Under the plant while the last prune can be undone, counting down. Switched off Nov 3 (`Tuning.UndoPruneOn`); pruning asks first instead (Nov 7) |
| Settings | Must | Done (step 3d). Right-click, or the core menu's Settings: Size, Idle frame rate, New garden (asks first), Quit, and in debug builds a Developer submenu (Always on top, Growth speed, Physics) |
| Build mode | Must | Done (step 3a). Within Active: an opaque disc round the plant, the shaping bar, tools to move, turn and remove. See Shaping the garden |
| Launch on startup (opt-in) | Should | — |
| Pinned to the desktop layer instead of on top (user choice) | Could | — |
| Notifications for rare events (opt-in, very sparing) | Could | — |

### Information display

Step 3b, revised in step 3d (Jeremy's decisions, Oct 29). The plant is stupid and the player is the brain, so the player needs the numbers a decision turns on, at a glance. But they show only when asked for: a garden that's only being looked at shows nothing but itself. The numbers come from the rules (`GardenStats` and `NodeStats` in `godot/src/Core`), never worked out in the view.

**Hovering shows nothing** but the ring on the part under the pointer.

**Cards, in a fixed spot.** Tapping a part selects it (ringed), opens its toolbar and shows its card. **Info** in the core's menu is a switch (lit while on): while it's on, the garden's card shows above the part's whenever the player is tending (a part selected, or the core's menu open). A click off the plant puts both away; the next tap on the plant brings the garden's back, until Info is switched off. The cards are set down as they open beside the plant, level with the core (to its right, or its left if there's more room there), and stay there while open, their top corner fixed, so the layout never jumps (switching Info on pushes the part's card down below the garden's). Tapping the selected part again closes its card and toolbar together (the core: its menu too). The cards also close when a click lands off the plant, on Escape, or when the part is pruned.

**Card style**, after the original game: the name as a heading in the node's hue, then short "Label: value" lines in whole numbers, and no description line. Rates are per real second or minute at the current growth speed, and are the rates **now**: like the parts themselves they follow the fill (an empty part costs nothing; a full or overfull core or generator makes nothing, so its Gen shows its full rate instead, and the garden card's Gen counts it at that rate too). (The overload is judged at full: what the garden would make and cost with every part full.) Part cards use the garden card's words, Gen and Drain, for what a part makes and costs.

| Kind | Lines |
| --- | --- |
| Core | Power, Gen X/s (sends Y/s), Connections |
| Stem | Power, Drain X/s (sends Y/s), Connections |
| Generator | Power, Gen X/s (sends Y/s) |
| Grove | Power, Drain X/s, Growth X/min |
| Lab | Power, Drain X/s, Genes X/min, Reaching the core: X% (and ", the Hub: X%" while a Hub catches some; Jeremy, Nov 9: the odds its gene motes find each, from where it stands, the placement lever made visible; Dec 4: the core's share coloured as the Mote paths card's, red at 0%, orange at 30%, white at 100%) |

- **Power** is held against its store. **Sends** is how fast it sends power on now (its transfer rate times its fill, up to full, since Nov 3), beside Gen or Drain on every power maker and every part that can have 2 or more links (a stem, the core, the inline wildflowers; Oct 31).
- **Growth** (growth blobs a minute) and **Genes** (genes a minute) are what the flower makes, not what arrives: many of a far lab's genes never find the core.
- **Connections** (links against the most it can have, the core's from Capacity) shows only on a node with 2 or more.
- **Forming** ("Forming: Lab bud 60%", "Forming: Leaf 40%") shows only while a fruit or bud is forming in the node.
- **Buffed** (Oct 31): while a buff blob's boost runs on a part (from a Buffer or a glow fruit), a small glow fruit, its shape and colour, sits beside the card's heading.

**The garden card**, in the same style:

```
Garden
Power: 6178 / 6800
Gen: 79/s, Drain: 81/s
Genes: 1840 (+0.9/s)
Next: +1 stem, 3,150 (ETA 4h 47m)

Stems: 16 / 16
Generators: 5 / 5
Core links: 2 / 2
Wildflowers: 1 / 2
Groves: 4, Labs: 9

[Power] [Mote paths]
```

**The gene rate** (Dec 4, Jeremy, from the beta): the Genes row carries the rate genes reach the core, in brackets ("Genes: 1840 (+0.9/s)", `GardenStats.GenesPerHour`), once there's a lab; Expansions' header reads the same way ("1,840 genes (+0.9/s)", no longer dim). (Dec 3 tried two rows on this card, genes and growth made against used, then made with the share lost; both read awkwardly and came off. Those figures went to the Mote paths card.)

**The Mote paths window** (Dec 4, Jeremy): open while the Mote paths view is on, a window of its own (`MotePathsWindow`, as Expansions and the Hub's panel: dragged by its header, its ✕ ending the view). It opens the first time beside the info panel, tops level, on the side away from the plant where the screen has room (else the other side), 8 px apart; then wherever it was left. It closes with the view (the view still ends when the Garden card closes). A group per kind of mote the garden sends, each shown once something sends it, a group gap between:

```
Mote paths
Genes       53/min
Used        ~39/min
            ~73%
Amplified   +0.8/min

Growth      70/min
Used        ~70/min
            ~100%

Buffs       15/min
Used        ~9/min
            ~60%
```

Made is what leaves the flowers a minute (genes in genes, growth in basic growth motes, a Lumber Grove's worth less, buffs in motes). Used is what gets where it's used (Dec 4: the row read "Reaching"), counted as it left: genes at the core or a Hub that catches them (with the faded share from the labs' Hub milestones), growth in a part that takes it in (always while something forms there, `AbsorbChance` with room to start a fruit or bud), a buff in a part it buffs (one that takes buffs, with less than `BuffRefreshSeconds` of one left). The share is used against made, on its own unlabelled row, coloured: red at 0%, orange at 30%, white at 100% (a fade between; Dec 4: it went white from 60%, so a typical garden showed no colour). Amplified is what an Amplifier adds on top, as a rate with a plus ("+0.8/min"), shown while it's any (never for buffs: an Amplifier sends a buff further instead, which shows in its share). Used and amplified add up to the gene rate on the Garden card. All an estimate, each sender's mote walked as odds (`MotePaths`; tests check growth's against the real walk). With nothing sending motes, it says so.

**Countdowns** (Dec 3): every ETA under a minute counts down live in whole seconds ("ETA 12s", ..., "1s") instead of "under 1m": the garden card's Next, the Hub's next point (card and panel), and Expansions' "in ..." on Buy. It runs on the clock (`Countdown`), so it ticks once a second even though genes arrive in lumps, and takes a new estimate only when the two part by more than a quarter (at least 4 s): a real change of rate, such as a lab planted or pruned. It holds at 1s until the genes are in.

**The views' switches** (Dec 3): Power and Mote paths sit at the foot of the Garden card, so they're found with the garden's other numbers (until then on Build mode's bar). One at a time; they work in or out of Build mode, and end when the Garden card closes. Dev aid: `--info` (Info on, a lab selected: the Garden card shows) and `--view=power` or `--view=motes`.

While Bloomlings grow, a "Bloomling: 234 / 1,000" line sits right under Power (Oct 31): every Bloomling's power against its store, summed (their power is kept out of the Power line, as it goes to their evolutions). Power gen and Drain are what the garden makes and costs now; Power gen's value is coloured by how it compares with Drain (see below). Since 5b, Genes is the balance left to spend and Next names the cheapest next upgrade across the three tracks, its cost and its ETA, or "(in Research)" once the balance covers it; with every upgrade bought it reads "Next: every upgrade bought". (Through step 4 it was the total against the next unlock's threshold.) The ETA is at the current rate of genes reaching the core, expected rather than measured: each lab's blob rate times the chance its blob finds the core before it fades (`GardenStats.GeneReach`, the blob's random walk worked out as odds). "(plant a lab)" stands in for it with no labs.

**Colour coding** (Jeremy, Oct 29): only the value, or a fraction's numerator, is tinted; labels and denominators stay white.
- **Power** (a part's, and the garden's total): white when full, shading to yellow above full (all yellow at 125%) and to red below it (all red at 50% and under). Back to these fades on Dec 1 (Jeremy); from Nov 13 it was a step (red under 25%, yellow over full).
- **Gen**: white when it matches Drain, shading to yellow as it makes more (all yellow at 125% of Drain) and to red as it makes less (all red at 80%, since an overload matters sooner than a low store).
- **Genes**: purple shading to white as the balance nears the cheapest next upgrade's cost (white once it covers it).
- **Stems, Generators, Core links, Wildflowers**: green with all the room left, shading to white as it fills (white when full). The Wildflowers line (5d) shows once the garden has a wildflower limit.

**The core's menu.** Tapping the core opens a half ring of round icon buttons under it (over it if there's no room below), which keeps the space above it clear for its toolbar and the shaping bar. The icons are drawn in the toolbar's style, and each slot's name shows beside it under the pointer. Slots: **Info** (the garden card), **Almanac** (step 4: the journal's window) and **Build** (build mode), switches that are lit while on and leave the menu and the core's toolbar open; **Ambient** (its label names the hotkey, Ctrl+Alt+G), **Minimise** and **Settings**, which close it. **Expansions** (step 5b: the three gene tracks; a flask, between Almanac and Build, lit while its panel is open, which only its slot or ✕ closes, like the Almanac) joins it: the ring spreads its slots evenly and widens as more join. It closes, with the core's card, on another tap of the core, a tap anywhere off it, Escape, or a pick of Ambient, Minimise or Settings. The core's own toolbar (its buds) opens with it, above the core (below it if the menu had to go above), and closes with it; tapping the core also shows the core's card.

**Waking from Ambient.** In Ambient everything is click-through but the core. The core brightens a little and shows the selection ring while the pointer is on it, and one tap switches to Active and opens its menu.

**No needs-attention dot on the core.** A red dot on the core (for an overloaded garden, later waiting evolutions and research) was tried and dropped (Jeremy, Oct 29): more confusing than helpful. The garden card's Gen colour shows an overload. Step 5's waiting things have the alerts below instead.

**Alerts** (step 5, Jeremy, Nov 1). While something waits on the player, a faint ring in its hue closes in on the part it waits at, over and over: from just outside the part (0.6 of its radius plus a little) to its edge over 2.4 s, fading in, then out as it touches (at most 40% opaque), then a 1.2 s pause. It's in the garden's own language, a twin of the purchase ripple turned inward ("come here" rather than "something happened"), and calm enough to run constantly; it plays at the idle frame rate, so it costs nothing extra. What waits, and where:
- **An upgrade affordable in Expansions** (`Garden.UpgradeAffordable`: the balance covers the cheapest next upgrade): on the core, in the genes' purple (the purchase ripple's tint). Tapping the core then shows a **small red dot** on the Expansions slot's rim, top right, until the panel is opened or the upgrade bought. This is the one red dot: on a slot, only once the menu is open, never on the garden itself.
- **Hub points to spend** (`Garden.HubLevelAffordable`: the points cover some kind's next level): on the Hub, in its green.
- **A Bloomling's choice** (full, its offers waiting): on the Bloomling, in its hue.
- **Wisdom for a skill-map node** (step 7d, `Colony.SkillAffordable`: the wisdom covers the next node, and some node is next to one owned): on the oldest Home, in its ink.

Moments (a bloom, a discovery) get no alert: they have their burst and the journal. A power shortage gets none either; the garden card's Gen colour shows it. Dev aids: `--alerts=off` turns the alerts off, `--alertgap=SECONDS` sets the pause.

**Settings.** Right-click (and the tray icon's right-click) opens them as a shortcut; so does Settings in the core's menu. For the player: Size, Idle frame rate, New garden (which asks first) and Quit. A Developer submenu, only in debug builds (`OS.IsDebugBuild()`), holds Always on top, Growth speed and Physics. Display mode moved to the core's menu.

**No pinning.** The toolbar's "Pin in place" is gone, with pinning in the rules and the save (Gravity Pots hold a part in place now). An older save's pins are ignored, so pinned parts come back free.

## Platform: Godot 4 (.NET)

**Decided (October 2026): Godot 4.7 with C#**, laid out like the other Godot projects: the rules in plain C# (`godot/src/Core`, no Godot), the presentation in the Godot project (`godot/game/`). The prototype in [godot/](../godot/README.md) is the starting point: the TS game's force-directed plant as a transparent, click-through, always-on-top overlay over the screen's work area.

Why, over the alternatives:
- **Web (TS + Pixi in Tauri or Electron):** heavier for an always-running widget, and transparency and click-through go through the wrapper. Godot gives native transparent, borderless windows; click-through is a few Win32 calls (`ClickThrough.cs`).
- **A lighter shell (a custom .NET app on raylib)**, measured in [spike-lite/](../spike-lite/README.md): the same idle CPU as Godot, since most of the idle cost is waking to redraw and present a full-screen transparent window. Its only gain was memory (about 130 MB against 250 MB), not worth rebuilding Godot's UI, input, text, audio and export pipeline.

Because the rules don't depend on Godot, the presentation layer can still be swapped later if that ever changes.

## Development plan

Each step should leave the game playable. The garden alone, before crawlers, should be fun and rewarding enough for a public beta.

| Step | Name | Contents |
| --- | --- | --- |
| 1 | Foundation (done) | Godot widget, transparency, force-directed physics, node and fruit rendering, stress test, time model (wall-clock sim, catch-up, low-power idle) |
| 2 | Living garden (done) | Power economy, upkeep; visible power flow (link flashes, node brightness); new sprout, prune with undo, drag, display modes; passive growth, capacity and the node budget; groves, growth blobs, fruit, labs, genes. Light progression: genes reaching the core automatically raise caps along a fixed, linear unlock sequence, with a small notification and no menu or choices |
| 3a | Shaping (done) | Gravity Pot, Trellis, Gravity Well, placed and connected in build mode. See Shaping the garden |
| 3b | Information display (done) | The hover readout expanded to what an active player decides by (power against its store, gene income, the next unlock's ETA, caps used, flowers, passive buds forming), and a panel for the selected part (name, power, what it does, its own numbers). See Desktop widget; revised in 3d |
| 3c | Visual polish → MVP (done) | A short round of visual polish, including the prune effect; then the power economy reworked to the original's clumps. End of step = MVP, reached Oct 29 |
| 3d | UI revision (done) | Hovering shows only the ring; a part's card in a fixed spot, with the garden's above it while Info is on, in the original game's "Label: value" style; a half-ring menu under the core (Info, Build, Ambient, Minimise, Settings); the core clickable in Ambient to wake the garden; settings trimmed, with a Developer submenu in debug builds; pinning removed. See Information display |
| 3e | Manual planting (done) | A manual bud starts at once and forms like a passive one; every node bud grows on its own at its parent's fill (about 2 minutes at full), growth blobs hurry it, and fruit still grows only from blobs. Planting stays free, and a garden with no grove needs no special case. See Growth and pruning |
| 4 | Information and tracking (done) | Lifetime totals and four time series with tiered history (save v8), a debug-only export, the Almanac as a journal of moments, a "while you were away" note, power visuals at the top of the range, a light balance pass. See Step 4 below |
| 5 | Progression (done, closed Nov 14) | 5a (done): prep work (the passive growth rename in the game's text, gene spending and save v9 groundwork). 5b (done): three gene-spending upgrade tracks (stems, generators, core) behind the core menu's Expansions slot, shaping tools from garden size. 5c (done): Bloomlings and evolutions, and the Almanac's evolutions list. 5d (done, built before 5c): wildflowers (wild growth, 15 kinds, one limit), the Codex, their journal moments and away-note lines. The Hub, the Codex, journal and away-note additions, save v9. Tuned through Jeremy's two personal playtests (ended Nov 3 and Nov 8) and the balance pass after them; then a UI visual pass (Nov 12–13, `docs/ui-style.md`) and a text size setting. An outside playtest (`playtest-3`) was cancelled on Nov 14; outside testing moves to step 6's beta. See Step 5 below |
| 6 | itch.io beta → go/no-go (done, closed Dec 4) | A closed beta of the garden-only game on itch.io, in three parts: 6a preparing the game, 6b preparing the build, 6c deploying it. Closed by Jeremy on Dec 4 after the testers' fixes (tutorial, Almanac, readouts); the beta watch-list was judged fine. Steam, achievements and the overlay test stay for later. See Step 6 below |
| 7 | Crawlers (in progress, from Dec 4) | A 1:1 port of the old game's crawlers, with Home Node from the core track, wisdom and a skill map for jobs, and a Crawlers view. Built in phases 7a to 7g. See Crawlers and Step 7 below |
| 8+ | Later | Everything after crawlers |

**Idle CPU before the public beta (step 6):** done Nov 15 (see Performance budget, Per state).

**Design needed before each step:** the linear unlock sequence before step 2 (replaced by the spending tracks in step 5); step 5's design is settled below, with a few points open.

Open: where events and seasons, and identity features fall in the plan.

### Step 4: information and tracking (decided Oct 29)

**Tracking, kept small.**
- **Lifetime totals:** garden age, genes earned, parts grown, parts pruned, passive buds, unlocks reached (5b replaced the last with upgrades bought, by track; 5a added the peak main-node count).
- **Time series, four metrics only:** stored power, Gen, Drain, and genes reaching the core.
- **History is tiered:** per minute for the last day, per hour for the last month, per day beyond that. The totals and history go in the save, which bumps it to **version 8**.
- **Settled in the build (Oct 29):**
  - All times are the garden's **age**: growth time it has lived, so a catch-up's 72 h cap and the dev growth speeds apply to it as to everything else.
  - Each sample holds stored power (the parts' own, fruit aside, as the garden card shows it), Gen and Drain averaged over its stretch, and the genes that reached the core in it.
  - Old samples roll up a whole hour (or day) at a time, so the minute tier holds the last day plus up to an hour.
  - The history is fed from sums the economy step already works out, so a catch-up fills it at almost no cost.
  - Passive buds count as growth blobs start them. An undone prune doesn't count as pruned.

**Tuning first.**
- A debug-only export writes the time series and totals to a file, CSV or JSON.
  - Built as three CSV files: the history (one row per sample, its tier, its start in hours), the totals, and the journal. It runs from Settings > Developer or `--export=PATH`.
  - The playtest log (Jeremy, Nov 4, after the first playtest) adds two more, beside them: `-events.csv`, every purchase (its cost and the balance left) and Hub level, the game opened, hidden and shown (with why and for how long), every bud the player plants or cancels (a change of kind is both; its part, depth, and the wildflower it grew as, if any), each Bloomling from emerging (its depth and the generators and labs within 3 links, its offers, the choice, its bloom with how long it took, its average draw, and how low the garden's stored power fell meanwhile; at emerging, choosing and blooming the garden's state too: stored power against its capacity, the labs' fill and the genes of the last hour), every prune (what was cut, a wildflower marked bloomed or grown wild, an undo), and the garden starving (its labs' average fill below 20%, older labs only) and recovering (above 40%); and `-hourly.csv`, a snapshot as each hour of the garden's age ends: genes and the balance, the Hub's genes and unspent points, parts, stems and generators grown against their caps, labs, groves, core links, wildflowers against the limit, the labs' fill, stored power, and power gen and drain as if full (overloaded when drain is higher). The pacing run's per-garden numbers can be read from these. Never shown in the game; kept in the save. The totals add `hub_points_unspent`, `hub_level_<path>` and `wild_now_<kind>`.
- Player-facing graphs wait until play shows which numbers matter.

**The Almanac is a journal of moments.**
- Milestones are logged automatically, such as "First grove emerged" or "Second core link unlocked".
  - Built: the planting, each kind's first part ("First grove emerged"; not fruit's since Nov 3), the first time the garden buds on its own, and every unlock (5b replaced the unlock moments with core links and the Hub bought, and shaping tools gained; see Upgrade tracks). They favour the garden's own moments (Jeremy, Oct 29). Of the player's doings only genuine milestones count: the first of each shaping tool placed (not the first prune).
  - Also the first time the garden reaches 25, 50, 100, 200, 300, 400 and 500 parts.
  - Built for the old track (replaced in 5b): an unlock was named by what it opened, biggest first, then the room it added: "Second core link and second Gravity Pot unlocked, with room for 1 more stem and 1 more generator", or "Unlocked room for 3 more stems".
- The catalogue of node kinds is the Codex tab (step 5): discovered kinds only.
- There is no big stats page.
- It opens from the Almanac slot in the core's menu. ~~As a larger panel in the cards' fixed spot, closing the way they do.~~ Changed by Jeremy, Oct 29: it's a large window of its own with a draggable header and a ✕.
  - It stays on screen whatever else happens (clicks elsewhere, the focus going, Escape, tapping parts). Only its slot or its ✕ closes it.
  - Built: the slot sits between Info and Build and is lit while the Almanac is open.
  - The first time, it opens beside the plant on the side with room. After that it opens wherever it was left, until the garden quits.
  - It hides while the garden is in Ambient or Minimised (only the core takes clicks there) and comes back in Active.
  - Tabs across the top, shown even with one: the **Journal** now, **Basics** (Dec 3), the **Codex** in step 5 (discovered kinds, each with a description and when it was first found), **Stats** if player-facing graphs come.
  - The Journal groups moments under day headings ("Day 1", "Day 2": each 24 hours of the garden's age), newest first, each with its time on that day. The header shows the garden's day and time. Purchases are in the genes' purple, shaping tools gained in the tools' blue. It scrolls under the wheel, by its bar, or dragged from anywhere on the page (Jeremy, Dec 1): a press that moves more than 6 px is a drag, less is still a click, and a drag let go over a card's bin doesn't press it (`Core/DragScroll.cs`).
  - It can be resized by the grip in its bottom-right corner (300 × 240 at least). Size and place are kept until the garden quits.

**No advanced stats on the cards.** They stay as trimmed in 3d.

**While you were away.**
- On return from a catch-up, a short note says what changed: new growth, unlocks reached, power dips. (5b swapped unlocks for shaping tools gained; 5c and on add Bloomlings bloomed, new wildflowers, Hub points earned and Embers burned out.)
- It draws on the tracking and journal data.
- **Built:** it replaces the old "says what grew" message, as a small panel above the plant for 15 s.
  - It lists the parts grown by kind, the genes that reached the core, and up to 3 of the journal's moments (shaping tools gained first, since 5b), then how many more are in the Almanac.
  - A dip is stored power falling below half of what the garden held when the player left. (Its store grows as it does, so a share of the store would flag every growing garden.)
  - It shows on launch, and on un-hiding after at least 5 minutes away. It covers that catch-up's shaping tools gained, so their own note doesn't show as well.

**Power visuals at the top of the range** (done): parts still visibly grow and shrink now that stores are larger. Size and brightness follow the square of the fill, and past full a part swells at half its overfill (see Size follows fill).

**A light balance pass** (Oct 29) closed the step from simulated play: a faster first grove and unlock steps 5–9 retuned (on the old unlock track, since replaced). **The real-week tuning check moved to step 5, and is now postponed until step 5 is built** (it ran as two personal playtests; Step 5 closed Nov 14) (Oct 30):
- Run a real garden for a week on the new tracks, then retune their costs from the data.
- With the same data, check the gene income ceiling: whether flat gene income (labs need to sit near the core) is a real problem.

**Achievements are deferred to step 6** (see the plan).

### Step 5: progression (decided Oct 30)

Jeremy settled the design with a chat agent on Oct 30. The rules live in Progression, Wildflowers and Growth and pruning; this section is the summary and the open points. **Every number in step 5 is a placeholder for playtesting**: costs, chances, rates, multipliers and thresholds.

**Naming** (applied through this document):
- **Passive growth:** the plant starting buds on its own via growth blobs. It replaces the old "wild growth"; passive buds likewise.
- **Wild growth:** a new bud turning into a special kind. **Wildflowers:** the results. They replace the old "rare wild nodes" and "rare wild pool".
- **Pulsar** replaces Volatile.

**Sub-steps**

| Sub-step | Contents |
| --- | --- |
| 5a (done) | Prep: the passive growth rename in the game's text, the gene balance (spent apart from genes earned), the garden size counter, the wild chance tuning variables, save v9. See Review decisions, 2 |
| 5b (done) | Upgrade tracks: spending genes on stems, generators and the core, the Expansions panel, shaping tools from garden size |
| 5c (done) | Bloomlings and evolutions, the evolution record (the Almanac's list), repeats (see Bloomlings and evolutions, Built in 5c) |
| 5d (done) | Wildflowers: the 15 kinds, the chance and limit, shapes. Built before 5c, since a bloomed Bloomling becomes its evolution's wildflower (see Wildflowers, Built in 5d) |
| Hub (done) | Planted by hand, its own pool, points and per-kind panel (see The Hub, Built: the Hub) |

**Across the steps**
- **Codex tab** in the Almanac: lists only discovered kinds, each with its description and when it was first found. **Almanac fix-up** (beta testers, Nov 30 and Dec 1: "what does X do"): sections **Structure** (core, stem, Bloomling, Hub), **Flowers** (grove, lab, generator), **Wildflowers**, **Fruit** (`NodeSpecs.SectionOf`; Jeremy, Dec 1). Descriptions are Jeremy's of Dec 2, plain text in a few lines: what the part does, then "Fruit: 2 Burrs" (a wildflower with none "Fruit: None") and, for a wildflower that takes its base's slot, "Takes a wildflower and generator slot." (`StatsTests` checks those lines against the spec). Burr, note, berry and wood, which all add 10%, share one fruit card, "Berry, Burr, Note, Wood", each shape in its hue (`NodeBase.FruitText`); leaf and glow keep their own. Dev aid: `--almanacsize=W,H` with `--almanac`. The evolutions' effect lines (the choice menu's and the Evolutions tab's) use the same words, Jeremy's of Dec 2 (`EvolutionLevel.Text`, checked in `EvolutionTextTests`): "Core makes ×2 power, sends it ×2 faster and holds ×1.5 more", "+1 core link, core sends power ×2 faster", "Stems send power ×2 faster and hold ×2 more", "Motes avoid dead-end branches 50% of the time (always at II)", "Labs' gene motes carry ×1.5 genes, labs drain ×1.5 power", "+2 generator slots, generators send power ×2 faster", "All generators, wild ones too, make ×2 power", "+2 wildflower slots, wildflower output +25%", "Buffs from the Buffer Flower and Glow Fruit give +50% output" (what the evolution adds: +100% at II); a higher level shows the totals. Each Evolutions card adds "Blooms into a Buffer."
- **Basics tab** (Jeremy, Dec 3), between Journal and Codex: the garden's general rules, in Jeremy's words, flat text, a heading and a paragraph each, all shown from the start: Structure, Power, Motes, Growing your garden, Fruit, Genes and Expansions, Wildflowers, Pruning, Bloomlings and evolutions (`Core/Basics.cs`; the motes' 30 and 6 steps come from `Tuning.BlobMaxHops` and `BufferReach`, checked in `BasicsTests`). Dev aid: `--almanac=basics`.
- **Journal:** each kind's first appearance, each evolution chosen and bloomed, the first Hub planted, core links bought and the Hub bought. These replace the old unlock moments (a core link or the Hub still reads as a moment; stems and generators bought do not).
- **While you were away:** Bloomlings bloomed, new wildflowers (discoveries highlighted), Hub points earned, Embers burned out. This replaces the old "unlocks reached".
- **Display text that named unlocks** got new wording in 5b: the garden card's "Next" line and Genes colouring (the cheapest next upgrade and the balance), the away note's "unlocks reached" and the journal's unlock moments (shaping tools gained, core links and the Hub bought), the build bar's tool captions (garden size), and the Step 4 totals' "unlocks reached" (upgrades bought). See Upgrade tracks, Wording.
- **Save version 9.** Older saves are set aside, not migrated. It adds gene spending and track levels, Bloomlings and evolutions, wildflowers and their state (an Ember's dimness, a Comet Bloom's age), the Hub (pool, points, levels, dormancy), discovered kinds, and the peak main-node count. 5a opened version 9 with the gene balance and the peak main-node count; 5b to 5d add their own fields as they're built.
- **Crawlers'** starting assumption moves to around week two, after the Hub.
- **The real-week tuning check** ran as Jeremy's two personal playtests (week 1 ended Nov 3 at about 52 h; playtest 2 ended Nov 8 at about 85 h, at a plateau), followed by a balance pass. The outside playtest that was to follow was cancelled on Nov 14; outside testing is part of step 6.

**Review decisions (Oct 30)**
1. **Destruction.** Wildflowers that end themselves (Ember, Comet Bloom) are the one exception to "never destroys anything". Only their own life cycle ends them, never neglect. The slot is freed, and the away note says so.
2. **5a is prep work.** It covers the passive growth rename in the game's text, plus groundwork for gene spending and save v9. The one-week real playtest (once planned as 5a) runs at the end of step 5.
3. **Rename scope.** Player-facing text changes in 5a: the garden card's "wild buds forming", the journal's "budded on its own" moment, and the tracking total's export name `wild_buds`. Code identifiers are renamed as the code is touched. *Done in 5a:* the journal moment now reads "First passive bud started", the export's total is `passive_buds`, and the grove's description no longer says "wild parts". The garden card had no buds-forming line left to rename (3d dropped it), and the away note never said "wild". In code, `Garden.PassiveGrowth` (the flag) and `Tracking.PassiveBuds` replace the old names, along with the core's and tests' comments.
4. **Planted buds can grow wild.** Watched in playtesting. There are two tuning variables: `PassiveWildChance` (5%) and `PlantedWildChance` (4%), each per free wildflower slot. (In `Tuning` since 5a, unused until 5d.)
5. **Content size.** 5d is built in batches, the Start-unlocked kinds first.
6. **Gene totals.** Stems 213,650 + generators 112,500 + core to Hub 130,500 come to about 457k genes, against about 330k for the old week-one track. At 55-70k a day, that's roughly 7-8 days before the Hub's points and later core items. Kept, with the trimming note. (5b: the first three generators were lowered, so 455,150 in all.)

**Open for step 5**
- **Alerts: decided** (Jeremy, Nov 1). A faint ring in the waiting thing's hue closes in on it, over and over, while an upgrade is affordable (the core), the Hub has points to spend (the Hub) or a Bloomling waits for its choice (the Bloomling); with an upgrade affordable, the core's menu shows a small red dot on Research. Blooms and discoveries keep their moments and the journal. See Alerts, under Information display.
- **To check in the next notification / UI pass** (Jeremy, Oct 31): the away note lists a bloomed Bloomling twice, in "A Bloomling bloomed: Second Path, now an Amplifier." and again under "Wildflowers grew: …". Trim one when the away note is next looked at (the alerts left the away note as it was).

### Step 6: itch.io beta (decided Nov 14)

**Closed Dec 4** (Jeremy): every point on the beta watch-list is fine as it is; the Dec 3 ideas stay on hold; one tester point is kept for later, **foreshadowing the Hub earlier** (players should know it's coming before it unlocks), not scheduled yet. **Still to do, not blocking step 7:** Jeremy collects the testers' exported logs and hands them over for review. Next is step 7, crawlers.

Step 6 started Nov 14 with Step 5 closed. It is a **closed beta on itch.io**, followed by a **go/no-go decision**. Jeremy reorganised the earlier questions into three parts (Nov 14).

**6a. Preparing the game** (what's frozen into the beta)

- [x] **Beta scope and freeze** (Nov 14). The garden-only game as it stands, no crawlers (step 7), plus the bug fixes and the build work. Of the Nov 3 playtest notes, the 25% wild chance, transfer following the fill and the resizing rule are finished, and the wild mutation stays dropped; the next-unlock alert, the garden card's "Next" line and the "grow wild" bud are judged after the beta (see Next topics).
- [x] **Known bugs.** The Windows flash at launch, found and fixed Nov 15 (no flash on return from the tray; see Next topics). Nothing else known.
- [x] **Idle CPU** (Nov 15). Targets per state met (see Performance budget, Per state): Active about 4–8%, Ambient now 20 fps by default (2.6–4.6%), hidden under 1%. No plant-sized window.
- **Decided:**
  - **No onboarding hints** beyond the opening tutorial for now: see how beta players muddle through.
  - **Accessibility** stays as it is (text size 100/115/130%) until testers say otherwise.
  - **Naming** stays as it is for the beta, genes included.
  - **Saves are beta only.** No save migration: beta gardens may be set aside by later versions.

**Beta watch-list** (what to look for in testers' feedback and logs): the next-unlock alert (do players save past a stem for power?), the "Next" line's wording, whether wildflowers feel too random or too rare (the "grow wild" bud), the Bloomling spiral (gardens sinking while a Bloomling fills), and the feel of the 25% wild chance, transfer following the fill and resizing.

**6b. Preparing the build** (something a stranger can run)

- [x] **A self-contained Windows .NET export** (no SDK needed; Nov 15). `godot/export.bat` (or `sg 6`) builds, exports and zips `builds/SpaceGarden-beta-<version>.zip` (0.1.0: 70 MB) with `docs/beta-readme.txt` inside; Godot publishes the C# project self-contained, so the .NET 8 runtime ships with it. See Release build in `godot/README.md`.
- [x] **The Developer menu** hidden in the release build, with an **Export logs** option kept for testers (the tracking export: history, totals, journal). Every dev command-line option is ignored in an export too (`DevArgs`). Checked headless on the export (Nov 15): launch, save, quit, relaunch with catch-up; `--fresh` and `--profile` ignored.
- [x] **New icon and tray art** (Nov 15). The icon is on the exe and set for the window; the tray uses the icon's tray layout (`art/icon/tray-32.png`) instead of the drawn yellow disc, seen in the export's tray by Jeremy.
- [x] **A visible smoke test** of the export on a fresh profile (Nov 15): it launches with the tutorial, is a tool window (no taskbar button), closes cleanly with a save, relaunches where it was, and Export logs writes its five CSVs to `Space Garden Beta\exports\`. Left for 6c: the SmartScreen wording, seen only on the zip downloaded from itch.io (a locally built exe isn't flagged).
- **Beta version and save folder** (Nov 15, proposed): `config/version` 0.1.0; an export saves to `%APPDATA%\Space Garden Beta\` (`config/custom_user_dir_name.template`), so testers' and Jeremy's beta gardens never mix with the dev save. Awaiting Jeremy's yes.
- **Decided** (Nov 14):
  - **Windows only, shipped as a zip.** No installer.
  - **No code signing.** Testers are warned about the SmartScreen prompt (on the itch.io page and in the invite).
  - **No launch on startup** for the beta.
  - **No crash reports or telemetry.**
  - No taskbar entry is already done (the widget lives in the tray since Nov 3): check it holds in the release build.

**6c. Deploying the build** (to testers, and answers back)

- [ ] **The itch.io page:** restricted or key-only, free, with page art.
- [ ] **Testers:** who, how many, for how long.
- **Decided:**
  - **Feedback** is Jeremy's to gather; testers can export their logs to send with it.
  - **Go/no-go:** go on if testers' feedback is positive.
- [x] **Readouts from the beta** (Dec 3; testers couldn't find the overall gene rate, which was only in Expansions, and had no overall growth figure; one asked for a countdown in place of "ETA under 1m"). All three on the Garden card (Information display): the **gene rate** in brackets on the Genes row (Dec 4); and a **Mote paths card** while that view is on: genes, growth and buffs made, reaching, the share reaching and what Amplifiers add (`MotePaths`); every ETA under a minute **counts down live** in whole seconds (`Countdown`); the **Power** and **Mote paths** view switches moved there from Build mode's bar.
- **On hold (Dec 3)**, Jeremy: hover tooltips (power % on hover, descriptions on hover), and a shortcut to the Almanac from the panels. The rest of that round's feedback was scrapped.

**After a go** (moved out of step 6): Steam distribution (Playtest or a store page, free or paid); Steam achievements, the overlay toast over the transparent window, and the path without Steam; the game's final name and the store art.

### Step 7: crawlers (phases, Dec 4)

The rules are in Crawlers; this is the build order (Jeremy, Dec 4). Food supply is settled early and headless, since every later number depends on it. Each phase leaves the game playable.

| Phase | Contents | Playable result |
| --- | --- | --- |
| 7a Groundwork | The fruit renames (berry to **Watts** first, then wood to **Berries**) in code, the Almanac's fruit card and the Codex; the **Home** flower kind (`NodeSpecs`, a bud button, upkeep, no cap, the core track's Home Node step, a Codex entry); the save fields | Homes grow and bear Berries; no crawlers yet |
| 7b Crawler core (headless) | In `src/Core`: the crawler model and health, BFS pathfinding, claiming, spawning when a Home is built, pruning kills; base commands Wander, Idle, Eat, Frustrated, Starving. `PacingTests` extended to settle food supply and the lifespan clock. **Gate:** a stable garden feeds its crawlers with margin. The coarse catch-up, checked against the fine sim (here, not later: once crawlers exist, closing the game would kill them) | Crawlers live and die correctly in tests and survive a 72-hour catch-up |
| 7c Crawlers on screen | Bodies walking links, command tint, carried fruit; the Crawlers view (halos, live list), the crawler card, the Home card, the Garden card's count; the performance check against the idle CPU targets (what moves and draws in Ambient and hidden). Then a short personal playtest | First playable crawler build |
| 7d Wisdom and the skill map | Wisdom earning; the 41-node map panel (prototyped first, in parallel with 7a: legibility at widget size is the risk); buying along edges; the alert; journal lines; the hub's four jobs (Research, Power, Tend, Breed), then Ponder, Dance, Wisdom+, Idle to Ponder, and the stat boosts | The crawler progression loop |
| 7e Shaman and Elite | The Shaman with Bless, Buff, Execute (Flag button, seek and execute); the Elite with Elite Speed, Elite Health, Extra Elite; Extra Shaman; Tend Refresh | The full skill map |
| 7f Records | Away note lines, tracking and export columns, Codex entries (Crawler, Elite, Shaman), journal moments; the save version settled (v10 or optional fields on v9) | Crawlers fully part of the records |
| 7g Home Hub path, wild variants, tuning | **Design first** (Jeremy, with a chat agent, alongside 7b–7e): the Home's Hub path and any Home wildflower variants (**designed Dec 10**: see Crawlers, Decided in the 7g design). Then a sim tuning pass (ratios, the map's cost c) and a personal playtest | Step 7 closes |

## Parked ideas

From the first draft, not contradicted by the anchor but not scheduled. Candidates for the "Events and surprises" and "Identity" topics:

- Each bloomed Bloomling releases a seed that drifts up and becomes a star in the background, a visible record of every evolution.
- Day and night tied to local time; seasons over weeks.
- Rare events: visiting comets, creature migrations, special blooms.
- Lifetime garden stats (age, blooms, tallest stem) as Almanac material.
- Onboarding beyond the opening tutorial (done, Nov 3): gentle hints for later features (Bloomlings, wildflowers, the Hub) spread over the first days.

## Open questions

None at the moment.

Settled since the first draft: platform (Godot); "is there any care need?" (no; neglect only slows growth, by running the garden low on power). Settled in the pacing pass: no power blobs (power stays link flashes and node brightness, at a cadence of every few seconds); blob rates are at real speed. Settled Oct 26:
- **One plant per garden.**
- **No save migration until release.** Old v29 saves are not carried over, and prototype save formats may break freely before release.
- **Distribution:** probably Steam.
- **Catch-up cap:** 12 h (Jeremy, Dec 10, after the beta; was 72 h), the catch-up spread over frames with a ring on the core (see Catch-up on return).
- **Core links:** the core starts with 1 link (the old unlock track gave +1 at 15,000 genes; step 5 sells one at 4,000 genes in the core track).

## Next topics

Design layers still to work through:

- [x] Information display: the readout and the selected part panel (step 3b)
- [x] UI revision (step 3d): hovering shows nothing but the ring; one card in a fixed spot; the core's half-ring menu; the core tappable in Ambient mode to wake the garden. Build mode itself is unchanged, now opened from the core's menu
- [x] Manual planting (step 3e): free, a bud that starts at once and grows on its own like every node bud, hurried by growth blobs (see Growth and pruning)
- [x] Power visuals at the top of the range (step 4): size and brightness follow the square of the fill, steep near full, and swell at half the overfill past it (see Size follows fill)
- [x] Stat tracking and Almanac (step 4): small lifetime totals and four time series, a debug export, the Almanac as a journal of moments (see Step 4)
- [x] Specialist effects: Resistor, Amplifier, Buffer (step 5): in the wildflower table; numbers are placeholders
- [ ] Long-term pacing beyond week one
- [x] Crawlers (step 7, from Dec 4; built 7a–7g, played in playtest 3, Dec 10–15; the fixes on `claude/playtest-3-fixes-66a745`, merged Dec 15, see `docs/playtest-3-notes.md`)
- [ ] **Next, in order** (Jeremy, Dec 15): (1) ~~rename today's seedling to the **Bloomling**~~, freeing "seedling" (done Dec 15, on `claude/bloomling-rename`: see Bloomlings and evolutions); (2) ~~a **prettier skill map**~~ (done Dec 15, on `claude/skillmap-pretty-e1ff7a`: the vines look, see Built in 7d (the skill map))
- [ ] **The next phase: a prestige layer** (Jeremy, Dec 15): grow a seedling and launch it into a new plant, with a permanent unlock (the first: the Home from the start). Optional, never forced. To design first: what grows a launchable seedling, what carries over, what buys the unlocks
- [ ] Review the beta testers' logs (Jeremy to collect them; runs alongside step 7)
- [ ] Foreshadowing the Hub earlier (beta feedback, kept by Jeremy Dec 4; not scheduled)
- [x] Choice-based core levels and Bloomling slot timing (step 5): replaced by the three gene-spending tracks, with Bloomling slots in the core track
- [x] Which basic node each evolution becomes, and its fruit (step 5): the evolution table and its record in the Almanac
- [x] Step 5 open points (destruction exception, 5a, rename scope, planted buds growing wild, Expansions dot (decided with the alerts), content batching, gene totals)
- [x] Build step 5 (5a prep, 5b tracks, 5c Bloomlings, 5d wildflowers and the Hub), then the real-week tuning check (closed Nov 14)
- [x] Alerts: a faint ring closing in on whatever waits (the core, the Hub, a Bloomling), and a red dot on the core menu's Expansions slot (see Alerts)
- [x] Hub details: respec, built Nov 3 (the paths, point curve and milestones are set by the step 5 addendum; upkeep per upgrade a placeholder: see Built: the Hub)
- [x] Onboarding: the opening tutorial (Jeremy's script, Nov 3; built, and done for now (Jeremy, Nov 3): later features such as Bloomlings, wildflowers and the Hub may get hints of their own another time). A new garden (the core with its first stem) walks thirteen steps in a small panel (Active only): a header ("Getting started" and six pips: a step and its wait share one, the welcome, the core and the send-off have none), the step's title with its part's mark, its text (a dot in a blob's colour for Growth and Genes), and Continue where the step waits for it. By default it sits under where the parts' info panel opens, lined up with it; dragged, it stays put. The next thing to touch is beckoned with a breathing gold ring (a part, a bud button, a core menu slot, the pot's button) or frame (a card's Forming line, Research's Buy). **After the beta testers (Dec 1):** one took a long while to find where to grow the grove, and new players didn't know what or where the core is. So a gold arrow from the panel now points at exactly the thing to click, whatever is beckoned (ui-style.md 3.12): it is a straight line from the nearest point of the panel to the nearest point round the target, steering round nothing (the player moves the panel if it is in the way; Jeremy, Dec 1, after a first build that curved round things jumped as the panel moved). On Tending Mode, while the core is held, it points at the empty pot to drop it in (Jeremy, Dec 1). It is only for something to click: none on the waiting steps (their part and Forming line are to look at), and it shows 0.4 s after its target changes, once a toolbar or window coming up has settled. And a new step after the welcome, "Meet your core", shows a small picture of the core and points at it. The steps' texts are otherwise unchanged (Jeremy, Dec 1). Power and fill, fruit, and wildflowers were considered as extra steps and left for now (Jeremy, Dec 1).

  | Step | Title | Passed by | Beckoned | Held back |
  |---|---|---|---|---|
  | 1 | Welcome to Space Garden! | Continue | — | every bud, prune, Build, Expansions |
  | 1b | Meet your core ("This is your core, the heart of your garden. It makes power that flows out along the stems.", with a picture of the core) | Continue | the core | as 1 |
  | 2 | Grow a Grove | a grove bud started | the stem, then its grove button | other buds, prune, Build, Expansions |
  | 3 | Wait for the Grove | the grove out | its stem (selected for you), then the card's Forming line | every bud, cancelling, prune, Build, Expansions |
  | 4 | Grow a Stem | a stem bud started | as 2 | as 2 |
  | 5 | Wait for the Stem | the stem out | as 3 | as 3 |
  | 6 | Grow a Lab | a lab bud started (no wait) | the new stem, then its lab button | as 2 |
  | 7 | Tending Mode | the core in a Gravity Pot | the core, Build, the pot's button, the core | other tools, moving the garden, potting any other part, prune |
  | 8 | Tending Mode ("Gardening tools are just used to arrange your garden…") | build mode closed | the build bar's checkmark | as 7 |
  | 9 | Wait for Genes | Expansions opened | the core, Expansions | — |
  | 10 | Wait for Genes ("While waiting for your genes to accumulate, try doing the following steps:", then the soft checklist below) | the first stem upgrade affordable, checklist done or not | — | — |
  | 11 | Research Stems | the first stem upgrade bought | the core, Expansions, the Stems card's Buy | — |
  | 12 | Next steps ("You're doing great! Here are some things to explore next:", with the Next steps checklist; no button: a chevron in its header, beside how many items are done ("NEXT STEPS 5/16"), minimizes it to the header and opens it again, as does a click on the strip; kept in the save. Jeremy, Dec 1) | every item on it ticked | — | — |

  **Checklists** (Jeremy's plan, Dec 1; `Core/Checklist.cs`). Two lists under the step's text, each item a row with a tick circle (filled in the accent once done) and its name, a child indented under its parent and shown only once the parent has ticked (it ticks only then too). Every item is a check on the garden, or the player's act for the garden info and the Almanac opened and Ambient mode tried (whenever), so one already done ticks at once. The soft list runs from Wait for Genes until Next steps; Next steps' own items tick on it. An item with a popup brings one as it ticks: "COMPLETED", the part's icon and the item's name, its text and OK, above the tutorial's panel (beside the plant once it's gone), Active only, queued one at a time. Saved (`GardenSave.Checklist`: ticked, acted, popups waiting); an older save, or a garden past the tutorial, has none.
  - **Soft (Wait for Genes):** Grow another stem (3 stems) ("Stems give you space to grow more flowers."), under it Grow a total of 4 stems ("4 stems is your limit. Upgrade your stem capacity by collecting more genes in your core."), Grow a total of 3 labs ("Labs make genes that let you expand your garden."), Grow a generator ("The more power your flowers have, the more they produce."); Check the garden info ("Garden info gives you an overview of your entire garden."); Open the Almanac to learn more; Try Ambient mode (Dec 1; "Space Garden keeps growing while you work. Ambient mode lets it sit quietly on your desktop.", seen on coming back to Active); Wait for 10 fruit to grow (on the plant at once; Jeremy, Dec 1: was 8) ("Groves produce growth motes that make your new buds grow faster and produce enhancing fruits on each of your stems and flowers."); Wait for your first expansion to become available (it ticks as the step moves on).
  - **Next steps:** the soft list's first four (ticked ones stay ticked), then Grow your 5th stem (prune a flower if you need the space) ("Pruning is free, it only costs the time it takes to grow new buds."), under it Expand and grow a 6th stem ("If you haven't done it yet, get your second generator before expanding further. A small, powered garden is stronger than a big withering one."); Expand and grow a second generator ("If you don't have enough generators your garden will wither and produce less genes, growth and power."); Unlock wildflowers in Expansions ("Every new bud has a chance to grow as a random powerful Wildflower. Manual growth always selects a wildflower of the type you selected, automatic growth (started by growth motes) can also become special white wildflowers."), under it Grow a wildflower ("Amazing! Your first wildflower grew! If you like it, keep it. If you don't, prune it and another random wildflower will appear later."); then, listed at the top level though each still waits for the one before (Jeremy, Dec 1), Upgrade your core links in Expansions and Unlock Bloomlings in Expansions ("Amazing! Now grow a Bloomling in place of a normal flower."), under it Grow a Bloomling ("You just grew your first Bloomling! Select one of the offered powers to evolve your garden."), then Select a Bloomling evolution ("Wait for your Bloomling to power up. Once it reaches full power, your evolution will become permanently active."), then Wait for your Bloomling to evolve (a bloom) ("You're on your own from here! Keep growing your garden to discover more incredible things :)"), the last ("When Bloomlings evolve, they turn into a wildflower and apply their evolution to your entire garden."). Once every item is ticked and the last popup closed, Next steps turns into a final step, "You're on your own!" ("You're on your own from here! Keep growing your garden to discover more incredible things :)", OK ends the tutorial), with a burst of confetti (Jeremy, Dec 1).

  Held-back buttons are greyed and do nothing. Every step is a check on the garden or the player's act, so a step already done is passed at once (a wild stand-in for the bud counts). Until the lab is planted, growth blobs start no passive buds (fruit only). While the tutorial runs, until its lab is out, buds and fruit grow twice as fast, on their own and from growth blobs (`Tuning.TutorialGrowthSpeed`, Jeremy, Nov 3). The step is saved (`GardenSave.Tutorial`); a garden from an older save has none. Code: `Core/Tutorial.cs` (steps, texts, `Allows`), `Garden.StartTutorial`/`AdvanceTutorial`/`ActTutorial`/`TutorialAllows`, `Widget.UpdateTutorial`/`Beckon`. Dev aids: `--notutorial`; `--tutorial=STEP` starts a new garden at that step, and `--tap=spot` taps the step's part (for screenshots).
- [x] **Bug, Windows: a flash at launch** (Jeremy, Nov 3; found and fixed Nov 15). **Cause:** the engine shows its window (at the screen's top-left, at the project's viewport size, 922×518 then) before any of our code runs, and it showed twice: black for about 20 ms (the early GDI clear at `ShowWindow`), then grey (#666666) for about 130 ms (the first frame presented, before `ClickThrough` makes the window layered at alpha 0). Found with a watcher logging the window's style, rect, layered alpha and a screen pixel every millisecond, with Jeremy watching (three runs, `--traytest`). Back from the tray there was no flash, by log or by eye. **Fix:** the engine's window opens at 8×8 (`window/size/viewport_width/height`; Windows makes it 133×51, its smallest) and clears to transparent (`rendering/environment/defaults/default_clear_color`), so all that can show is a 133×51 flicker in the top-left corner, which Jeremy could barely see, if at all ("Keep fix 2"). Also the fade-in now caps a frame's step at 1/30 s, so it starts from nothing after the first long frame (it jumped to 44% back from the tray). Ruled out on the way: resizing the window to the screen (`CoverScreen`) is clean at alpha 0; hiding the window while resizing made a full-screen flash of its own (the garden came back already faded in). The earlier tries: `ITaskbarList.DeleteTab` stays (no taskbar button); the fade from 0 stays; the off-screen start (`initial_position` -32000) never worked, as Windows put the window at 0,0, so it is removed. Dev aid: `--traytest=SECONDS` sends the garden to the tray and back every SECONDS from 5 s in.
- [ ] Playtest notes, Nov 3, **judged after the beta** (Nov 14; see the Beta watch-list under Step 6):
  - Next-unlock alert in the garden view (the next upgrade's timing even while one is affordable, to save past a stem for power): only if the Expansions panel's timer on Buy proves not enough.
  - The garden card's "Next: +1 stem" line (whether to name it "next research").
  - A "grow wild" bud (choose to grow a wild ??? with a longer incubation) and the wild rework (with it, selecting a part always by hand): only if wildflowers feel too random or too rare at the 25% chance.
- [x] Playtest notes, Nov 3, closed (Nov 14): the 25% wild chance (flat while a slot is free) and transfer following the fill are kept as they are; the resizing rule of Nov 9 (scale round the core's nearest screen corner, pull back inside when growing) is kept; a wild mutation (turning a part into its wild variant) stays dropped.
- [ ] Identity: what makes each garden uniquely yours after months
- [ ] Events and surprises: rare blooms, seasons, day and night
- [ ] Audio: likely silent by default
- [x] Final name for genes: genes (Jeremy, Nov 4).
- [x] Player-facing terms (Jeremy, Nov 4; in the game's text, not the code's names or this doc): Expansions for Research, tending mode for build mode, tending tools for the shaping tools, motes for blobs, drain for upkeep, max power for a part's store, links for connections, power gen ("Power gen" on the cards since the UI pass, Nov 12; was "Gen") for power made, wildflower as one word, notes for the lab's fruit (was research), grow for plant (grow a Bloomling, grow the Hub), and the garden for the whole structure (never the plant). Sentence case for labels, titles and headings, names keeping their capitals; American spelling. The full list of the game's text is `docs/TEXT_PASS.md`.

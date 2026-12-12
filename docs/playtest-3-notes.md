# Playtest 3: Jeremy's notes (crawlers, step 7)

Jeremy's own playtest at tag `playtest-3` (`eaf9594`): all of step 7, phases 7a–7g, before the robust tuning pass. Fixes go on `claude/playtest-3-fixes-66a745`, one commit each. Balance waits for the tuning pass: only numbers Jeremy names are changed.

Each note is sorted as a **bug**, a **clarity point** (any question or confusion; the game element responsible is named), **balance or pacing**, or a **request**.

**Known going in** (left failing for the tuning pass; see `DESIGN.md`, Built in 7g):
- `FoodGateTests.OneGroveFeedsOneCrawler`: one lone grove loses its crawler at the Home's upkeep of 10.
- `ACatchUpAgreesWithLivingThroughItWithEveryJob` (`sink: False`): catch-up starves fewer crawlers than living through it (9 against 20) and breeds fewer (16 against 26).

## Fixed (with commit)

- **Hide "Reaching the core" at 0%** (request; Jeremy: "hide 'reaching the core' when its at 0%"). This row is on a gene maker's part card (`Card.cs`, the Genes block). It now shows only once the share rounds to 1% or more, the same rule the "Reaching the Hub" row already uses. It is a view change with no rule behind it, so there is no test. It builds but hasn't been checked on screen.
- **The Hub's card vanished when the Hub was selected** (bug; Jeremy: "when i select hub, the hub info disappears", then "hub basic info disappears when the hub upgrade panel is open"). The cause is not the fix above. UI batch 4 (`db1c83e`, Nov) hid the Hub's own part card whenever the Hub panel was open (`Card.Covered`, set in `Widget.cs`). The idea was that the panel already showed everything and the card would show faintly through it. The panel stays open until its button or ✕ closes it, so selecting the Hub with the panel still open showed no card at all. That rule is now removed, and the Hub's card shows like any other part's. One trade-off: if the panel sits over the card, the card can show faintly through it again. It builds but hasn't been checked on screen.

- **Crawlers or parts, never both** (request; Jeremy: "don't allow selecting a crawler unless in crawler view", then "when in crawler view, don't allow selecting nodes, just crawlers"). A crawler used to take the hover and the press before the part under it in every view (`Widget.cs`: the hover pass and the left-press handler). Now `Widget.PartsTakeTaps` (off while the Crawlers view is on, `GardenView.CrawlerHalos`) decides which one gets them:
  - **In the Crawlers view:** only crawlers are ringed and tapped. A press on a part does nothing: no selecting, no dragging, not even a potted part. A crawler's card stays open, because crawlers move and a near miss shouldn't close it. Parts still hold the pointer, so clicks on the plant don't fall through to the desktop. A click off the plant still puts the card away.
  - **In every other view:** only parts are, as before crawlers.
  - **Not done:** a part already selected when the view is turned on stays selected, with its toolbar.
  - The `DESIGN.md` line (Built in 7c, Cards) is updated. It builds but hasn't been checked on screen.

- **The skill map ramps from 5 wisdom** (balance; Jeremy: "base wisdom cost is way too high. First node should cost 5 wisdom and ramp up faster for the first few"). **Done on master by the main session** (Dec 12, uncommitted when this was written), not on this branch. The first node costs 5 and each one after costs twice the one before (5, 10, 20, 40, 80, 160, 320, 640) until the 9th purchase meets the old curve (c × 1.025^(n−1) × n^0.77, c 120). See `Tuning.SkillFirstCost` and `SkillEarlyGrowth`. This branch first set `SkillBaseCost` to 5 (`30dd7b2`) and reverted it so it doesn't clash with master.

## For the tuning pass

None yet.

## Design questions

- **The skill map's ramp** (Dec 12): settled by Jeremy and done on master (see Fixed). The three curves first offered here (n², a steeper power, doubling to node 6) are dropped.

## Parked

None yet.

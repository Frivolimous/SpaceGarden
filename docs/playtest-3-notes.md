# Playtest 3: Jeremy's notes (crawlers, step 7)

Jeremy's own playtest at tag `playtest-3` (`eaf9594`): all of step 7, phases 7a–7g, before the robust tuning pass. Fixes go on `claude/playtest-3-fixes-66a745`, one commit each. Balance waits for the tuning pass: only numbers Jeremy names are changed.

Each note is sorted as a **bug**, a **clarity point** (any question or confusion; the game element responsible is named), **balance or pacing**, or a **request**.

**Known going in** (left failing for the tuning pass; see `DESIGN.md`, Built in 7g):
- `FoodGateTests.OneGroveFeedsOneCrawler`: one lone grove loses its crawler at the Home's upkeep of 10.
- `ACatchUpAgreesWithLivingThroughItWithEveryJob` (`sink: False`): catch-up starves fewer crawlers than living through it (9 against 20) and breeds fewer (16 against 26).

## Fixed (with commit)

- **Hide "Reaching the core" at 0%** (request; Jeremy: "hide 'reaching the core' when its at 0%"). This row is on a gene maker's part card (`Card.cs`, the Genes block). It now shows only once the share rounds to 1% or more, the same rule the "Reaching the Hub" row already uses. It is a view change with no rule behind it, so there is no test. It builds but hasn't been checked on screen.
- **The Hub's card vanished when the Hub was selected** (bug; Jeremy: "when i select hub, the hub info disappears", then "hub basic info disappears when the hub upgrade panel is open"). The cause is not the fix above. UI batch 4 (`db1c83e`, Nov) hid the Hub's own part card whenever the Hub panel was open (`Card.Covered`, set in `Widget.cs`). The idea was that the panel already showed everything and the card would show faintly through it. The panel stays open until its button or ✕ closes it, so selecting the Hub with the panel still open showed no card at all. That rule is now removed, and the Hub's card shows like any other part's. One trade-off: if the panel sits over the card, the card can show faintly through it again. It builds but hasn't been checked on screen.

- **Select a crawler only in the Crawlers view** (request; Jeremy: "don't allow selecting a crawler unless in crawler view"). In the garden, pressing a crawler's body used to take the press before the part under it in every view, and so did its hover ring (`Widget.cs`: the hover pass and the left-press handler, both via `GardenView.CrawlerAt`). Both now go through `Widget.CrawlerUnder`, which finds nothing unless the Crawlers view is on (`GardenView.CrawlerHalos`). Outside that view, the press and the hover go to the part underneath. The Crawlers window's list is only open inside that view, so nothing changes there. The `DESIGN.md` line (Built in 7c, Cards) is updated. It builds but hasn't been checked on screen.

## For the tuning pass

None yet.

## Design questions

None yet.

## Parked

None yet.

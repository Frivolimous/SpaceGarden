# Playtest 3: Jeremy's notes (crawlers, step 7)

Jeremy's own playtest at tag `playtest-3` (`eaf9594`): all of step 7, phases 7a–7g, before the robust tuning pass. Fixes go on `claude/playtest-3-fixes-66a745`, one commit each. Balance waits for the tuning pass: only numbers Jeremy names are changed.

Each note is sorted as a **bug**, a **clarity point** (any question or confusion; the game element responsible is named), **balance or pacing**, or a **request**.

**Known going in** (left failing for the tuning pass; see `DESIGN.md`, Built in 7g):
- `FoodGateTests.OneGroveFeedsOneCrawler`: one lone grove loses its crawler at the Home's upkeep of 10.
- `ACatchUpAgreesWithLivingThroughItWithEveryJob` (`sink: False`): catch-up starves fewer crawlers than living through it (9 against 20) and breeds fewer (16 against 26).

## Fixed (with commit)

- **Hide "Reaching the core" at 0%** (request; Jeremy: "hide 'reaching the core' when its at 0%"). This row is on a gene maker's part card (`Card.cs`, the Genes block). It now shows only once the share rounds to 1% or more, the same rule the "Reaching the Hub" row already uses. It is a view change with no rule behind it, so there is no test. It builds but hasn't been checked on screen.

## For the tuning pass

None yet.

## Design questions

None yet.

## Parked

None yet.

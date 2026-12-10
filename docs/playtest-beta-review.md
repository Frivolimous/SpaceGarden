# Step 6 beta review: testers' feedback and logs

Review only. Nothing in `DESIGN.md` or the code has changed. Each point has its evidence and a suggested action: **fix now**, **design question** (for Jeremy), or **leave**.

## Sources

| Tester | Feedback text | Logs |
| --- | --- | --- |
| **Gabe** (Gabriel; export `tracking-20261209-101350`, Dec 9) | One message, Dec 9: he stopped playing because the game froze every now and then, mostly overnight | history, totals, journal, events (no `-hourly.csv` in the set) |

Apart from Gabe's one message, the categories below come from the logs, so they record behaviour, not opinions.

## The garden at a glance (age 196 h, about day 9)

- **Played actively** for 0–31 h and 45–55 h of age, then briefly at 72–79 h. After that it went untended, apart from one return at 196 h to spend Hub points and buy upgrades. Long absences: 14.6 h (30.7 → 45.3), 18 h, 3 d 23 h minimised (capped at 72 h of growth), and 1 d 21 h closed.
- **Genes:** 1.48 M earned, with 56 k banked at the end. By day: 109 k, 186 k, 146 k, 189 k, then a flat 205 k a day on days 5–7 with nobody tending.
- **Upgrades:** 20 stems, 8 generators, core track to #11 (the Hub and 4 seedling slots). Hub: 34 points, all spent: Stem 5, Lab 5, Generator 5, Hub 3, Pulsar 3, Big Stem 1, Wild Lab 1.
- **Wildflowers:** 9 of a limit of 10, 20 kinds discovered. Evolutions: More Power → Lichen, Rapid Evolution → Wild Lab, Wild Bloom → Moonflower.
- **Starving:** no starving events at all. The labs' fill never dropped below 69% at any seedling moment.

## Pacing

| Milestone (garden age) | This tester | Jeremy, playtest 1 | Jeremy, playtest 2 | Sim, medium (Nov 9) |
| --- | --- | --- | --- | --- |
| First generator | 0.2 h | | | ~2 h |
| Core link #2 | 3.2 h | | | ~10 h |
| First evolution chosen | 21.2 h | | | |
| **Hub bought** | **45.3 h** | 39.4 h | 36.2 h | ~day 6.6 (median) |

- **Time to Hub** (balance and pacing; core track, Hub at 56 k). The tester bought the Hub on the same click burst that bought Wildflower slot #8. They came back to 90 k banked after the 14.6 h absence, so they took the Hub about as soon as they could afford it. That's a second real player reaching the Hub around day 2, against the sim's day 5–6.6 target. The sim's medium player is again about 2.5–3× slower than real play, and it was meant to stand for a realistic first-timer. → **Design question:** is a day-2 Hub acceptable? If so, retire the "after day 5" target. If not, the sim needs recalibrating against real logs before any cost change.
- **Plateau** (balance and pacing; power and drain). From day 4 the garden settled at about 8.45 k stored power, with gen and drain level (170/s against 170/s) and genes flat at 205 k a day. That matches playtest 2's plateau ("nothing left to do"). The plateau is now the crawlers' cue (the Home Node), so → **leave**, and note that this tester stopped tending at about day 3, where Jeremy's own plateau fell.
- **Spending in bursts** (balance and pacing; the next-upgrade alert). Most purchases come in clusters of 2–12 within seconds of a return (1.1 h, 3.2 h, 17.8 h, 45.3 h, 54.3 h, 196.2 h). Expected for an idle widget → **leave**.

## Watch-list answers (`DESIGN.md`, Step 6, Beta watch-list)

| Item | Evidence | Answer |
| --- | --- | --- |
| **Next-upgrade alert: do players save past a stem for power?** | At 21.2 h, with 20.4 k banked, they bought Generator #3 (17 k) over the cheaper Stem #9 (10 k), then bought the stem 2 h later. At 54.3 h they bought Generator #4 (31 k) before Stem #13 (19 k). At 196 h they alternated generator and stem caps. | **Yes**, they save past a stem for power when they need it. Fine. |
| **The "Next" line's wording** | Logs can't show this. | Open until the written feedback arrives. |
| **Wildflowers too random or too rare ("grow wild" bud)** | Not rare: 8 wild kinds by 30 h, 9 of 10 slots filled at the end. 12 of about 64 planted buds after the first wildflower slot grew wild (19%, below 25% because full slots stop the roll). **Half of them were rejected at once:** a Resistor 3 out of 3 times (pruned after 4 and 15 min, or cancelled after 1 min), Tendril 2 of 3, Twin Star 1 of 1, Lichen 1 of 2. Of the passive ones, the Wild Lab, Moonflower and Buffer were pruned within minutes to hours. | **Rarity is fine. Randomness is felt:** the player undoes about half of planted wild buds. See the clarity points below on the Resistor. → **Design question.** |
| **Seedling spiral (gardens sinking while a seedling fills)** | The lowest stored power while a seedling filled was 57% (Rapid Evolution, 30 k target, drawing 6.7/s). Otherwise it stayed at 93–94%. No starving events, and labs stayed at 81–96% at each choice and bloom. | **Not seen.** Jeremy's weighted transfer rule holds for this garden. But see the stalled seedling under Bugs. |
| **25% wild chance feel** | As above: about 19% realised, half undone. | Fine on rate. The cost of undoing (prune and replant) is what the player feels. |
| **Transfer following the fill; resizing** | Logs can't show these. | Open until the written feedback arrives. |
| **Foreshadowing the Hub** (the known open point) | The Hub was bought and planted at depth 4. **Three minutes later** the player pruned the whole branch holding it (7 stems, 4 labs, 2 generators, a grove, a Pulsar, the Hub and 37 fruit) and replanted the Hub straight on the core. | The Hub surprised them on placement too, not only on timing. Supports foreshadowing it, and suggests saying *where* it belongs before it's bought. → **Design question.** |

## Points by category (this tester, from logs)

### Bugs

- **Freezes, mostly overnight. This is why Gabe stopped playing** (the catch-up on return: `Main.CheckVisibility` → `CatchUp`). Every return from hiding simulates the time away in one go on the main thread, capped at 72 h. `DESIGN.md` (Crawlers, Cost) puts a 72-hour catch-up at about 9–15 s on Jeremy's i7 in a Debug build. A tester's machine could be slower. Gabe's overnight returns came after 14 h 36 m, 17 h 58 m and 3 d 23 h (capped at 72 h) hidden: the window would hang for several seconds to tens of seconds each time, with no sign that anything is happening. **His log shows how he reacted each time:**
  - After the 14.6 h return (45.33 h), he minimised and restored the garden 4 times and closed and reopened it twice, all within about 40 s.
  - After the 18 h return (54.39 h), the next thing he did was minimise and restore it twice, then close it for 6 h 20 m.
  - After the 72 h return (150.84 h), he minimised and closed it at once, for 1 d 21 h.
  - The short daytime returns show nothing like this.

  His log has no "Woke" events, so these were minimise and lock returns, not sleep. Two things to confirm with Gabe: did it **recover** after a while, or did he have to kill it? And did it freeze **on returning** in the morning, or was it already frozen while he was away? The crawlers make catch-ups slower still, so this matters more for step 7. → **Decided (Jeremy, Dec 9), not built yet:**
  - **Lower the catch-up cap from 72 h to 12 h** (`Tuning.CatchUpCapSeconds`).
  - **Measure** the catch-up time in the release export, at 12 h and at 72 h.
  - **Consider a progress ring** on the core ("Catching up…"), which needs the catch-up split across frames (`Garden.Grow` already keeps a clock, so `Main` can feed it a slice each frame). Decide after measuring.
- **A seedling never offered evolutions** (seedlings; the transfer weight rule). The last seedling emerged at 78.9 h and still had no "Offers" event at 196 h: 117 h of age. Offers roll only when a seedling's own store is full (`Garden.CheckSeedlings`). A plausible cause: with the garden steady at about 83% full, neighbours stop feeding a weight-1.2 seedling at around 1 − 0.17 ÷ 1.2 ≈ 86%, so it may never reach 100%. Earlier seedlings emerged into gardens 92–96% full, and theirs rolled within 2 minutes. Unconfirmed: it needs the save, or a test of a seedling in a garden held at 80–85% full. → **Fix now** (investigate first). An unfilled seedling with no alert is a silent dead slot.

### Clarity points

- **Where the Hub goes** (the Hub's card, or the Expansions entry, says nothing about placement). This tester planted it mid-branch, then pruned 60-odd parts to move it to the core. → **Design question** (fold into foreshadowing the Hub).
- **What a Resistor is for** (the Resistor's Codex text, and the absence of any preview before the bud commits). Each of the 3 Resistors was undone within minutes. "Resistor visibility" was already open on Nov 9. → **Design question.**
- **A seedling pruned before its offers, twice** (the seedling while filling: no sign of progress or time to offers). At 30.1 h one was pruned 1 min after emerging. At 78.8 h one was pruned 4 min after emerging and a new one planted elsewhere at the same depth. That reads as "it isn't doing anything" or "wrong spot". → **Design question:** show the fill and the time to offers on a filling seedling (this also covers the stalled-seedling bug).
- **Seedling slots bought before he knew how to use them** (the seedling slot's Expansions entry, and the build bar's seedling). He bought slot #3 at 5.1 h and slot #5 at 10.3 h, but planted his first seedling only at 18.5 h. That's 13 h with a slot free, across 3 active visits. → **Design question:** should buying a seedling slot point to the build bar's seedling?
- **Buds left waiting for hours** (buds grow only from growth blobs; nothing shows a bud's progress or why it's slow). He cancelled a grove bud 6.3 h after planting it (48.0 → 54.4 h) and a Lichen bud 24 h after planting it (54.4 → 78.7 h). → **Design question** (check first whether a bud can stall, e.g. far from every grove).
- **Wild buds cancelled before they grow** (the bud already shows its wildflower kind). Tendril, Twin Star, Resistor and Lichen were cancelled, the Twin Star before it was ever discovered. The preview works as intended, and it tells us the player wants the choice. → **Leave**, but count it toward the randomness question above.

### Balance and pacing

- **Hub on day 2 against the sim's day 5–6.6** (core track costs, or the sim). See Pacing. → **Design question.**
- **Plateau from day 4 at a flat 205 k genes a day** (end of the garden-only goals). → **Leave** (the crawlers' Home Node answers it).
- **Hub points piled up while away** (Hub point curve). 9 unspent points at 78.7 h and 16 at 196 h, spent in seconds on return, spread across 7 paths. Several paths stayed viable. → **Leave.**
- **The Resistor is never kept** (the Resistor's value). 0 of 3 kept, and `grown_resistor` is 2 in all. With one tester this is weak evidence. → **Design question**, tied to its clarity point.

### Requests

- None from Gabe yet.
- **Jeremy (Dec 9), not built:** a progress bar in Tending (the build bar) showing progress toward the next shaping tool. Tools are gained by garden size (Trellis 15, second Gravity Pot 25, Gravity Well 40). Gabe gained the Gravity Well at 54.3 h but never placed it.

### Things they liked

- None stated (the feedback is missing). From behaviour: they came back over 9 days and spent every Hub point. They kept a Tendril → Big Stem chain from 18 h and made the Hub levels varied.

## Avi (export `tracking-20261210-085723`, Dec 10; logs only)

Garden age 143.8 h, 818 k genes, 352 of 495 parts pruned. Hub at 66.9 h, though affordable from about 57 h (he was away). He left the widget showing through long untouched stretches, with no hidden spells; the only long catch-up was 72 h on launch after 6 d 16 h closed.

- **Bug, confirmed again: a seedling sometimes never gets its offers.** The seedling planted at 39.9 h (depth 5, no generators or labs within 3 links, labs 71% full, drain above gen) had no offers 3 h later. He pruned its whole branch and planted one at depth 2, beside a generator: its offers came 10 s after it emerged. Same pattern as Gabe's stalled seedling. **Distance from power is not the cause:** his other four seedlings got offers within 10–40 s, including one at depth 6 with nothing within 3 links (28.3 h) and one at depth 8 (143.7 h). The cause is still unknown. → **Fix now** (investigate).
- **Works: a seedling keeps its chosen evolution when pruned.** At 7.26 h he pruned the seedling a minute after choosing Resonant Frequency and replanted it closer in (depth 7 → 4). It re-emerged "taking up Resonant Frequency". Players do move seedlings to better spots. → **Leave.**
- **Balance: the generator cap's price jumps from 2 k to 17 k.** Generator #2 was 2,000 (5.5 h), and #3 cost 17,000 (bought at 15.1 h). In between, his drain stayed above his gen (73–79 against 67), so this cliff came exactly when he was short of power. The track goes 1 k, 2 k, 17 k, 31 k, 50 k (`Tuning.GeneratorCosts`). → **Design question:** is the ×8.5 step meant to be there?
- **Pain point: the 72 h launch catch-up.** After 6 d 16 h closed, the game caught up 72 h on launch, and his first logged action was a minimise and a restore at that moment. That is the same reaction Gabe showed after long returns, so it supports the freeze bug. He also lost 88 h of growth to the cap. The planned 12 h cap would have cost him 148 h. → Feeds the catch-up decision: measure first, as planned.
- **Playstyle: banks Hub points, spends them in bursts.** He reached 17 unspent points while away and spent them all in one minute on his return: Stem 5, Generator 5, Amplifier 3, Hub 1. He spent 300 k genes in the same two minutes (seedling slot #10, wildflower slot #11). → **Leave.**
- **Liked (inferred): wildflowers.** His garden sat at the wildflower limit in every hourly sample (7 of 7 at the end), and he bought each wildflower slot soon after he could afford it. The slots, not the wild chance, were his bottleneck. → **Leave.**
- **Balance: a seedling in a hungry garden crawls.** Resonant Frequency (10 k target) took 16 h to bloom, drawing 0.2/s. The garden's drain was above gen for hours 7–15 (73 against 67). The weight rule protects the garden, but the seedling starves instead. → **Design question.**
- **Balance: overloaded from the start.** Hours 1–3: 5 labs on 1 generator, drain 54–57 against gen 38, labs 36–59% full. He bought a wildflower slot (1,500) before Generator #1 (1,000, at 3.1 h), and pruned about 25 parts in two sprees at 1.9 h and 2.3 h. → **Clarity:** nothing tells a new player "more labs than power: buy a generator".
- **Clarity: labs pruned when their fruit is full.** About 37 "lab, with 3 fruit" prunes, usually replanted as a lab nearby. Gabe did the same. A full lab may look finished. → **Design question:** does a lab with full fruit read as done?
- **Clarity: very deep layout.** Labs at depth 8–13, against the advice of 4 links from the core. His genes plateaued at about 5.7 k/h, against Gabe's 8.5 k/h. → **Design question:** does the game say where labs work best?
- **Playstyle: rerolls buds for wildflowers.** At 66.9 h he changed one bud's kind 5 times in a minute. At 143.75 h he cancelled a Seed Pod and a Lumber Grove within seconds, keeping a Lichen. That's allowed and not balanced against. → **Leave.**
- **Second Path offered 4 times out of 4, never taken.** Uniform dice over a shrinking pool make that about a 5% chance. Not a bug. → **Leave.**

## Action items (feedback closed, Dec 10)

**Decided, to build:**

1. **Catch-up freezes** (Gabe, supported by Avi): lower the cap from 72 h to 12 h, measure catch-up time at 12 h and 72 h, then decide on a "Catching up…" progress ring.
2. **Tending progress bar** toward the next shaping tool (Jeremy).

**To deal with (Jeremy, Dec 10):**

3. **Hub foreshadowing and placement:** Gabe pruned about 60 parts to move it onto the core.
4. **Seedling slot to build bar (to consider):** Gabe left a slot unused for 13 h.

**Closed (Jeremy, Dec 10):**

- **Early overload hint:** fine.

- **A seedling that never gets its offers:** fine, not investigated.
- **Hub timing:** accepted. The sim's player is not as efficient as real players, so day 2–3 is fine and the sim's day-6.6 target no longer guides costs.
- **Seedling progress display** and **a seedling crawling in a hungry garden:** already dealt with.
- **Full labs pruned:** fine.
- **Where labs work best:** to consider, probably nothing.
- **The Resistor:** fine; it becomes interesting later.
- **Buds waiting for hours** and **wildflower randomness:** fine, already dealt with.
- **Generator cap jump, 2 k to 17 k:** investigated; it's deliberate and didn't cause Avi's shortage. See below. Suggest **leave**.

### The generator cap's jump (investigated Dec 10)

- **It's deliberate.** Jeremy, Nov 8, after playtest 2: generators felt cheap ("the next one always under an hour's genes away"), so from the third purchase each eases up to about twice the stem bought beside it. The Nov 9 rescale with dearer stems made the third 17,000, against stem 9's 10,000 (`DESIGN.md`, Expansions; `Tuning.GeneratorCosts`). The stem track has the same step at the same point: stem 6 is 1,150 and stem 7 is 6,000. Both mark the end of day 1 (the Nov 4 target: about 10 stems and 3 generators by then).
- **It cost a real player about 4 hours of genes.** Avi earned about 4.2 k genes an hour then; Gabe bought it at 21.2 h after saving past a cheaper stem.
- **Avi's shortage came from his own spending and his absence, not the price.** At 6–7 h he was balanced (gen 67 against drain 64). He then spent on seedling slot #3 (3,500), planted 3 more labs (5 → 8) and a seedling. That pushed drain to 73–79, a mild overload (labs 75% full). He left at 7.8 h. His balance passed 17,000 at about 11 h, while he was away, and he bought the generator within a minute of returning at 15.1 h. At 2,000 it would have waited for his return just the same.
- → **Leave.** The real lesson is item 5: nothing tells him that adding labs past his power is what made the garden hungry.

**Open, no evidence:** the "Next" line's wording, transfer following the fill, and resizing (no written feedback). Gabe's freeze details (did it recover, and did it freeze on return or while away) are still unknown.

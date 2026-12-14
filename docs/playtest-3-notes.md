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

- **The skill map ramps from 5 wisdom** (balance; Jeremy: "base wisdom cost is way too high. First node should cost 5 wisdom and ramp up faster for the first few"). **Done on master by the main session** (Dec 12, committed there), not on this branch. The first node costs 5 and each one after costs twice the one before (5, 10, 20, 40, 80, 160, 320, 640) until the 9th purchase meets the old curve (c × 1.025^(n−1) × n^0.77, c 120). See `Tuning.SkillFirstCost` and `SkillEarlyGrowth`. This branch first set `SkillBaseCost` to 5 (`30dd7b2`) and reverted it so it doesn't clash with master.
- **Ponder looked broken: it now wanders slowly, in pink-purple** (clarity, Ponder; Jeremy: "ponder looks broken. change color to pink-purple and make it wander slowly while pondering"). A pondering crawler used to stand still for 10 s, which read as stuck (`PonderCommand` in `Crawlers.cs`).
  - **Movement:** it now walks one hop to a random neighbour, paced so the walk takes exactly `CrawlerPonderSeconds` (10 s) at its speed when it starts. For a base crawler that's about a third of a wander's pace. With nowhere to step, it stands as before.
  - **Wisdom unchanged:** Ponder's +0.5 a minute used to be paid only while standing (`Colony.Run`). It's now paid for the walk too, both live and in a coarse step, so a ponder earns what it did.
  - **Colour:** `0xD26FD8`, a pink-purple. That keeps it apart from Research's purple `0x9370E0`, Bless's white and Frustrated's red. The skill map's Ponder node keeps its branch's purple, shared with Research.
  - **Catch-up:** a coarse step resolves the hop whole, just as it resolves Wander, and earns the bonus over the hop's time. `JobsTests.PonderWandersOneSlowHopForItsTime` checks the hop, its 10 s and its wisdom, both live and coarse.
  - **Side effect:** Ponder now rolls one extra die (the neighbour), which shifts later dice. `CrawlersEarnWisdomAndPonderingAddsHalf` had relied on the last crawler never rolling Ponder, so it now allows for up to half as much again.
  - **Not checked on screen.**
- **Caps on genes, Hub points and wisdom** (request; Jeremy, Dec 12: "lets add max amounts to hub points, wisdom, genes. i'm thinking max genes is the sum of all 3 next levels, max hub points to spend is 3, max wisdom is sum of next 3 levels"). His answers: the Hub's pool stops at once; show "x / max"; keep anything already over a cap; one away-note line.
  - **Rules:** the gene cap is the three Expansions tracks' next costs added together (`Garden.GeneCap`, enforced in `Deliver`). Hub points cap at 3 (`Tuning.HubPointCap`, in `CatchAtHub`): at 3 the pool stops filling and keeps what it held. The wisdom cap is the next three skill nodes' costs (`Colony.WisdomCap`, via `SkillState.NextCosts`, cached by purchases, in `Colony.Earn`). It follows whatever `SkillMap.Cost` gives, so master's doubling ramp carries over when merged.
  - **Over the cap:** a balance already over (an old save, a Hub reset's refund, the `--genes`, `--hubpoints` and `--wisdom` dev flags) is kept and grows no more. `--genes` now sets the balance exactly, past the cap.
  - **Lifetime totals** (`Genes`, `HubGenes`, `WisdomEarned`, the history and the export) still count everything that arrived, so the logs show what the garden produced, not what it kept. The away note's "X genes reached the core." and "The crawlers gained X wisdom." are production too, and the new limit line explains any gap.
  - **Away note:** "Genes reached their limit after 2h 10m." (and the same for Hub points and wisdom), only when the cap filled while away. The time comes from `GenesFullAt`, `HubFullAt` and `WisdomFullAt`. These aren't saved: a garden that loads already full has nothing new to say.
  - **On screen:** the Expansions header "1,600 / 4,500 genes", the Hub panel "2 / 3 points", and the skill map and Crawlers window "Wisdom: 30 / 70 (+5/min)". A full cap is drawn in its alert ring's colour (`FloatingWindow.NoteFull`). The garden card's gene balance and the Hub card's "Hub points" row don't show the cap.
  - **Tests:** `CapTests` (each cap, over-cap kept, the Hub's pool stopping and restarting, the map complete, the away lines). Three `ResearchTests` that funded purchases past the cap now set the balance directly. Not checked on screen.
  - **For the tuning pass:** the pacing sims' players are capped now too. Any long unattended stretch in a sim, or a real player's overnight absence, earns at most the cap.

- **The Home card's "Crawlers here" and "Berries (ripe)" rows removed** (request; Jeremy: "homes don't need the 'crawlers here' or 'berries ripe' lines"). They came from 7c (`Card.cs`). A Home, Shrine or Wild Home's card now shows only the rows any part has. View only, so there's no test. It builds but hasn't been checked on screen.
- **A Wattkeeper's charge shows on the part's card** (request; Jeremy: "parts boosted by a wattkeeper need a watt icon and timer, like the buffer flower"). While a part is charged (`PlantNode.Charge`, 4 minutes, `Card.cs`), its card's heading now has a small Watts and the time left, beside the buff's glow mark and seconds. The time reads "4m" down to a minute, then in seconds (`Card.Eta`, the game's countdown format). The buff shows its time in seconds only. View only, so there's no test. It builds but hasn't been checked on screen.
- **A charged Lichen kept its extra power forever** (bug, Lichen and Power; Jeremy, Dec 12: "lichen that's charged gains power and keeps it forever since the lichen doesn't have any drain or transfer. i think we need to give it a transfer. thoughts?", then "Overflow only").
  - **Cause:** a charge lets a part fill to 130% of its store (`Garden.PowerCap`). When the charge ends, other parts send the extra on through their transfer. A Lichen has no transfer (its 5d trait "sends no power on"), and with its 4 leaves no upkeep, so up to 45 power sat in it for good.
  - **Fix:** a part with no transfer now sends on only what it holds past its cap, at `Tuning.OverflowPerSecond` (15, a lab's transfer), to the least full neighbour that isn't full (`Garden.OverflowTo`, in the economy step's transfers). Its own store it keeps, so the Lichen still never relays power along a branch. Seedlings are left out: a seedling only takes power in. Turned down: a full transfer for the Lichen, clipping the excess, and Wattkeepers skipping it.
  - **Test:** `WildTests.ALichenSpillsOnlyWhatItHoldsPastItsCap`. `DESIGN.md`'s Lichen row is updated.
  - **A third food-gate test now fails:** `AStableGardenFeedsItsCrawlersThroughThreeDaysAway`. See For the tuning pass.

- **A charged part shows its usual max** (request; Jeremy, Dec 12: a charged part showed x / its charged max; picked "230 / 200" over "170 / 200 + 60" and "230 / (200 + 60)"). `NodeStats.Store` is now the part's max without the charge (`PowerCap ÷ Charged`), so a lab charged from 200 to 260 holding 230 reads 230 / 200, the 230 in the over-max yellow it already had. The garden card's Power total still counts charged caps. Test: `StatsTests.AChargedPartShowsItsUsualMax`. Not checked on screen.
- **Watts are the generator's yellow** (request; Jeremy, Dec 12: "make watts look more yellow, same as generator yellow"). The Watts fruit's colour is now 0xE5E570, the generator's and core's, instead of orange 0xF0A040 (`NodeSpecs.cs`). The charge mark on a card uses the same colour. Not checked on screen.
- **Dragged fruit go wrong when the garden changes size going Ambient** (bug, crawlers' carried fruit; Jeremy, Dec 12). Going Ambient eases the size, and each frame `Garden.Rescale` moves the whole garden (`Garden.Translate`) so its screen corner stays put. A fruit a crawler drags is drawn at its own position in the garden's space (`Body.FruitAt`), easing toward the crawler, so it was left where the garden had been and then swung back in. Dropped fruit fading out were left behind the same way. Now `Garden.Moved` sums every translation, and the Crawlers view moves dragged and dropped fruit by the change each frame (`GardenView.FollowCrawlers`). View only, so there's no test. It builds but hasn't been checked on screen.
- **A big "Catching up" panel** (request; Jeremy, Dec 13: "during catching up phase, big popup with text 'catching up'"). The small dim caption under the core's catch-up ring is now a panel there, at screen size: "Catching up" in 28 px SemiBold and the percent done under it (`GardenView.DrawCatchingUp`). Moved to the middle of the plant (Dec 14: "in the middle of the plant, not under the core"): centred on the plant's bounds; the ring stays on the core. Clicks still fall through while it shows. Not checked on screen.
- **The Hub point cap is 5** (balance; Jeremy, Dec 13: "raise hub point max to 5"). `Tuning.HubPointCap` 3 → 5; `DESIGN.md` updated. `CapTests.HubPointsStopAtTheCapAndThePoolStopsWithThem` fed in only enough genes for 3 points; it now catches 50,000.
- **A second Trellis at garden size 35** (request; Jeremy, Dec 13: "i need a second trellis sooner. some time before 50 nodes."). There was no second Trellis at all, only one at 15. `Tuning.TrellisSizes` is now [15, 35]: between the second Gravity Pot (25) and the first Gravity Well (40). Jeremy named no exact size, so 35 is my pick. The journal says "Garden size 35: Unlocked the second Trellis". `ShapingTests` and `DESIGN.md` are updated.
  - The Trellis is for visual organisation only and doesn't affect any test (Jeremy, Dec 13). `FoodGateTests.AStableGardenFeedsItsCrawlersThroughThreeDaysAway` passing in the run after it wasn't its doing: that test sits on its edge (see For the tuning pass), and its result varies between runs.
- **The Hub panel's bottom shook, and it takes at most 70% of the screen's height** (bug and request; Jeremy, Dec 13: "hub panel: reset levels button and toolbar bottom vibrate. set max height of panel to 70% of screen height.").
  - **Cause:** when the panel is as high as the screen allows, its height and place came out in fractions of a pixel (`HubPanel.Fit`, `FloatingWindow.Place`). Every so often the bottom edge and Reset levels jumped 1–2 px for a frame: in `--screenshot` runs at 6 ticks, one frame in six moved.
  - **Fix:** the scroll height is floored to whole pixels, and every floating window's position is too. Over 20 frames the edge and the button now hold still.
  - **70%:** `HubPanel.ScreenShare` = 0.7. Past it the sections scroll, with the header, pool and footer fixed. Checked in screenshots at 1920 × 1138.
- **A charged part drains no more than when full** (request; Jeremy, Dec 13: "when charged by wattkeeper, don't allow drain to scale above 100%"). Drain is full upkeep × fill, and a charge lets fill reach 130%. While charged, the fill it drains by is now capped at 1 (`Garden.UpkeepPerSecond`). An uncharged part past full still drains more, as before. Test: `StatsTests.AChargedPartDrainsNoMoreThanFull`.
- **Wattkeepers never charge a Pulsar** (bug; Jeremy, Dec 13: "don't allow pulsars to be buffed by wattkeepers. it breaks."). `PowerCommand.Chargeable` now leaves Pulsars out, so a Wattkeeper neither targets one nor charges one where it stands. Test: `WildTests.AWattkeeperNeverChargesAPulsar`. Why it breaks wasn't looked into; most likely the charge raises its burst threshold (`MakeCap` = `PowerCap` × `BurstFill`) past what it can fill.
- **The crawlers' glow in the Crawlers view is subtler** (request; Jeremy, Dec 13: "base glow in crawler view should be more subtle"). The yellow halo under each crawler is now 25% opaque, half its old 50% (`GardenView.HaloTint`); its size is unchanged. It builds but hasn't been checked on screen.
- **A Shaman's buff flashes the part white** (request; Jeremy, Dec 13: "shaman buff: make a white flash on the buffed prt, like when a buff mote arrives"). When a Shaman's Buff cast ends (`BuffCommand`, `Crawlers.cs`), the part's `Glow` is now set to full in white. It's the same glow an absorbed blob sets on arrival, which fades the same way. The Shaman tests pass. It builds but hasn't been checked on screen.
- **Blessed crawlers show it** (request; Jeremy, Dec 13: "blessed crawlers: need a subtle white pulse while blessed and shaman symbol next to name in crawler list").
  - **In the garden:** while `Crawler.Blessed` lasts, a soft white ring swells and fades round the crawler, about once a second, at most 22% opaque (`GardenView.DrawCrawlers`). It shows in every view, not just the Crawlers view.
  - **In the list:** a small white sparkle follows its type in the Crawlers window's row (`CrawlerList`). The game had no Shaman symbol, so this is the Shrine's Sparkle shape in Bless's white. Its slot is kept when not blessed, so the columns don't shift.
  - It builds but hasn't been checked on screen.
- **Tending crawlers spiral slowly** (request; Jeremy, Dec 13: "tending crawlers move too quickly on the node. make it move in a slow circle / spiral instead of a fast line"). While a grove's tend lasts, the crawler's loops (`TendCommand.Bob`) now go at `Tuning.CrawlerTendPace`, 0.15 of an idle loop's pace. That is about 1–4 s each on a grove, where they took a fraction of a second. Each is drawn as a spiral: out and back as before, turning once round the part at an even rate (`Phase.Spiral`, `GardenView.LoopAt`). Other loops are unchanged.
  - A crawler may stay up to one spiral past the tend's 7 s, since it checks at the end of each loop. Only the 2 known tests fail. It builds but hasn't been checked on screen.
## For the tuning pass

- **`FoodGateTests.AStableGardenFeedsItsCrawlersThroughThreeDaysAway` sits on its edge** (found with the Lichen overflow fix). In the stable garden (seed 1, three Homes in the far labs' places, 72 h caught up), the crawlers ate **39.7 Berries a crawler-hour** before the fix, right on the demand of 39.6 (`Demand()`: the drain × 3,600 ÷ a full Berry's 65 health points). The bound is 0.9–1.2 × demand, 35.6–47.5.
  - With the fix they ate **47.8**. The fix moves only a few power in that garden: about a dozen spills of 0–9 power each, from Lichens that incoming clumps had pushed just past full. With seedlings spilling too, as first built, it was **52.6**.
  - Spills that small can't raise eating directly. They send the garden's dice down another 72-hour path, and in this one the far Homes ripen their Berries less full, so a crawler eats more of them for the same health.
  - It reads as the same fragility already flagged: Homes at upkeep 10 in the worst spots ("the Home and grove requirements" conflict, `DESIGN.md`, Built in 7g). It's left failing beside the two known cases for the tuning pass, not tuned here.

## Design questions

- **The skill map's ramp after a first node of 5** (asked Dec 12). **Superseded: the main session's doubling ramp, on master** (5, 10, 20, 40, 80, 160, 320, 640, then the old curve with c 120; close to C below). Jeremy didn't choose among A, B and C. Kept for the tuning pass. Jeremy wants it to "ramp up faster for the first few" but didn't name a curve. Income: +1 wisdom a minute for each living crawler, ×1.2 with Wisdom+. Ponder and the Shrine add more, not counted here. In the tables below, minutes are the time to save for that node at 3 crawlers without Wisdom+. At 1 crawler, multiply by 3; with Wisdom+, divide by 1.2.

  | Node | Old curve at c 5 (`30dd7b2`, reverted) | A: 5 × n² | B: 5 × 1.025^(n−1) × n^1.6 | C: doubles to node 6, then the old tail |
  | --- | --- | --- | --- | --- |
  | 1 | 5 (2 min) | 5 (2 min) | 5 (2 min) | 5 (2 min) |
  | 2 | 9 (3) | 20 (7) | 16 (5) | 10 (3) |
  | 3 | 12 (4) | 45 (15) | 30 (10) | 20 (7) |
  | 4 | 16 (5) | 80 (27) | 49 (16) | 40 (13) |
  | 5 | 19 (6) | 125 (42) | 72 (24) | 80 (27) |
  | 6 | 22 (7) | 180 (60) | 99 (33) | 160 (53) |
  | 7 | 26 (9) | 245 (82) | 130 (43) | 280 (93) |
  | 8 | 29 (10) | 320 (107) | 166 (55) | 392 (131) |
  | 9 | 33 (11) | 405 (135) | 205 (68) | 501 (167) |
  | 10 | 37 (12) | 500 (167) | 249 (83) | 610 (203) |
  | 20 | 80 (27) | 2,000 (11 h) | 965 (5.4 h) | 1,819 (10 h) |
  | 30 | 140 (47) | 4,500 (25 h) | 2,362 (13 h) | 3,451 (19 h) |
  | 41 | 234 (78) | 8,405 (47 h) | 5,110 (28 h) | 5,995 (33 h) |
  | **Whole map** | 4,000: 0.9 days at 3 crawlers | 119,000: 28 days at 3, 14 at 6 | 65,000: 15 days at 3, 7.5 at 6 | 94,000: 22 days at 3, 11 at 6 |

  - **A** climbs fastest early, and its whole map costs more than the old draft did (96,000 at c 120).
  - **B** keeps today's formula and raises only the power, from 0.77 to 1.6. It ramps faster but ends cheapest.
  - **C** doubles for the first six nodes (5, 10, 20, 40, 80, 160). After that it follows the old draft's shape, scaled to join at node 6 (160 × 1.025^(n−6) × (n−5)^0.77), so the whole map lands near the old draft's 11 days at 6 crawlers.
  - All three were drafts. None was built.

## Parked

- **Where a charged Lichen settles** (Jeremy, Dec 12: "charged lichen should settle at the charge amount, not max amount", then "nevermind"). Today a full Lichen (store 150) takes a Watts's 100 power to 250, spills down to the charged cap of 195 while charged, then down to 150 once the charge ends.
- **For after the playtest** (Jeremy, Dec 13: "notes for after playtest: make skill map more pretty, swap dance and tend"):
  - Make the skill map prettier.
  - Swap Dance and Tend (presumably their places on the skill map).
  - Consider skill points that cost more each time, like Hub points, in place of skills priced in wisdom (Jeremy, Dec 13: "consider skill points with cost increase like hub instead of skill cost in wisdom"). That is, wisdom would fill a pool toward the next point, as genes do at the Hub (`Garden.CatchAtHub`, `NextPointCost`), and each skill would cost points.
- **Shaman and Elite silhouettes** (request; Jeremy, Dec 13: "shaman and elite should have a different silhouette; shaman = bishop, elite = rook?"). Today every crawler is the same round body (`GardenView.AddBody`); only an Elite's is drawn differently, 1 px larger. The idea is chess-piece outlines: a Shaman shaped like a bishop (pointed, mitre-like top) and an Elite like a rook (flat, notched top). Tentative (his question mark), not built.
- **Shaman and Elite names stand out in the crawler list** (request; Jeremy, Dec 13: "shaman and elite names in the crawler list should stand out (different color?)"). In the Crawlers window's list (`CrawlersWindow.cs`), a Shaman's or Elite's name would be drawn in its own colour, so the special crawlers are easy to find. Tentative, not built.
- **A pulse on the crawler tapped in the list** (clarity point, Crawlers window; Jeremy, Dec 13: "hard to find crawler's from the list. make a pulse when you tap on entry in the crawler list"). Tapping a crawler's row in the Crawlers window (`CrawlersWindow.cs`) would send a pulse out from that crawler in the garden, so you can see where it is. Not built.

namespace SpaceGarden.Core;

// The numbers that shape the feel, across the garden (each kind's own are in NodeSpecs). Physics values are per 60 Hz tick, as in the TS game's
// Config.PHYSICS (same values, so the motion matches); growth values are in real seconds.
public static class Tuning
{
    public const int TicksPerSecond = 60;

    // From Config.PHYSICS.
    public const float Elasticity = 0.004f;
    public const float Damp = 0.98f;
    public const float MinVelocity = 0.0001f;
    public const float SpinSpeed = 0.005f;

    // New for the widget: a gentle pull towards the light (upright layout only), a ground the plant can't sink
    // through, and wind that sways the plant more the higher a node sits.
    public const float Upward = 0.004f;
    public const float UpwardFruit = 0.0012f;
    public const float GroundBounce = 0.1f;
    public const float WindStrength = 0.0025f;
    public const float WindHeight = 220; // px above the core at which the sway reaches full strength

    // Holding a part, from Config.PHYSICS (PULL_FRICTION, TARGET_RATIO, TARGET_MIN): it's pulled towards the
    // pointer, harder the lighter it is, and the links, soft springs with no length limit, stretch and drag the rest
    // of the plant after it.
    public const float PullFriction = 0.9f;
    public const float PullRatio = 0.008f;
    public const float PullMinDistanceSquared = 100;

    // The grid that speeds up the parts' push on each other (see Garden.Repel): the cell size, and the force from
    // which a part pushes every other part exactly (only the core's, 30).
    public const float RepelCell = 120;
    public const int FarPushEvery = 4; // ticks between working out each part's push from distant cells
    public const float FarReachForce = 10;

    // From Config.PHYSICS.EDGE_BOUNCE: how hard the screen edges push parts back.
    public const float EdgeBounce = 0.1f;

    // Motes (travelling blobs: genes, and growth): seconds per link (Jeremy, Nov 3: 25% slower, was 0.3).
    public const float MoteLinkSeconds = 0.4f;
    public const float GlowFadePerSecond = 1.5f;

    // Power shows as link flashes, as in the original game: each transfer lights its link, and the flash fades in
    // about 0.3 s (its 300 ms tween). A transfer's flash shows at a random moment within its economy step, so links
    // don't all flash in step (the original's ±10% timing). Placeholder: a flash is FlashPeak times as bright as the
    // part the power reached is full (1: a full part's flash is as bright as the original's).
    public const float LinkFlashFadePerSecond = 3.3f;
    public const float FlashPeak = 0.9f; // (Jeremy, Nov 3: brighter, was 0.6)

    // Whether a part sends its transfer rate times its fill (Jeremy, Nov 3) or its whole rate whatever its fill (the
    // rule before). Not const: the recovery experiment (RecoveryTests) runs both.
    public static bool TransferFollowsFill = true;

    // A part's brightness and size follow its fill, as in the original (PlantNodeView): the shown fill moves a share
    // of the way to the real one each tick (INTENSITY_V_INC / _DEC). Its level (PlantNode.Level) runs from
    // FillLookFloor empty to 1 full along the shown fill to the power FillLookCurve: flat near empty, so a low part
    // doesn't jump about, and steep near full, where a tended garden spends its time (about 70-105% full: the
    // stores are big against the clumps, so a clump moves a fill only a few points). The original's was the fill
    // itself (a curve of 1), which left a part at 75% and one at 95% looking much alike. Past full it rises at
    // OverFillLook a fill (the original's a tenth), up to FillLookMax, so an overfull stem still swells as clumps
    // arrive. Its size is its radius times its level.
    public const float FillLookRise = 0.1f;
    public const float FillLookFall = 0.05f;
    public const float FillLookFloor = 0.2f;
    public const float FillLookCurve = 2;
    public const float OverFillLook = 0.5f;
    public const float FillLookMax = 1.5f;

    // Growth is in real seconds at speed 1 (the prototype's default; its menu has faster speeds for testing). A free
    // Sprout() (the first stem, stress tests) grows fruit FruitChance of the time.
    public const double FruitChance = 2.0 / 3; // about two thirds of a grown plant is fruit (65% at 500 parts)
    public static int MaxNodes = 500; // not const: the --parts dev option raises it for stress tests

    // Placeholder. How long the last prune can be undone, in real seconds (counted in physics ticks, so the same at
    // any growth speed). Growth blobs start nothing new meanwhile, so the room the prune freed is still there.
    public const double UndoPruneSeconds = 30;
    // Whether the player can undo a prune at all (its pill and Ctrl+Z). Off (Jeremy, Nov 3: not needed); the rules keep
    // the window, so turning it back on is this switch.
    public const bool UndoPruneOn = false;

    // A pruned branch's parts drift loose for this long (real seconds, in physics ticks), fading out from the cut.
    // Each part fades a little quicker or slower than the next, at most this share of the time quicker.
    public const float CutFadeSeconds = 5f, CutFadeJitter = 0.25f;

    // Time away is caught up to at most this much real time (Jeremy, Dec 10, after the beta: 12 h, was 72 h; a long
    // catch-up froze a tester's window for seconds at a time).
    public const double CatchUpCapSeconds = 12 * 3600;
    // A catch-up runs at most this much real time a physics tick (half a 60 Hz tick), so the garden still draws its
    // ring and answers while it catches up.
    public const double CatchUpBudgetSeconds = 0.008;
    public const int SettleTicks = 900;

    // ==== ECONOMY ==== \\
    // Power is the original game's (its Config NodeBase and Nodes, and PlantNodePower), its per-tick numbers times 60
    // to make them per second (DESIGN.md, Economy): it fills and drains in seconds, a lively light show, and doesn't
    // set the garden's pace (the upgrades bought with genes do). The economy runs in fixed steps of EconomyStepSeconds of growth
    // time, so a live session, a catch-up and a test all take the same steps whatever chunks the time arrives in. A
    // step is one power transfer: the original's powerDelay, 20 ticks give or take 10% (18.75 here, exact in binary,
    // so the steps don't drift with the chunks).
    public const double EconomyStepSeconds = 0.375;

    // Each kind's power (store, rate, weight, transfer rate) is in its NodeSpec (NodeSpecs.All), as the original's Nodes
    // config. Making and upkeep both follow the part's fill: a source makes its rate times its fill (none past full),
    // a drain costs its rate times its fill, so nothing ever quite empties. A new part starts empty. A fruit's effect on
    // its part (FlowerPowerFactor, FlowerBonus) is in the fruit's NodeSpec.

    // Power transfer (the original's attemptTransferPower, its POWER_THRESHOLD gone): each step, a part sends its clump of
    // power to the neighbour emptiest by fill over weight among those it may feed (Jeremy, Nov 4): one less full than
    // 1 - (1 - its own fill) * its PowerWeight / the neighbour's (see Garden.Feeds). Between equal weights that's any
    // neighbour less full than itself; a heavy part holds on to its power as it runs low, and a heavy neighbour draws
    // power even when a little fuller. It replaced a floor (no sending below a quarter full) and, briefly, a guard on the
    // power makers (none below 60%): a Bloomling drained the garden, the makers with it, and as they make power by their
    // fill the garden spiralled down; the generators' weight (1.3) now does the guarding.

    // Fruit holds power too (the original's powerFruits, FRUIT_THRESHOLD): a part at least FeedFruitFill full feeds its
    // emptiest fruit (at its PowerToFruitPerSecond), so new fruit fill and brighten as they grow in.
    public const float FeedFruitFill = 0.6f;

    // Capacity at the start (DESIGN.md, Upgrade tracks). Buying upgrades and the garden's size raise Garden.Capacity.
    public const int StartStemCap = 4;
    public const int StartGeneratorCap = 1;
    public const int StartCoreLinks = 1;
    public const int StartPotCap = 1;
    public const int StartBloomlings = 0;
    public const int StartWildFlowers = 0;

    // ==== SHAPING ==== \\
    // Placeholders, per 60 Hz tick (DESIGN.md, Shaping the garden). A potted part moves PotFollow of the way to its pot
    // each tick, and each main part linked to it (its parent, and what grows straight out of it) is pushed PotPush,
    // over its mass, the way the pot faces (about five times the wind's strength on a stem). A Gravity Well pulls
    // every part, core and fruit too, WellPull towards it, alike whatever its weight (like gravity), easing off within
    // WellEase of its centre: a free plant drifts to the well at about 3 units a second. A part on a trellis slides
    // along it, its sliding damped by TrellisSlide each tick.
    public const float PotFollow = 0.12f;
    public const float PotPush = 0.012f;
    public const float WellPull = 0.001f;
    public const float WellEase = 40;
    public const float TrellisSlide = 0.9f;

    // ==== BLOBS ==== \\
    // Flowers make blobs at their kind's rate (NodeSpec.BlobsPerHour: a grove one every 3 s, a lab one every 5 s) when
    // full of power, in proportion to their fill when lower (each of their fruit adding its FlowerBonus).
    // Both kinds wander the stems at random, never turning straight back unless at a dead end, and fade after
    // BlobMaxHops links (the original's 30) if nothing absorbed them.
    public const int BlobMaxHops = 30;
    public const int MaxMotes = 60; // blobs in flight at once; past it a blob still does its work, unseen
    // Build mode's blob-path view counts the links blobs take over the last TrafficSeconds of growth (Jeremy, Nov 3: each
    // step expires after it; was a half-life of 2 minutes).
    public const double TrafficSeconds = 10;

    // Growth blobs, from groves, each carry BlobGrowth. A part with nothing forming absorbs one AbsorbChance of the
    // time (the original's 30%), a part with something forming always does. A fresh one starts a bud BudChance of the
    // time where a branch could grow, else a fruit; the fruit completes at FruitGrowth, the bud at BudGrowth.
    public const float BlobGrowth = 0.1f;
    public const float AbsorbChance = 0.3f;
    public const float BudChance = 0.5f;
    public const float FruitGrowth = 1;
    public const float BudGrowth = 3;
    // Every bud, passive or the player's, also grows on its own (fruit never does): a whole bud in BudSelfGrowSeconds
    // while its part is full, in proportion to the part's fill when lower. A draft (Jeremy, step 3e): fast enough that
    // a new player's first grove emerges within the opening minutes, slow enough that a grove-fed bud is plainly
    // faster (at full fill a blob's BlobGrowth is 4 s of growing alone, and a grove makes one every 3 s).
    public const float BudSelfGrowSeconds = 120;
    // While the garden has no grove (a new garden, or one that pruned its last), a grove bud grows this many times as
    // fast, so a new player's first grove is out in about half a minute instead of two (Jeremy, balance pass).
    public const float FirstGroveSpeed = 4;
    // While the opening's tutorial runs, until its lab is out, buds and fruit grow this many times as fast, on their own
    // and from growth blobs alike (Jeremy, Nov 3).
    public const float TutorialGrowthSpeed = 2;
    // Placeholders. A completed bud starts this far out (a share of its link's length) and pops out at this speed.
    public const float EmergeStart = 0.3f;
    public const float EmergeSpeed = 1.2f;

    // Gene blobs, from labs, each carry BlobGenes (a whole gene, so they can be counted); only the core absorbs them.
    // Labs are the only source: the first upgrade waits for the first lab's genes to find the core.
    public const float BlobGenes = 1;

    // ==== WILD FLOWERS ==== \\
    // DESIGN.md, Wild flowers. Every kind's numbers are Jeremy's table of Nov 3 (its store, power made or upkeep, power
    // weight, transfer, links and fruit are in WildFlowers.cs; the quirks' numbers are here). The chance a new bud grows
    // wild while a wild flower slot is free, by how it started: a passive bud's and a planted one's (Jeremy, Nov 3:
    // raised to a quarter, and no longer per free slot; were 5% and 4% a slot).
    public const float PassiveWildChance = 0.25f;
    public const float PlantedWildChance = 0.25f;

    // Amplifier: a gene or growth blob passing it has its value doubled AmplifyChance of the time, once a blob at most.
    public const float AmplifyChance = 0.25f; // (Jeremy, Nov 4: was 0.5; on a core link it added a quarter to the whole garden)
    // Pulsar: makes power up to PulsarBurstFill of its store, sending nothing, then sends PulsarBurst of its store at
    // once (Jeremy, Nov 3: half its store, at 150%).
    public const float PulsarBurst = 0.5f, PulsarBurstFill = 1.5f;
    // Ember: the power it can hold falls in a straight line from its store to nothing over EmberLifeSeconds, so it dims
    // and makes less as it goes, then burns out (Jeremy, Nov 3: a day, was 3).
    public const float EmberLifeSeconds = 86400;
    // Tendril: its link TendrilLink times as long, as springy as any (Jeremy, Nov 3; was 0.3 as springy); it sends power TendrilSplits times a
    // step, a share each (Jeremy, Nov 3: "transfer delay / 2", a steadier flow).
    public const float TendrilLink = 2.5f;
    public const int TendrilSplits = 2;
    // Glow: glow, a white fruit, sends GlowBlobs buff blobs an hour (one a minute).
    // Buffer: BufferBlobs an hour (one every 4 s; Jeremy, Nov 4: was 5 s, and its reach 5 links); each wanders BufferReach links (BufferAmplifiedReach more once it
    // passes an Amplifier), and every part it passes that uses a buff makes BuffBonus more (power and blobs) for the
    // next BuffSeconds (Jeremy, Nov 3: 150% of its output, +50%, for 30 s; was a minute). A second buff only starts the
    // time again.
    public const float BufferBlobs = 900, GlowBlobs = 60, BuffBonus = 0.5f, BuffSeconds = 30;
    // A buff blob is used up by the first part on its way that uses a buff and has none, or less than this many seconds
    // of one left; the rest pass it on (Jeremy, Nov 4: it was spent on every part it passed, and never used up).
    public const float BuffRefreshSeconds = 5;
    public const int BufferReach = 6, BufferAmplifiedReach = 3;
    // Comet Bloom (Jeremy, Nov 3): active for CometActiveSeconds, then dormant, fading for CometFadeSeconds, then it
    // withers. While any is active, every gene and growth blob is worth CometBlobValue times as much, and buffs last
    // CometBuffTime times as long.
    public const float CometActiveSeconds = 600, CometFadeSeconds = 6 * 3600, CometBlobValue = 2, CometBuffTime = 2;
    // Moonflower: each makes buds within MoonflowerReach links MoonflowerBoost more likely to grow wild (twice as likely,
    // with one), and wild flowers within that reach make MoonlitBonus more (power and blobs, a Buffer's buff motes too; not stacking).
    public const int MoonflowerReach = 5;
    public const float MoonflowerBoost = 1, MoonlitBonus = 0.25f;
    // (The Nebula Bloom is retired, Nov 3: it no longer grows. One in an older garden keeps its effect: power reaching a
    // Bloomling within NebulaReach links counts NebulaFill times.)
    public const int NebulaReach = 5;
    public const float NebulaFill = 2;
    // A passive bud that grows wild picks among its base's own kinds PassiveBaseShare of the time and among the
    // passive-only kinds the rest (alike within each), when there are both. Picked evenly (5d's first build), a grove
    // bud became a passive-only kind two times in three.
    public const double PassiveBaseShare = 2.0 / 3;
    // The Orchard (the Lumber Grove until Dec 10, the 7g design): OrchardBerries Berries (was 5), and a growth blob
    // every OrchardBlobSeconds (was 3.5), to keep its total with every fruit ripe.
    public const int OrchardBerries = 2;
    public const float OrchardBlobSeconds = 2.8f;

    // ==== THE HOME AND ITS WILDFLOWERS (7g) ==== \\
    // DESIGN.md, Crawlers > Decided in the 7g design (Jeremy, Dec 10; placeholders for the sim tuning pass). The Home's
    // upkeep is HomeUpkeep a second (the 7a draft's 4 bought nothing worth having on its path); each level of its Hub
    // path takes HomeUpkeepCut of that off, and each level of the Shrine's or the Wild Home's path HomeFamilyCut more (on
    // basic Homes only): 10 × (1 − 0.4 − 0.15) = 4.5 at most. Its path's milestones add a Berry each (3, 4, 5).
    public const float HomeUpkeep = 10, HomeUpkeepCut = 0.08f, HomeFamilyCut = 0.025f;
    // The Shrine: a crawler within ShrineReach links of one earns ShrineBonus more wisdom (all of it, Ponder's too; the
    // best Shrine in range, not stacking); its path adds HubShrineBonus a level, and at level 3 a link of reach
    // (HubShrineReach). It bears ShrineBerries Berries; upkeep ShrineUpkeep.
    public const int ShrineReach = 3, HubShrineReach = 4, ShrineBerries = 1;
    public const float ShrineBonus = 0.5f, HubShrineBonus = 0.1f, ShrineUpkeep = 8;
    // The Wild Home (a working name): WildHomeBerries Berries, upkeep WildHomeUpkeep at every level (Jeremy: it doesn't
    // rise); its path adds a Berry a level, and one more at level 3 (5, 6, 7, 9).
    public const int WildHomeBerries = 5;
    public const float WildHomeUpkeep = 16;

    // ==== BLOOMLINGS ==== \\
    // Placeholders (DESIGN.md, Bloomlings and evolutions). A Bloomling's fill is its power (its own numbers are in its
    // NodeSpec: its store, the choice's 200, no upkeep, a heavy power weight, and no transfer, so it only takes power
    // in). Full, it offers ChoiceCount evolutions; choosing one raises its store to its target, FirstBloom times
    // BloomGrowth for each evolution chosen before; full again, it blooms. Repeats are offered only once the garden has
    // RepeatsAfter evolutions.
    public const double FirstBloom = 10_000, BloomGrowth = 3; // Jeremy, Nov 1 (were 1,000 and 5: blooms took minutes)
    public const int ChoiceCount = 3, RepeatsAfter = 5;

    // ==== THE HUB ==== \\
    // Placeholders (DESIGN.md, The Hub; Jeremy's step 5 addendum). Gene blobs it catches fill its pool, which turns into
    // hub points: the first at HubFirstPoint genes, each after HubPointGrowth times the last and HubPointStep more
    // (HubPointCost: 3,000, 5,000, 7,000 ...). Not const: the pacing run tries others
    // (HUB_FIRST, HUB_STEP, HUB_GROWTH). The paths, their costs and effects are data in Hubs.Paths. The Hub's upkeep is HubUpkeep a second,
    // plus HubUpkeepPerLevel for every level bought (HubUpkeepCut of that once its own path reaches level 3). The
    // milestones read where they act: the stem's (HubStemCap more stems), the Amplifier's (a doubling blob tripled
    // HubTripleChance of the time), the Buffer's (buffs last HubBuffSeconds longer), the Moonflower's (its
    // reach HubMoonflowerReach links) and the Nebula Bloom's (power to its Bloomlings counts HubNebulaFill times).
    // (Jeremy, Nov 9, after playtest 2: the Lth point 3,000 * 1.025^(L-1) * L^0.77, rounded to the nearest thousand
    // (3,000, 5,000, 7,000, 9,000, 11,000 ... point 10 22,000, 20 48,000, 34 102,000, 46 174,000, 92 923,000; the first
    // 34 1.5 million, about 1.9 times Nov 4's, all 92 24.8 million), so the paths that fit a build last. Was Nov 4's
    // 3,000 * 1.033^(L-1) * L^0.5 (point 20 25,000, 46 88,000), and before that 3,000, then 400 more each.)
    public static double HubFirstPoint = 3_000, HubPointStep = 0, HubPointGrowth = 1.025;

    // The genes the point after this many earned takes.
    // (HubPointPower: the point's number, from 1, to this power, multiplies it too: 0 leaves it out. HubPointRound:
    // each cost rounded to the nearest so many genes, never below one.)
    public static double HubPointPower = 0.77, HubPointRound = 1_000;
    // The most Hub points held to spend (Jeremy, playtest 3, Dec 12). Not const: tests may lift it.
    public static int HubPointCap = 4; // (Jeremy, playtest 3, Dec 15; 5 on Dec 13, first 3, Dec 12)

    public static double HubPointCost(int earned)
    {
        double cost = HubFirstPoint * Math.Pow(HubPointGrowth, earned) * Math.Pow(earned + 1, HubPointPower) + HubPointStep * earned;
        return Math.Max(HubPointRound, Math.Round(cost / HubPointRound) * HubPointRound);
    }
    public const float HubUpkeep = 3, HubUpkeepPerLevel = 2, HubUpkeepCut = 0.8f; // (Jeremy, Nov 8: 2 a level, was 0.5)
    // How fast the Hub sends power on, a second (a stem 30; Jeremy, Nov 3: was 15).
    public const float HubTransfer = 20;
    public const int HubStemCap = 2, HubMoonflowerReach = 6; // (Nov 3: 6, was 8)
    // The Buffer's milestone (Nov 3): buffs last this many seconds longer.
    public const float HubBuffSeconds = 10;
    // The lab's milestones (Jeremy, Nov 3): a gene blob, from any flower, that fades without finding the core or the
    // Hub still gives this share of its genes to the core, at level 3 and level 5.
    public const float HubFadedGenes3 = 0.25f, HubFadedGenes5 = 0.5f;
    // The stem's level 3 milestone (Nov 3): a stem's max power this much more.
    public const float HubStemStore = 150;
    // The level 3 milestones of the Wild Lab (max power more), the Lichen (with all 4 leaves, power made a second and its
    // transfer) and the Seed Pod (buds its blobs start this many times as likely to grow wild) (Nov 3).
    public const float HubWildLabStore = 100, HubLichenGen = 3, HubSeedPodWild = 2;
    // What resetting the Hub's levels costs, in points (Jeremy, Nov 3: "reduce total levels by 1"; a level is 1-3).
    public const int HubRespecCost = 1;
    public const float HubTripleChance = 0.2f, HubNebulaFill = 3;

    // ==== RESEARCH ==== \\
    // The three upgrade tracks (DESIGN.md, Upgrade tracks): genes from the balance buy each track's next upgrade, in
    // order. Placeholders for playtesting (Jeremy's balance pass, Nov 1: dearer overall than 5b's, the early steps
    // most; all three again, Nov 3-4: dearer from the middle, to meet the rebalanced wild flowers and evolutions).
    // Stems 7-16 and the core track from its 4th step, Nov 9 (after playtest 2: day 1 had 23 upgrades in 18 hours):
    // dearer, the ramp starting after the opening (the first six stems, and the core's first three, which bring in a
    // wild flower, a core link and a Bloomling one by one, stay as they were); stems one more at the end to keep 43.
    // Generators, Nov 8 (after playtest 2: cheap in a power-surplus build and a power-short one alike): from the
    // third, easing up to twice the stem a garden buys beside it (3 stems a generator) by the sixth, so a generator
    // is saved up for (Jeremy's first ten). Nov 9, with stems 7-16 dearer: each the same times the stem beside it
    // as before (17,000 for the third against stem 9's 10,000), so the ratio holds.
    // Stems and generators each raise their cap by 1 (to 47 stems and 44 generators); the core's track is its own
    // list, the Hub ninth. Past these each track ends, as long-term pacing isn't designed yet.
    public static readonly double[] StemCosts =
    [
        100, 150, 250, 450, 750, 1_150, 6_000, 8_000, 10_000, 12_000, 14_000, 16_500, 19_000, 22_000, 25_000, 28_000,
        31_200, 38_200, 46_250, 55_400, 65_750, 77_350, 90_300, 104_650, 120_450, 137_800, 156_750, 177_400, 199_800,
        224_000, 250_100, 278_150, 308_250, 340_450, 374_800, 411_400, 450_300, 491_600, 535_350, 581_600, 630_450,
        681_950, 735_000,
    ];

    public static readonly double[] GeneratorCosts =
    [
        1_000, 2_000, 17_000, 31_000, 50_000, 76_000, 131_000, 209_000, 313_000, 448_000, 616_000, 823_000, 1_070_000,
        1_471_000, 1_623_000, 1_753_000, 1_896_000, 2_051_000, 2_217_000, 2_387_000, 2_558_000, 2_732_000, 2_908_000,
        3_086_000, 3_268_000, 3_451_000, 3_637_000, 3_824_000, 4_014_000, 4_208_000, 4_402_000, 4_600_000, 4_799_000,
        5_002_000, 5_207_000, 5_414_000, 5_624_000, 5_835_000, 6_049_000, 6_266_000, 6_485_000, 6_706_000, 6_929_000,
    ];

    public static readonly (UpgradeKind Kind, double Cost)[] CoreCosts =
    [
        (UpgradeKind.WildFlower, 1_500),
        (UpgradeKind.CoreLink, 2_500),
        (UpgradeKind.Bloomling, 3_500),
        (UpgradeKind.WildFlower, 8_000),
        (UpgradeKind.Bloomling, 14_000),
        (UpgradeKind.WildFlower, 22_000),
        (UpgradeKind.Bloomling, 34_000),
        (UpgradeKind.WildFlower, 48_000),
        (UpgradeKind.Hub, 56_000),
        (UpgradeKind.Bloomling, 138_000),
        (UpgradeKind.WildFlower, 250_000),
        // The Home Node (step 7a, DESIGN.md Crawlers > Unlock): a placeholder cost, right after the 250,000 wildflower slot.
        // Its exact step waits for the Hub's repacing; if it moves once saves have it, Garden.FromSave's migration must know its old place.
        (UpgradeKind.Home, 300_000),
        // After the Home Node (Jeremy, Dec 16, playtest 4 prep): the next step 131,000 more (431,000; was 682,000), then
        // each 10,000 wider than the last as before (+141,000, +151,000 …), so every later step is 251,000 cheaper.
        (UpgradeKind.Bloomling, 431_000),
        (UpgradeKind.WildFlower, 572_000),
        (UpgradeKind.Bloomling, 723_000),
        (UpgradeKind.WildFlower, 884_000),
        (UpgradeKind.Bloomling, 1_055_000),
        (UpgradeKind.WildFlower, 1_236_000),
        (UpgradeKind.Bloomling, 1_427_000),
        (UpgradeKind.WildFlower, 1_628_000),
        (UpgradeKind.Bloomling, 1_839_000),
        (UpgradeKind.WildFlower, 2_060_000),
        (UpgradeKind.Bloomling, 2_291_000),
        (UpgradeKind.WildFlower, 2_532_000),
        (UpgradeKind.Bloomling, 2_783_000),
        (UpgradeKind.WildFlower, 3_044_000),
        (UpgradeKind.Bloomling, 3_315_000),
        (UpgradeKind.WildFlower, 3_596_000),
        (UpgradeKind.Bloomling, 3_887_000),
        (UpgradeKind.WildFlower, 4_188_000),
        (UpgradeKind.Bloomling, 4_499_000),
        (UpgradeKind.WildFlower, 4_820_000),
        (UpgradeKind.Bloomling, 5_151_000),
        (UpgradeKind.WildFlower, 5_492_000),
        (UpgradeKind.Bloomling, 5_843_000),
        (UpgradeKind.WildFlower, 6_204_000),
        (UpgradeKind.Bloomling, 6_575_000),
        (UpgradeKind.WildFlower, 6_956_000),
        (UpgradeKind.Bloomling, 7_347_000),
        (UpgradeKind.WildFlower, 7_748_000),
        (UpgradeKind.Bloomling, 8_159_000),
        (UpgradeKind.WildFlower, 8_580_000),
        (UpgradeKind.Bloomling, 9_011_000),
        (UpgradeKind.WildFlower, 9_452_000),
    ];

    // Where the Home Node stands on the core track (its index in CoreCosts): bought once CoreBought passes it. (After
    // CoreCosts: static fields are set in order.)
    public static readonly int HomeStep = Array.FindIndex(CoreCosts, c => c.Kind == UpgradeKind.Home);

    // Shaping tools come from the garden's size, the most main nodes it has had (DESIGN.md, Upgrade tracks): a Gravity
    // Pot from the start and another at each of PotSizes, then every PotEvery past the last; a Trellis at each of TrellisSizes
    // and a Gravity Well at each of WellSizes (the second and third for later: Jeremy, Nov 3).
    public static readonly int[] PotSizes = [25, 60, 100];
    public const int PotEvery = 50;
    public static readonly int[] TrellisSizes = [15, 35]; // (the second: Jeremy, playtest 3, Dec 13, "some time before 50 nodes")
    public static int TrellisSize => TrellisSizes[0];
    public static readonly int[] WellSizes = [40, 100, 150];
    // A Sway Controller at SwaySize (Jeremy, Nov 3), whose dial's right end sways the plant SwayMax times as much.
    public const int SwaySize = 60;
    public const float SwayMax = 3;

    // The sway controllers a garden of this size may place.
    public static int SwaysAtSize(int size) => size >= SwaySize ? 1 : 0;

    // The shaping tools a garden of this size may place.
    public static (int Pots, int Trellises, int Wells) ToolsAtSize(int size)
    {
        int pots = StartPotCap + PotSizes.Count(s => size >= s);
        if (size >= PotSizes[^1]) pots += (size - PotSizes[^1]) / PotEvery;
        return (pots, TrellisSizes.Count(s => size >= s), WellSizes.Count(s => size >= s));
    }

    // The size at which a garden of this size gains its next one of a tool (null: never another).
    public static int? NextToolSize(ShapingKind kind, int size) => kind switch
    {
        ShapingKind.Trellis => TrellisSizes.Where(s => s > size).Select(s => (int?)s).FirstOrDefault(),
        ShapingKind.Well => WellSizes.Where(s => s > size).Select(s => (int?)s).FirstOrDefault(),
        ShapingKind.Sway => size < SwaySize ? SwaySize : null,
        _ => size < PotSizes[^1] ? PotSizes.First(s => s > size)
            : PotSizes[^1] + ((size - PotSizes[^1]) / PotEvery + 1) * PotEvery,
    };

    // ==== CRAWLERS (step 7b) ==== \\
    // The old game's crawler numbers (data/CrawlerData.ts, at 60 ticks a second) made per second (DESIGN.md, Crawlers >
    // What is ported unchanged). A crawler walks CrawlerSpeed links a second (the old 0.01 a tick), a wander at half
    // that. It eats below CrawlerEatBelow health, gaining a Berry's power × CrawlerEatRatio (a full Berry: +0.65), so it
    // peaks about 1.15. Eat below, and breed past, are shares of its full health (Sturdy raises it; DESIGN.md, Built in
    // 7d (the skill effects)): Breed learned, past 1.6 of it, 1.25 with Breed II (Jeremy, Dec 10; was 1.25).
    public const double CrawlerSpeed = 0.01 * TicksPerSecond;
    public const double CrawlerWanderPace = 0.5, CrawlerIdlePace = 0.5;
    public const double CrawlerEatRatio = 0.0065;
    public const double CrawlerEatBelow = 0.5;
    public const double CrawlerBreedAbove = 1.6, SkillBreed2Above = 1.25;
    // The lifespan clock: health lost a second, a full crawler emptying in CrawlerLifeSeconds (the old 0.0002 a tick was
    // 0.012 a second, 83 s). Tuned so one grove feeds one crawler with a margin (Jeremy, Dec 4): a grove grows 43 to 92
    // Berries an hour for a Home a few links away (63 on average), and a crawler living 3 minutes eats about 31 an hour
    // (+0.65 each), so about 1.4x to 3x over (FoodGateTests.OneGroveFoodGate; DESIGN.md, Crawlers > Built in 7b). Jeremy
    // chose 3 minutes over 4, then 140 s (Dec 4): about 40 an hour, so 2 of the 7 well-powered groves no longer keep
    // their one crawler alive for a day (the sweep at 140 s). Only the drain moved: the eating line, EatRatio and breeding keep the old values. (A colony
    // can run another clock: Colony.DrainPerSecond, for the sim.)
    public const double CrawlerLifeSeconds = 140;
    public const double CrawlerDrainPerSecond = 1 / CrawlerLifeSeconds;
    public const double OldCrawlerDrainPerSecond = 0.0002 * TicksPerSecond;
    // A fruit is ripe (harvestable) once more than this full (the old FRUIT_THRESHOLD); grabbing it takes
    // CrawlerGrabSeconds (the old 1 s timeout), eating it CrawlerEatSeconds (the old 500 ms tween).
    public const double CrawlerRipeFill = 0.6;
    public const double CrawlerGrabSeconds = 1, CrawlerEatSeconds = 0.5;
    // An idle loop goes out and back at speed × pace × CrawlerLoopScale ÷ the part's radius a second (the old
    // updateIdle's 50).
    public const double CrawlerLoopScale = 50;
    // Choosing a command (Jeremy, Dec 5; replaced the old lowest-score-wins): each command has a weight, and the next is
    // rolled in proportion (chance = weight ÷ the total; 0 is never). Wander and Idle, with Research, are the baseline;
    // a loved command's weight is CrawlerLoveFactor times as much. Hunger isn't weighed: below CrawlerEatBelow a crawler
    // always eats.
    public const double CrawlerWanderWeight = 10, CrawlerIdleWeight = 10, CrawlerLoveFactor = 3; // (×3 since Dec 5; was ×2)
    // The carrying jobs (step 7d; the old commandConfig): Research delivers a Note's power × CrawlerResearchRatio as
    // genes to the core (a full Note: 10), Power a Watts' power ×
    // CrawlerPowerRatio as power (a full one: 100), and charges (see Power). Handing it over takes CrawlerDeliverSeconds (the old 500 ms tween).
    public const double CrawlerResearchRatio = 0.1, CrawlerPowerRatio = 1; // (Research 0.1: Jeremy, Dec 6, back from 0.2 once 3 crawlers a Home showed its true value; was 0.5; FOODGATE=8. Power ×1: Jeremy, Dec 6, was ×2, as it charges now)
    public const double CrawlerDeliverSeconds = 0.5;
    // Research's weight: CrawlerResearchWeight × the share of the Notes the garden can hold that are ripe (Jeremy,
    // Dec 5: 20, was 30, "too common").
    public const double CrawlerResearchWeight = 20;
    // Power, the Wattkeepers (Jeremy, Dec 6, replacing the Dec 5 rule of carrying to low parts): it carries a Watts to
    // the nearest part a Buffer could buff, or a Buffer, that isn't charged, and charges it for CrawlerChargeSeconds:
    // it then holds, takes power up to, and works at up to 1 + CrawlerChargeBonus of its store (a lab of 200, to 260 and
    // 130%). The Watts' own power goes in with it (CrawlerPowerRatio 1). Weight: CrawlerPowerPull × the share of those
    // parts not charged (needs a ripe Watts somewhere).
    public const double CrawlerPowerPull = 60;
    public const float CrawlerChargeSeconds = 240, CrawlerChargeBonus = 0.3f; // (4 min, +30%: Jeremy, Dec 6; first 30 s, 25%)
    // A part with no transfer (a Lichen) still sends on what it holds past its cap, as a charge ends, this fast (a lab's
    // transfer; Jeremy, playtest 3, Dec 12: "overflow only", so a charged Lichen doesn't keep its extra for good).
    public const float OverflowPerSecond = 15;
    // The other learned jobs (step 7d; Jeremy, Dec 5). Breed is fed by the supply (Jeremy, Dec 5: groves, not Homes,
    // feed crawlers): it weighs CrawlerBreedWeight × (1 − (C + 1) × d × CrawlerBreedMargin ÷ S), at least 0, S the
    // Berries that the growth blobs reaching food-bearers over the last CrawlerSupplyMinutes (an hour) could grow (full
    // or not: Colony.FoodSupply), C the crawlers alive and d what one eats in that time
    // (its drain ÷ a full Berry's worth: about 40 an hour). So it fades to 0 as the colony nears what its food feeds.
    // Also 0 with C >= the ripe Berries, and for CrawlerStarvingBrakeSeconds after any crawler went Starving or starved.
    // It eats Berries until it is past its breeding health, so the next step a child is born, and ends there.
    public const double CrawlerBreedWeight = 10, CrawlerBreedMargin = 1.25; // (Jeremy, Dec 5: kept over 1.5)
    public const int CrawlerSupplyMinutes = 60;
    public const double CrawlerStarvingBrakeSeconds = 600;
    // Dance, a pure powering job (Jeremy, Dec 9): it weighs CrawlerDanceBase + CrawlerDancePull × (1 − the garden's
    // fill), 0 once the garden is full (its parts' power over what they hold, fruit left out). A dance is CrawlerDanceSeconds
    // on the core, all the while adding CrawlerDanceGenShare of the core's full power gen a second, split evenly over
    // every part (the core's 24: 12 a second, a dancer; a part's neighbours take what it can't hold). (Dec 9: constant
    // while it dances, not a second's worth a hop.)
    public const double CrawlerDanceBase = 5, CrawlerDancePull = 20, CrawlerDanceGenShare = 0.5; // (Jeremy, Dec 10: half, was a quarter. Dec 9: was 5 + 40 × the core missing, 1/20 of its store a hop into the core)
    public const double CrawlerDanceSeconds = 7;
    // Tend (Jeremy, Dec 10; meant to be weaker than the other jobs) weighs CrawlerTendWeight × the share of the garden's
    // fruit slots without a fruit, 0 with none missing or no grove. It walks to the nearest grove not being tended (else
    // the nearest), and for CrawlerTendSeconds bobs about it while the grove sends growth blobs CrawlerTendBoost times as
    // fast. (Was Dec 5: 3 s at a part forming something, then three growth blobs' worth into it.)
    public const double CrawlerTendWeight = 60;
    public const float CrawlerTendSeconds = 7, CrawlerTendBoost = 2;
    // A tending crawler's spirals go at this share of an idle loop's pace (Jeremy, playtest 3, Dec 13: slow).
    public const double CrawlerTendPace = 0.15;
    // Ponder weighs CrawlerPonderWeight and stands CrawlerPonderSeconds. Wisdom (DESIGN.md, Wisdom and the skill map):
    // every living crawler earns CrawlerWisdomPerMinute, and one pondering CrawlerPonderWisdomPerMinute more.
    public const double CrawlerPonderWeight = 10, CrawlerPonderSeconds = 10;
    public const double CrawlerWisdomPerMinute = 1, CrawlerPonderWisdomPerMinute = 0.5;

    // The crawlers' skill map (DESIGN.md, Crawlers > Wisdom and the skill map; see SkillMap.Cost). The nth purchase
    // costs SkillCostScale × n^SkillCostPower wisdom, never under SkillMinCost (Jeremy, playtest 3, Dec 15: "2 × n³",
    // so that at ~20 crawlers, ~1,600 wisdom an hour, the 17th takes about 6 h and the 27th about a day, as a Hub point
    // and a core unlock do; was 120 × 1.025^(n−1) × n^0.77, under an hour a skill there).
    public const double SkillCostScale = 2, SkillCostPower = 3, SkillMinCost = 5;

    // What the skill map's nodes give (Jeremy, Dec 10; DESIGN.md, Built in 7d (the skill effects)). A chain's levels
    // add on the base, as the Hub's paths do (II and III: twice the step). Research II, III: a Note's genes +15% each.
    // Ponder II, III: Ponder's bonus wisdom +40% each. Power II, III: a charge's bonus +5 points each (30% to 35%, 40%).
    // Dance II, III: a dance's share of the core's gen +25 points each (50% to 75%, 100%). Tend II, III: a tend's boost
    // +0.25 each (×2 to ×2.25, ×2.5). Wisdom+: +20% base wisdom. Idle to Ponder: Wander and Idle weigh 5 less, Ponder
    // 10 more. Sturdy: full health +15% each. Speed: +10% each. Eating: +10 health points (0.10) a full Berry each.
    // Longevity: the drain −10% each.
    public const double SkillResearchStep = 0.15, SkillPonderStep = 0.4, SkillWisdomBonus = 0.2;
    public const float SkillChargeStep = 0.05f, SkillTendStep = 0.25f;
    public const double SkillDanceStep = 0.25;
    public const double SkillIdleToPonderLess = 5, SkillIdleToPonderMore = 10;
    public const double SkillSturdyStep = 0.15, SkillSpeedStep = 0.1, SkillEatingHealth = 0.1, SkillLongevityStep = 0.1;
    // The ring's new nodes (Jeremy, Dec 16). A crawler carrying a fruit (a Note, a Watts) walks CrawlerCarrySlow slower;
    // Strong backs I, II take SkillStrongBacksStep each off that (70% to 85%, 100%). Greenstep I, II: a part a crawler
    // walks onto sends power SkillGreenstepStep faster each (15%, 30%) for SkillGreenstepSeconds (walking it again starts
    // them over; no stacking). Learning: SkillLearningWisdom wisdom a Note delivered. Chorus: a dance spreads
    // SkillChorusStep more for each other crawler dancing on the core at that moment, up to SkillChorusCap. Devotion: a
    // loved job weighs SkillDevotionLove times as much, not CrawlerLoveFactor. Last rites: an executed crawler leaves a
    // ripe Berry and SkillLastRitesMinutes of its base wisdom.
    // (CrawlerCarrySlow not a const so the pacing run can try it off: CARRY_SLOW.)
    public static double CrawlerCarrySlow = 0.3;
    public const double SkillStrongBacksStep = 0.15;
    public const float SkillGreenstepStep = 0.15f, SkillGreenstepSeconds = 10;
    public const double SkillLearningWisdom = 0.5;
    public const double SkillChorusStep = 0.1, SkillChorusCap = 0.4;
    public const double SkillDevotionLove = 5;
    public const double SkillLastRitesMinutes = 30;

    // ==== THE SHAMAN AND THE CHIEFTAIN (step 7e; DESIGN.md, Built in 7e) ==== \\
    // The types, from the old CrawlerData, against the base crawler: the Elite 1.5 health, 0.75 of the drain
    // (0.00015 a tick), 1.5 the speed (0.015); the Shaman 0.65 of the drain (0.00013) and 0.7 the speed (0.007). One of
    // each at most, +1 with Extra Elite and Extra Shaman. Elite Speed and Elite Health: the Elite's own +50% each.
    public const double EliteTypeHealth = 1.5, EliteTypeDrain = 0.75, EliteTypeSpeed = 1.5;
    public const double ShamanDrain = 0.65, ShamanSpeed = 0.7;
    public const double SkillEliteSpeed = 0.5, SkillEliteHealth = 0.5;
    // Bless (Jeremy, Dec 10): weighs ShamanBlessWeight while a crawler not blessed now stands on the Shaman's part or the
    // next one (×3 loved), else 0. It takes the Shaman ShamanCastSeconds where it stands (the crawler isn't paused), and
    // the crawler is then 1 + ShamanBlessBonus as fast for ShamanBlessSeconds (+SkillBless2 with Bless II). Not saved.
    public const double ShamanBlessWeight = 60, ShamanBlessBonus = 0.25, SkillBless2 = 0.1, ShamanBlessSeconds = 30;
    public const double ShamanCastSeconds = 2;
    // Buff (Jeremy, Dec 10): by the links to the nearest part that takes a buff and has none (or under
    // BuffRefreshSeconds of one): 60 at 1 link or less, 40 at 2, 20 at 3, else 0 (×3 loved). It walks there and buffs it
    // in ShamanCastSeconds, as a Buffer's mote would.
    public static readonly double[] ShamanBuffWeights = [60, 60, 40, 20];
    // Execute (Jeremy, Dec 10): weighs ShamanExecuteWeight while a flagged crawler waits that no other Shaman is after.
    // It follows it a link at a time (Jeremy, playtest 3, Dec 14: the victim finishes its job first, then gets
    // executed), checking again every ExecuteWaitSeconds while it waits on the victim's part; takes ShamanCastSeconds to
    // perform it, loops back and rests ShamanRestSeconds (the old 2000/60 ticks). The victim trembles only while its
    // Shaman is within ExecuteTrembleLinks links of it.
    public const double ShamanExecuteWeight = 100, ShamanRestSeconds = 0.55, ExecuteWaitSeconds = 0.5;
    public const int ExecuteTrembleLinks = 2;
}

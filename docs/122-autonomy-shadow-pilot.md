# 122. Autonomy meta-scoring shadow pilot: build design (`[AutShadow]`)

Written 2026-10-20. Static design only: no ts3native build, no game run. It builds on M5 (the second Mono thread, docs/120, docs/30 P1-P4) and turns the docs/121 IC closure into a concrete pilot: a worker thread scores meta autonomy in **shadow** (results compared with the sim thread's, never used). Model: the routing snapshot (docs/94: cut, records, shadow compare classes, phased gates). Mono stays parked behind routing (memory "Mono parked"); this is the ready-to-build design, not a start.

Inputs: docs/118 (plan M0-M6, gates G0-G6), docs/119 (offline host, §8-§9), docs/120 (M5 static check), docs/121 (closure incl. §8) and `docs/data/autonomy-proxy-ics.csv`, docs/59 §2.5 and §3, docs/75, docs/97, docs/30 §5, docs/76 and docs/79 (change hooks), docs/94 §4-§5. Tags: **[verified, docs/N]** = verified there, not re-read; **[inferred]** = reasoning still to confirm (ledger docs/51 §146, I-122-*); **[design]** = a choice made here. Effort in CLAUDE.md units (wall-clock for Claude with agents; game runs and clean nights listed apart).

Naming: the Mono plan already uses M0-M6 for steps, so the shadow match classes here are **A0-A5** (docs/94 calls its routing classes M0-M5). Gates are **G-A0 to G-A6**.

## Summary

- **What runs on the worker:** the meta phase only (80% of manager-task scoring, docs/75 §1), for an allow-list of 13 meta definition types and the 7 `IMetaObject` implementors (docs/121 §8.2). A ts3fixes driver `AutShadow.ScoreMeta` replays the game's B14/C1/C2 loop (docs/59 §1.2) per meta object into its own result arrays: no `BestScores`, no `InteractionCheckTable` static pools, no yield, no stopwatch.
- **Two compare modes [design]:** **Mode R** (reference): at the cut, the sim thread runs the same driver on live data, then the worker runs it on the snapshot in the quiescent window; the managed state is the same for both, so every score must be bit-equal (A0) and any difference is a snapshot or shim bug (the docs/94 option G logic: equal by construction). **Mode W** (worker only): the worker result is compared with the game's own meta search (records from a C1 hook); differences there measure staleness for a later go-live, not bugs.
- **Snapshot (per cut, sim thread):** object rows (~100-250 x 80 B), lot table (~150 lots x 24 B), per-lot (id, class, ref) lists for the scored lots with generation counters, world constants, and a learned-key memo for session-lifetime ICs. Rows are filled by calling **the game's own IC bodies** on the sim thread, so answers are bit-equal by construction. Change tracking reuses routesnap's `World_FireEvent` detour and object-event nodes (docs/76, docs/79) as one more consumer. Budget: cut p95 ≤ 0.3 ms, ≤ 2 ms/s at the sampled rate, snapshot memory ≤ 256 KB.
- **Shims:** every EA IC slot gets a guard thunk (sim thread: tail jump to the game body; worker: the shim or abort). 28 snapshot/memo shims, 6 tooltip stubs (one rooted empty string), aborts for the RNG, slot positions, `Slots_CanAttachToSlotImpl` and `Query_GetObjects` (until I-121-7), abort for every IC not on the list. Three managed worker shims in ts3fixes: `Sim.IsAllowedInRoom` (hit = read, miss = abort, never store), `Sim.NumSimsDoingGardening` (read-only), `Localization.LocalizeString` (empty string, no RNG draw).
- **Gates:** G-A0 static checks, G-A1 offline shim selftest, G-A2 offline two-thread run in `native/monohost`, G-A3 in-game count and audit (Mode 0), G-A4 Mode R bit-equal, G-A5 Mode W stability, G-A6 cost A/B and the measured break-even (§7).
- **Effort:** ~17-29 h for this pilot on top of M5 (docs/120 §6: 9-14 h), so **~26-43 h** from today, **7-10 game jobs and 2-3 clean nights** (§9). docs/121 §5 said 19-35 h; the extra is Mode R and the incremental-vs-full audit, which buy a bug-level signal before any cost run.
- **Biggest risks:** EA native method bodies (the binder's 1,085, docs/119 §9.4) inside the closure bypass IC shims; hidden managed writes from the driver's closure into shared objects; the quiescent-window premise; the cost of guarding every IC and of the M5 lock (§10).

## 1. Scope and flow

### 1.1 What is in and out

| In | Out (stays on the sim thread, unchanged) |
|---|---|
| Meta phase B13/B14 pairs of allow-listed definitions on allow-listed implementors | local lot scoring (B9-B12), socials, posture, side entry points (`FindBestAction*`) |
| `IMetaObject.HowMuchItWantsSimToCome` for the 7 implementors (exact runtime type) | mod subclasses of any implementor or definition (runtime type + assembly MVID miss) |
| Scoring functions on the docs/121 §8.1 allow-list, only if tuning names one (I-121-10) | `Slots_CanAttachToSlotImpl` paths (eating scoring function: abort) |
| Reads of managed state in place, inside the quiescent window (docs/59 §3.5) | rain, hail and deep snow searches (the C8 shelter path builds an `InteractionInstance`, docs/59 §3.2) |

Allow-list v0 [design]: the 5 roots docs/118 §5 closed (`VisitCommunityLot`, `VisitLot`, `GoToGarden`, `GoToCommunityLot`, `AutonomouslyGoForMealInRestaurant`) plus the other 8 of docs/75 §1's 13 (`VisitCommunityLot` date variant, `VisitCommunityLotWith`, `VisitLotWithDate`, the 5 other venue-scored rabbit-hole visits) once static step S2 (§8) shows their closures add no IC outside §3. File: `docs/data/autonomy-allow.csv` (definition type, MVID, closure size, ICs, verdict, first reason), the file docs/59 §3.6 and docs/97 §2 (12e) planned.

### 1.2 One shadow search

| # | Thread | When | Work |
|---|---|---|---|
| 1 | sim (managed) | entry of `ScoreInteractionsForMetaAutonomy` (B13), sampled (1 in `Sample`) | ts3fixes prefix hook builds the **request**: actor, the meta object list B13 would score (public meta objects + known lots, current lot, home lot, career location; the same order), search id, tick. Request lives in a rooted ts3fixes static (`AutShadow.sReq`); `AutShadowNative.Post(id)` tells ts3native |
| 2 | sim (managed) | during the game's own B13 (Mode W, and Mode R for the L report) | C1 hook records the game's (meta object id, definition type, target id, score, pass) for the sampled search into `sGame` |
| 3 | sim (native) | **cut**: return of `MonoScriptHost_Simulate` `0xD81840` (end of the iteration's script work, GC step and finalizers; the point docs/59 §3.2 step 3 names) with a request pending | build or update the snapshot (§2), per-cut pre-warm (§3.5), bump the version; Mode R: invoke `AutShadow.ScoreMeta(sReq, sRef)` through `0xE5A600` on the sim thread with the script RNG state saved before and restored after (§3.4); then open the window flag and wake the worker |
| 4 | worker | quiescent window | `AutShadow.ScoreMeta(sReq, sWork)` through `0xE5A600` (docs/30 §5); IC calls hit the guard thunks and are answered from the snapshot; aborts are per meta object (§4.3) |
| 5 | sim (native) | entry of the next `Simulate` | close the window flag; if the worker is still inside, set its stop flag (no wait) and mark the run **overrun** (A5) |
| 6 | sim (managed) | next request or next tick | `AutShadow.Compare` classifies (§5), bumps ts3fixes counters, appends mismatch records to a ring that ts3native drains to `autshadow.jsonl` |

The worker never yields, never calls `Simulator.*`, never writes the request's game objects (§4.4), and its results are only compared.

## 2. Snapshot

### 2.1 Cut point and versions

- **Cut:** one per pending request, at the return of `0xD81840` [design]. Between this point and the next `Simulate` entry the sim thread runs native animation, locomotion, publish and frame waits (docs/59 §3.5 [inferred, to measure]); the native state keeps moving there (docs/121 §6 item 2), which is why object answers are copies.
- **Versions:** two snapshot buffers (A/B), the worker reads the one published at its cut; the next cut writes the other. A buffer is reused only after the worker released it (worker sets `done` with `Interlocked`). Native memory (`VirtualAlloc`, 2 x 128 KB reserve); the managed-reference column lives in a `GC_malloc_uncollectable` block (root by kind, docs/120 §1.2), never in `malloc` memory.
- **Epoch:** routesnap's world epoch (docs/76 §2: world events 2, 3, 5, 7, 9, 0x0A, lot events 0x0D-0x10, build/buy boundary slot swaps of `World_LotClusterTreesImpl` slot `0x11623B0` and `RouteManager_OnExitBuildBuy` slot `0x1160DA8`) forces a full rebuild and drops any in-flight run (A5).

### 2.2 Rows per IC (from docs/121 §2, §8 and the CSV)

| Part | Fields | Feeds ICs | Filled by (sim thread, at cut) | Lifetime / invalidation |
|---|---|---|---|---|
| **Object row** (~80 B) | id; position (12 B, as `Objects_GetPosition` returns it); parent id; root parent; lot id; room id; tomb room id; level; resource key (16 B); outfit key (Sims, 16 B); flags: hidden (bit 0 of `+0x40`), outside, roof/floor above, stays-after-evict, in world, destroyed; managed ref (index into the uncollectable column) | `Objects_GetPosition`, `Slots_GetParentIdImpl`, `World_ObjectGetHiddenFlags`, `ScriptProxy_GetResourceKeyImpl` (and `World_ObjectGetProductKey`, same body `0x7872E0`), `Simulator_GetTaskImpl`, `World_GetObjectTombRoomIdImpl`, `World_StaysAfterEvictImpl`, `CASUtils_GetOutfitInGameObjectImpl`; position-keyed: `World_GetRoomIdAtPosImpl`, `World_IsPositionOutsideImpl`, `World_HasAnyRoofOrFloorAbovePosImpl` when the asked position is bit-equal to a row's position | the saved original IC bodies, called natively with the row id (and the row's position for the three geometry ICs) | dirty on object events `0x0E`, `0x21`, `0x12`, `6`, `0x18`, `4`, `0x0B`/`0x0C`; Sims and objects whose root parent is a Sim always dirty; grandchildren through our own parent index (docs/79 §1); geometry flags also on the build/buy epoch |
| **Row set** | all Sims in `LotManager.Actors`; every object in the request's meta list; doors of the scored lots; plus a **learned set**: ids the worker asked for and missed (added at the next cut, dropped after 100 cuts unused) | as above | request (managed list -> ids), learned set | per cut |
| **Slot contents** (per row, `BakeSaleTable` and the classes the scoring functions name) | (slot name hash -> contained id) for the containment slots | `Slots_GetContainedObjectImpl`, `Slots_GetContainmentSlotNamesImpl` (names by resource key, session memo) | learned keys re-asked at each cut through the original bodies | per cut; names per session |
| **Lot table** (~24 B x 100-200 lots) | lot id, `World_GetLotLocationImpl` answer, managed lot ref | `World_GetLotLocationImpl` | original body per lot | lot events `0x0D`-`0x10`, `0x46`, epoch |
| **Door pair** (4 B per door) | the two room ids | `World_GetDoorRoomsImpl` (the worker allocates the `int[2]`) | original body per door of each scored lot; avoids the `0xC89500` lazy-cache write on the worker (docs/121 §8.4) | build/buy epoch, lot load |
| **Per-lot object list** (~12 B per object) | (object id, `MonoClass*`, ref) for every object in the lot vector (`lot+0x14`, docs/121 §2.3) | `Query_CountObjectsOnLot`, `Query_GetObjectsOnLot` (filter by class assignability: a read of the already-initialised class hierarchy [inferred]) | walk of the lot vector on the sim thread, class from the managed ref | per-lot generation: object events `4`, `6`, world event `0x11` `OnObjectLotUpdate` (`0xC8A290`), lot events; only dirty lots are re-walked |
| **Sims by position** | Sim rows (above) | `Query_GetObjectsInRange` for `Sim` (`BakeSaleTable` only) | none extra; the shim filters Sim rows by squared distance [design: the boundary compare may differ from the native one; Mode R shows it, I-122-8] | per cut |
| **World constants** | world name, world type, name key (rooted string), sea level; sunrise, sunset, moon phase | `GameUtils_GetWorldName`, `GameUtils_GetWorldType`, `World_GetWorldNameKey`, `World_GetSeaLevelImpl`, `World_GetSunriseTime`, `World_GetSunsetTime`, `World_GetMoonPhaseImpl` | original bodies | load (first 4), every cut (last 3: three field reads) |
| **Session memo** (learned keys) | (IC, argument key) -> answer | `DeviceConfig_GetOption`, `GameUtils_IsWorldInstalled`, `UserToolUtils_GetProductImpl`, `UserToolUtils_ProductGenericImpl`, `World_GetLotName`, `World_GetLotNameKey` (strings rooted), `DeviceConfig_GetProcessorLevel` | **recorded on the sim-thread pass-through** of the guard thunk when the game itself calls these ICs (no extra call); worker miss = abort + key logged | session; lot names also cleared on lot events and loads |

`Query_GetObjects` (class d) is not in the snapshot: the worker aborts and logs the requested class, which answers I-121-7 as a side effect. If the classes are few and rare, a per-class list fed by object events `4`/`6` makes it class a in a later round.

### 2.3 Size and cost budget [inferred]

| Part | Size | Cut cost |
|---|---|---|
| Rows: 100-250 x 80 B | 8-20 KB | Sims always dirty: ~50-150 Sims x ~8 IC bodies x ~0.2-0.4 µs = **~80-480 µs** on a full Sim refresh; non-Sim rows only when dirty |
| Per-lot lists: ~30 scored lots x 50-300 objects x 12 B | 18-108 KB | dirty lots only: typically 0-3 lots x ~20-60 µs |
| Lot table, doors, constants, memo | < 10 KB | < 20 µs |
| **Total** | **~30-140 KB per version, 2 versions ≤ 256 KB** | **target p95 ≤ 0.3 ms per cut** |

The Sim refresh dominates. Pilot rule [design]: refresh only the Sims the request can reach (actor, Sims on the scored lots via the per-lot lists, Sims within the `BakeSaleTable` radius) and mark the rest stale-with-abort (a worker read of a stale Sim row aborts with reason `simstale` and adds it to the learned set). At `Sample` = 4 and ~10-30 meta searches/s [inferred; the rate is a G-A3 output], 2.5-7.5 cuts/s x ≤ 0.3 ms = **≤ ~2 ms/s**. docs/94's routing cut has the same 2 ms/s cap (G3).

### 2.4 Invariant and audit (docs/94 §4.2 pattern)

- **Invariant S-A:** at every cut, the incremental snapshot equals a full rebuild from live data (rows, lists, lot table, constants).
- **Audit** (`Audit=N`, default 50): every Nth cut also builds a full snapshot into a scratch buffer and compares field by field; a mismatch logs the part, id, field, and the last 32 change events for that id. Classes as docs/94: S1 missed event (coverage gap), S2 lazy state, S3 off-sim writer, S4 epoch race.

## 3. Shim layer (ts3native `autshadow.cpp`)

### 3.1 Guard thunks at the binding table

- EA ICs are P/Invokes resolved lazily by name through Mono's `icall_hash` `[0x11F436C]`, filled once in `MonoScriptHost_Init` from each provider's `{function, name}` table; native method bodies bound by `0xE3E570` read IC pointers at bind time (docs/119 §9.1, §9.4 [verified there]). So the swap must happen in the provider tables **before** `MonoScriptHost_Init`, as routesnap's 39 slot swaps already do (docs/94 §10) [design: same mechanism, same install point].
- `Guard=all` (pilot default): one 10-byte thunk per exe IC name (`push index; jmp guard`, the docs/119 §9.1 P3 layout, 1,775 names). `guard` compares `fs:[0x24]` (thread id) with the worker id: sim thread -> `jmp original[index]`; worker -> `shim[index]` if set, else **abort** with reason `ic:<index>` and the neutral value for the IC's return type (from `methods.csv` signatures: `float`/`double` via `fldz`, the docs/119 risk 2). Sim-thread cost ~2-3 ns per IC call [inferred; G-A3 measures it]. Fallback `Guard=closure` (only the 129 ICs of `tools/mono-host-ics.ts`, docs/121 §8.5) if the Mode 0 A/B shows > 1 ms/s.
- **One owner per slot** (docs/68 rule 3): slots routesnap already swaps (portal, lock-key, route ICs) are guarded from inside routesnap's stub, not swapped twice. `tools/hook-sites.ts --check` gets the new rows.
- Mono runtime (corlib) ICs are not EA provider entries and stay unguarded; they are covered by the M5 rules (allocation under the P3 lock; no `GCHandle`, weak reference, reflection, `Monitor` reliance; docs/120 §3.3) and by static step S1 (§8).

### 3.2 Worker answers, by docs/121 class

| docs/121 class | ICs | Worker answer |
|---|---|---|
| a, object rows | 6 + `StaysAfterEvict`, `GetOutfitInGameObject` | row lookup by id in our own open-addressing table (not the game's hash, docs/59 §3.4); id not in the row set -> abort `row` + learn |
| a, geometry | `GetRoomIdAtPos`, `IsPositionOutside`, `HasAnyRoofOrFloorAbovePos` | answer only for a position bit-equal to a row's position (plus level); else abort `pos` (counted by caller method name from the interpreter frame, to size a later extension) |
| a, lot | `GetLotLocation`, `GetDoorRooms` | lot table, door pair (allocates the managed `int[]` on the worker under the P3 lock) |
| a, lists | `CountObjectsOnLot`, `GetObjectsOnLot`, `GetObjectsInRange` (Sim) | per-lot list filtered by class; the result array is allocated on the worker (its array class must already exist: Mode R and the sim's own calls create it first) |
| a, slots | `GetContainedObject`, `GetContainmentSlotNames` | slot contents per row; names from the session memo |
| a, constants and memos | 7 world constants, 7 memo ICs | snapshot constants; memo hit, else abort `memo` + key logged |
| a-stub | `EAText_GetMoneyString`, `EAText_GetNumberString`, `EAText_GetTimeString`, `LocalizedStringService_GetLocalizedStringByString` (both bindings), `OnlineFeaturesHost_GetPersonaName` | one preallocated, rooted empty string [inferred safe: I-121-4] |
| b | `Random_NextDoubleImpl`, `Slots_GetPositionOfSlotImpl`, `Slots_CanAttachToSlotImpl` | abort `rng` / `slotpos` / `attach` |
| c | `UTFConnectorSimulator::Simulator_GetTaskImpl` | not registered in the game (docs/119 §9.1): stays unregistered |
| d | `Query_GetObjects` | abort `query` + Mono class name logged (I-121-7) |
| not on the list | everything else, incl. `StopWatch_*`, `Simulator_SleepImpl`, `GetCurrentTaskImpl` | abort `ic:<name>` (Verify: should be 0 on the allow-listed path) |

The "lot-at-position grid live read under lock `0x10786C8`" fallback of docs/121 §8.3 is **not** used in the pilot: every geometry answer comes from the copy, so the worker never touches the grid, the terrain reentrancy byte or a handle refcount (docs/121 §8.4).

### 3.3 Abort semantics

The guard sets `abortReason` (first one wins) and returns the neutral value; the managed code keeps going and may throw (null result). The driver's per-object `try/catch` and its check of `AutShadowNative.Aborted()` after each meta object mark that object A4 with the first reason and reset the flag. A stop flag from the sim (window closed) makes the next guard call and the next object boundary abandon the whole run (A5). No wait, no exception thrown from native code [design: avoids `mono_raise_exception` from the worker and game `catch` blocks that would swallow it, docs/119 risk 1].

### 3.4 RNG

The worker never draws: `Random_NextDoubleImpl` aborts (docs/121 §4.1 option a). Mode R's sim-thread reference run copies the Mersenne Twister state at MonoScriptHost `+0xC30` (624 words + index, docs/27 §1.1 [verified there]) before the run and restores it after, so the reference leaves the sim's RNG stream unchanged [design]. Draws inside the reference run are still counted, and the matching worker objects are A4 `rng`.

### 3.5 Managed worker shims and pre-warm (ts3fixes `AutShadow.cs`)

| Hook (one owner each; shared with AM-1 where it exists, docs/97 §7) | Sim thread | Worker (`AutShadowNative.IsWorker()`, a ts3native IC registered with `mono_add_internal_call` `0xE82550` before ts3fixes first calls it) |
|---|---|---|
| `Sim.IsAllowedInRoom(ulong, int)` (AM-1 H2's site) | unchanged (or AM-1's memo) | lot has any `OnAllowedInRoomCheck` callback -> abort `privacy`; per-Sim cache hit -> answer; miss -> abort `roomcache` (never `RecalculateAllowedRooms`, a W-class write, docs/97 §4) |
| `Sim.get_NumSimsDoingGardening` | unchanged | return `sNumSimsDoingGardening`, no clock write (I-121-15) |
| `Localization.LocalizeString` (all overloads reached) | unchanged | the rooted empty string; removes `FillInTokens`' RNG draw (docs/121 §2.6) |

**Pre-warm on the sim thread:**

| When | Call | Why (docs/121) |
|---|---|---|
| world event 7 (load finished; routesnap already sees it) | `GameUtils_GetWorldName`/`GetWorldType` IC once each; managed `GameUtils.GetCurrentWorldType()` | lazy fills `+0x60`/`+0x64`; `WorldNameToType` add on first miss (§2.4, §4.2) |
| same | `RandomGen.gRandomGen` getter | lazy `AppDomain.GetData` fill (§4.1) |
| same | one lot-at-position query (any lot's centre) | clears the grid dirty byte so the first cut's builder calls do not pay a rebuild (§8.3); the worker never reads the grid |
| same | allocate the rooted empty string and the result arrays; resolve `AutShadow` methods and the 7 implementor and 13 definition classes (class init, vtables) | docs/30 §5 step 6, docs/120 §3.3 |
| each cut | `Sim.NumSimsDoingGardening` getter once | refreshes the count the worker shim returns |
| first `WarmIn` (default 20) requests of a load | Mode R reference before the worker run, even in Mode W | runs every method and IC signature the worker will run on the sim thread first (transform, thunk hash `0x11F4128`, mscorlib lazy statics: docs/120 §3.3); with equal data the worker takes the same paths |
| always | worker runs only while `[0x11DC18C] == 0` | docs/120 §2.2 tracker-lock rule |

### 3.6 What the driver must not do (static step S1 checks it)

`AutShadow.ScoreMeta` replaces B14/C1: it walks `MetaAds`, applies the commodity filter, and calls C2 (`InteractionObjectPair.TestAndCalculateScore`) on a **pair object it allocates itself** unless S1 shows C2 writes nothing into the pair [design; I-122-2]. It never touches `InteractionCheckTable` (static pools, C1a), `BestScores`, `CacheValuesToOptimizeTestFunctions` (C0 writes the actor), `YieldIfPossible`, `StopWatch`, events or delegates other than the allow-listed `Predicate` lambdas and scoring functions.

## 4. Dispatch

### 4.1 Allow-list check (per meta object and ad)

1. Implementor: exact runtime type in the 7 (`Lot`, `RabbitHole`, `HomeMetaObject`, `WorkMetaObject`, `GardeningMetaObject`, `WorldPondHelper`, `BakeSaleTable`) and its assembly MVID equal to the allow-list file; else the object is `skip` (not compared).
2. Definition of each meta ad: exact runtime type and MVID in `autonomy-allow.csv`; else `skip` for that ad.
3. Scoring function (if tuning names one): method + MVID in the allow-list; else abort `sf`.
4. Session guard (docs/104 mod guard, docs/59 §3.6): game assembly MVIDs differ from the file, or a known run-time patcher assembly is loaded -> `[AutShadow]` off for the session, reason logged.

### 4.2 Hand-over

Request and results are managed arrays rooted in ts3fixes statics (`sReq`, `sRef`, `sWork`, `sGame`), allocated on the sim thread at warm-up and reused; the native side only sees the request id and the window/stop/done/abort words (native globals with `Interlocked`, since managed `lock` is a no-op in this build, docs/120 §3.3). Result layout per (meta object, ad): `float score`, `int code` (0 pass, 1 Test failed, 2 skip, 3 abort + reason index), plus per object `float metaScore` (`HowMuchItWantsSimToCome`). One worker, one request in flight; a new request while busy is dropped (`asBusy`).

### 4.3 Modes

| Mode | Worker | Sim-thread reference | Compare |
|---|---|---|---|
| 0 | none | none | counts only: requests, cut cost, audit, IC pass-through hit list per definition (answers I-121-3/7/9/10, the docs/118 "C live" probe) |
| 1 = R | yes | yes (sampled requests) | A-classes against the reference |
| 2 = W | yes | only for `WarmIn` | L report against the game's own search (§5.2) |

## 5. Compare

### 5.1 Mode R classes (bit-level, per (meta object, ad))

| Class | Meaning | Rule |
|---|---|---|
| A0 | same code, scores bit-equal, meta score bit-equal | pass |
| A1 | same code, score differs by ≤ 1 ULP | must be 0; each case explained (same interpreter, same data: it should not happen) |
| A2 | same code (pass), score differs beyond 1 ULP | **0** |
| A3 | code differs (pass vs fail) | **0** |
| A4 | worker aborted (reason) or skipped | counted by reason; target < 20% of allow-listed pairs in the pilot |
| A5 | overrun, epoch bump or guard trip (sim entered managed code in the window) | not a mismatch; counted to size the window |

A record per A1-A3 (JSONL): request (actor id, meta object id, definition type, target), both scores and codes, snapshot version, change events since the cut, and with `DumpOnMismatch=1` (cap 20 per run) the snapshot buffer, so the IC answers can be checked offline against the row builder (§6 T2).

### 5.2 Mode W report (L, informational)

Per sampled search: pairs both scored, equal-score share, Test agreement, and **top-1 agreement** (the worker's best allow-listed pair vs the game's best among the same pairs). The game scores some objects before the cut and some in later ticks (B13 yields every 5 objects and 1 ms, docs/59 §1.3 Y2), so differences mix staleness and bugs; Mode R has already separated out the bugs. L feeds the go-live decision (docs/118: separate, after G6), not a gate.

### 5.3 Counters and logs

- ts3native: reserve one counter version in `docs/registry.md` at build time (not here). Fields: `asReady`, `asMode`, `asReq`, `asBusy`, `asCut`, `asCutUs` (sum, max), `asAuditN`, `asAuditMis[4]` (S1-S4), `asRows`, `asLotsDirty`, `asSnapBytes`, `asWorkUs`, `asWindowUs`, `asOverrun`, `asAbort[16]` (row, pos, memo, rng, slotpos, attach, query, ic, sf, privacy, roomcache, simstale, exc, stop, other), `asGuardSim`, `asGuardWorker`, `asUnguarded` (worker reached an IC with no thunk: must be 0), `asWorkerClassInit` (docs/58 Verify by thread: must be 0).
- ts3fixes counters (reserve a slot range): `asA[6]`, `asL[4]` (pairs, equal, test agree, top-1 agree), `asSkip`, `asWarmIn`.
- Files: `autshadow.jsonl` (mismatch and audit records), abort-key log (IC name, caller method, missing id or key; capped), `autshadow-dump-*.bin` on mismatch.
- Switches (ts3fixes convention): `autshadow` (on/off for `--ab`), `autshadowverify`. Ini `[AutShadow] Enabled=0 Mode=0 Sample=4 Guard=all Audit=50 WarmIn=20 DumpOnMismatch=0`.

## 6. Test plan

### 6.1 Offline (no game; `native/ts3native` selftest and `native/monohost`, docs/119)

| Test | Where | What | Pass |
|---|---|---|---|
| T1 guard thunks | monohost (bare host, all 1,775 names registered as in docs/119 §9.1 P3) | call a sample of ICs per return type from the main thread (tail jump to a fake body) and from a second thread marked worker (shim or abort, neutral value; x87 stack balanced) | 0 failures; FP stack depth 0 after every call |
| T2 snapshot lookups | selftest | row table, per-lot lists with class filter, memo learn/miss, A/B versions, audit compare on synthetic rows; incremental vs full on random event sequences (docs/94 K1 style) | invariant S-A on seeds 1-4 x 3,000 |
| T3 two threads | monohost + M5 P1-P4 (docs/120 §6 d) | a test assembly calls ScriptCore wrappers that reach shimmed ICs (`World.GetLotLocation`, `Queries.GetObjectsOnLot`) on the worker while the main thread allocates and forces collections | 0 mismatches against the snapshot answers, 0 faults over 10k iterations (doubles as docs/118 G5 offline) |
| T4 abort and stop | monohost | worker hits an abort IC and an unlisted IC; main thread sets stop mid-run | run ends at the next boundary; flags reset; no leaked buffer |

Real scoring cannot run offline: the bare host has no world (docs/119 §4.3, §9.4 risk 4). That is what game Mode R is for.

### 6.2 Game jobs (clean-night queue for timing runs; memory: clean night testing, fail-fast tests)

| Job | Mode | World | Length | Pass |
|---|---|---|---|---|
| `bp-autshadow-count`, `ip-autshadow-count` | 0 | BP, IP | 10 min | G-A3 |
| `bp-autshadow-r`, `ip-autshadow-r`, `sv-autshadow-r` | 1 | BP, IP, SV | 10 min | G-A4 (≥ 2,000 compared searches per world over the runs) |
| `bp-autshadow-r-edit` | 1 | BP + repro (enter build, add a wall and a door, exit; Edit Town place a lot) | 5 min | epoch drops in-flight runs; 0 A2/A3 after |
| `bp-autshadow-w`, `ip-autshadow-w` | 2 | BP, IP | 10 min | G-A5 |
| `bp-autshadow-ab`, `ip-autshadow-ab` | 2 vs off, `--ab autshadow` | BP, IP | 18 min ABBA, clean night | G-A6 |

Repro entries in `tools/harness/repros.json` with agent actions (memory: repro actions): `aut-meta-burst` (several idle adult Sims, needs max, unpause so meta searches fire) is the main driver; a pet household for the `rng` abort path.

## 7. Gates

| Gate | After | Pass when | Fail means |
|---|---|---|---|
| **G-A0** | static steps S0-S3 (§8) | the closure from `AutShadow.ScoreMeta` hits no EA native body (or each is listed with its reads), no instance write into an object the driver did not allocate except the three hooked sites, every IC in the 13-definition closure has a §3.2 row, no slot owner conflict | fix the design before building |
| **G-A1** | shim build | T1, T2, T4 pass | fix before game |
| **G-A2** | M5 built (docs/120 a-d) | T3 passes (and docs/118 G5 offline) | M5 not ready; stop |
| **G-A3** | Mode 0, 2 jobs | 0 crashes; `asAuditMis` = 0 over ≥ 5,000 audits per world; cut p95 ≤ 0.3 ms and ≤ 2 ms/s; guard sim-thread cost ≤ 1 ms/s (else `Guard=closure`); live IC hit set ⊆ the static set (docs/118 GC) | add the missing event or IC; widen the closure |
| **G-A4** | Mode R | A2 = A3 = 0 and A1 = 0 or explained over ≥ 2,000 compared searches per world; A4 < 20% with every reason sized; `asUnguarded` = 0; `asWorkerClassInit` = 0; 0 crashes in two clean runs (crash rule) | the first A2/A3 record names the missing input; fix and rerun |
| **G-A5** | Mode W | ≥ 10k sampled searches per world; 0 crashes in two runs; overrun A5 < 5%; worker time p95 ≤ the measured window | window premise fails: record it; go-live needs another design (docs/97 §1's warning) |
| **G-A6** | cost A/B, clean night | sim-thread it/s not down more than ~2% vs off and ThreadedObjects ms/s not up more than ~2% (offload rule); 0 crashes; and the measured `asWorkUs` of non-aborted pairs gives f x T for the docs/59 §3.3 break-even | keep `[AutShadow]` off; write down the break-even numbers |

Go-live (worker results used) stays a separate decision after G-A6 with docs/59 §3.5's staleness rules, the docs/118 G6 thresholds and a determinism note (the worker skips tooltip RNG draws, docs/121 §4.1).

## 8. Static steps before the build (S0-S3)

| Step | Work | Output |
|---|---|---|
| S0 | Binder bodies: list the 1,085 `0xE3E570` keys (docs/119 §9.4: key string `<return> <Class>:<Method>(<args>)`) and intersect with the closure of `AutShadow.ScoreMeta`'s game callees; for each hit, its native reads (docs/62 style) | I-122-1; any engine read there needs a shim at the body or forces `skip` |
| S1 | `tools/managed-callgraph.ts`: tag `stfld` on objects not allocated in the closure (W class, docs/59 §3.6 rule 3) for the C2 closure of the 13 definitions and the 7 implementors | I-122-2, I-122-3; the list of worker hooks beyond §3.5 |
| S2 | `--ics` closure of the 8 definitions not in docs/118 §5 | allow-list v0; I-122-4 |
| S3 | `tools/hook-sites.ts --check` with the guard thunk table, routesnap's slots and the three managed hooks; S3SS/S3PP overlap (docs/68) | no conflict or an owner decision |

## 9. Effort (CLAUDE.md units)

| Step | Work | Estimate |
|---|---|---|
| S0-S3 | static checks and allow-list v0 | 1-2 h |
| M5 | docs/120 §6 a-d (prerequisite, not this doc's work) | 9-14 h + 1 load + 3 clean nights (docs/120) |
| Shim layer | guard thunks for all names, return-type table, ~38 shims, abort/stop words, `IsWorker` IC registration, owner sharing with routesnap | 3-5 h |
| Snapshot builder | rows through original IC bodies, row set and learned set, lot table, door pairs, per-lot lists with generations, constants, memo recording, consumer in routesnap's event layer, A/B versions, audit | 4-6 h |
| ts3fixes | request hook, `ScoreMeta` driver, three worker hooks, C1 record hook, compare, counters, switches | 3-5 h |
| Offline tests | T1-T4 | 2-3 h |
| Game rounds | Mode 0, R, W: build and fix rounds | 4-8 h |
| **Total for the pilot** | | **~17-29 h** (**~26-43 h** with M5) |
| Game runs | 2 count + 3-4 R + 1 edit repro + 2 W | **7-10 jobs** (~8-15 min each) |
| Clean nights | Mode 0 cost (shared with M5's Mode 0 night when possible), Mode W ABBA | **2-3** |

## 10. Risks

| # | Risk | Effect | Mitigation |
|---|---|---|---|
| 1 | EA native bodies (binder) inside the closure read engine state directly and use the IC nesting counter `[0x11F2D84]` | worker races the engine; shims bypassed | S0 before the build; Verify snapshot of `[0x11F2D84]` around worker runs (docs/59 §3.8) |
| 2 | Hidden managed writes from the driver's closure (pair objects, C0 caches, lazy statics) | a "shadow" that changes the game | S1 scan; driver allocates its own pairs; Mode R makes the sim do every lazy fill first |
| 3 | Window premise fails (remote-call pump, clip events, host invokes on the sim thread in the window) | stale reads, managed exceptions on the worker | A5 counts overruns; `InvokeHook`/`HostCallHook` (existing ts3native counters) trip the stop flag; shadow-only, so the effect is a lost compare |
| 4 | M5 stability (docs/120 §5: unlisted lock in a stopped world, mscorlib first-use races, incremental GC with two mutators) | crash or hang | G-A2 offline first; Mode R warm-in; watchdog (docs/59 §3.8); crash rule |
| 5 | Sim-thread cost: guard on every IC call, P3 gate (docs/30 §8: 0.6-2%), cut | the pilot fails G-A6 even if correct | `Guard=closure`; sampling; the M5 cost is shared with any other worker load |
| 6 | Abort rate (positions not equal to a row, `roomcache` misses, Sims stale) too high | few compares, weak signal | A4 by reason and caller decides the next extension (per-cut learned positions, room table precompute) |
| 7 | Mode R reference changes vanilla state (cache fills, gardening recount) | seeded A/B runs drift | RNG restored; R never used in a cost A/B; same switch on both halves for seeded runs |
| 8 | Mods replacing definitions or patching methods | wrong closure on the worker | MVID allow-list, session guard (docs/104) |
| 9 | Value | meta pilot proves correctness but go-live may not break even (docs/97 §1: -16 to +7 ms/s) | G-A6 measures f x T directly; stop there if below break-even |

## 11. Ledger

Open claims: docs/51 §146 (I-122-1 to I-122-11).

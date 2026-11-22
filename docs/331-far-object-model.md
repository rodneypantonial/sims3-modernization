# 331. Far-object model: parked lots and calculated object state for non-Sim work far from the household (2026-11-23)

Status: **design + static analysis only.** Nothing built, nothing queued. Rodney's request (2026-11-22): "Can we also make
this into a deterministic state machine similar to our plan", then "Plan this too". Companion of the far-Sim model
(docs/324, branch `feature/far-sim-model-1122`), whose structure, tiers, one-owner rule, sidecar and phase format this
doc follows. Branch `feature/far-object-model-1123`. Ledger §585 (docs/51).

Inputs: docs/329 (non-Sim split, `[Diag] NonSimSplit`, branch `feature/nonsim-split-1122`; **its queue ran
2026-11-22, 5/5 PASS**, and §2 below uses those measured bands; docs/329 §3 still shows the provisional table), docs/160
(sim budget m1122), docs/326 (prior art, ideas #1-#12, pitfalls P1-P10; branch `feature/unbounded-sim-research-1122`),
docs/330 (our own loop costs; branch `feature/ts3fixes-loop-cost-1122`), docs/320 (large worlds, §2 cost table, §7
region streaming), docs/321 (unbounded sweep, lane A lifecycle hub), docs/243 (unseen-lots study: option D2 "lots
suspended, fast-forward on seen"), docs/328 (compat rules, runtime precedence; branch `feature/compat-resolve-1122`).
EA script DLLs decompiled read-only in `game-copy/decompiled/` (nothing quoted here). Tags: **[verified]** read in the
decompile, our source or the run data named; **[measured]** a run; **[inferred]** reasoning, still to confirm (docs/51
§585).

## 0. Short answer

- **Measured (nonsim-split-1122, 10 min seeded, 2026-11-22):** per-lot and per-object work that is far (>= 150 m) and
  not household is **27.7 / 33.9 / 11.8 ms/s (BP / IP / SV)** [measured]. Another **~39-40 ms/s per world** of the
  same class (world-lot alarms, yielding-alarm tasks, one-shot functions) has no position in the probe, so its far share
  is unknown. `SimUpdate` (97-109 ms/s) is Sim-driven and belongs to docs/324; services, traffic and our own loops are
  throttle work (class c), not this model.
- **The unit is the lot, not the object.** EA puts an object's alarms on its lot's `AlarmManager`; only Sims and
  lot-less objects use `AlarmManager.Global` [verified, `GameObject.AddAlarm`]. `Lot.Simulate` runs that manager, door
  privacy, detail priority and reaction pulses per lot [verified]. A **parked lot** skips its alarm manager and its
  Sim-dependent passes; EA keeps running everything else.
- **Wake on anything not allow-listed.** A parked lot holds only timers whose callback is on an allow-list with a
  catch-up handler. Any other timer coming due wakes the lot before its due time, so it fires at its real time as in
  vanilla. Fire, Sim spawns, object destruction, opportunities and anything household-facing are never held.
- **Catch-up is exact EA code or a closed form, applied at unpark.** EA itself fires an overdue repeating alarm once
  and skips the missed periods [verified, `AlarmManager.Simulate`], so "just resume" would lose growth days. Each
  allow-listed class gets a handler: closed form (fishing spots, puddle evaporation, fish-tank dirt, seasons sliders),
  seeded replay of EA's daily roll (plants, spawners), or "fire once" where that equals vanilla.
- **Household untouched:** the household home lot, any lot a household Sim stands on, routes to or is travelling to,
  the active and visited lot, objects a household Sim owns, uses or reserves, and every lot while the household table is
  stale (unknown scope) never park. Default off. Nothing new in the .sims3: before every save all parked lots unpark and
  catch up, so EA writes EA state.
- **Gain [inferred]:** ceiling ~39-51 / 46-58 / 24-36 ms/s (BP / IP / SV), realised **~20-40 / 23-46 / 12-29 ms/s**
  (2-5% of the sim thread), part of it shared with docs/324 (residential reaction pulses need far NPCs on the lot;
  commercial lots pulse even when empty). The
  larger value is scaling: on a 4x world this cost grows with lot count today and stays bounded by the lots near the
  viewers with the model (§8). A second value is flattening daily alarm bursts (docs/320 §2 row 7: world lot alarm pass
  up to 956 ms) [inferred].
- **Phases P0-P6: ~13-20 h agent time**, plus ~20 game jobs (§10). P0 (final measurement, §7) needs a small managed
  probe on top of `[Diag] NonSimSplit`: designed here, not built.

## 1. Goal, rules, tiers

### 1.1 Goal

Cut the sim-thread cost of lots and objects the player cannot see and no household Sim touches, so that non-Sim cost
follows the lots near the viewers, not the lot count of the world (AGENTS.md "Build for unbounded worlds"). The player's
lots and Sims see no difference.

### 1.2 Hard rules (each one a code-level check)

1. **Household untouched.** Never parked (tier H, §1.3): the active household's home lot; any lot holding a household
   Sim, the selected Sim, or a Sim of unknown scope; the destination lot of any of their routes, travel, rabbit-hole
   or career alarm; the active lot (`LotManager.ActiveLot`), the selected Sim's `LotCurrent`; any object a household Sim
   owns (household inventory, `CarOwnable` of the household, owned-by component), is using, has reserved or is routing
   to. No fresh household table = no lot parks (unknown scope counts as household). Use the shared predicates
   (`Fixes.HouseholdExempt`, `mods/ts3fixes/src/PlayerSims.cs`; native `HhExempt`). `[Experimental] HouseholdToo=1`
   does **not** apply: parking is a skip (docs/271).
2. **Never held, always live** (§3.4): fire and anything that can start a fire, anything that spawns or kills Sims,
   destroys objects other than its own spawned children, raises events the household listens to, touches money of a
   household, or starts an opportunity, situation or service. Such timers wake the lot.
3. **One owner per lot** (docs/326 #2): a lot is advanced by EA or held by the model. A lot parks only when every Sim
   on it, or routing to it, is model-owned (docs/324 T3 / T4) or there is none. A lot never parks with an EA-owned
   Sim on it.
4. **Default off.** ts3fixes `farobj` (master) + `farobjlot` (lot parking) + `farobjworld` (world-lot object holds,
   later phase). Diagnostics separate and off (`[Diag] FarObjProbe`, §7).
5. **Sidecar only, deltas only.** Nothing new in the .sims3. Before every save the model unparks every lot through the
   catch-up (§4.3). `<Save>.farobj.json` holds only the generator version and the per-lot park start (for a crash
   between park and save, rule 7). Missing or mismatched sidecar = ignored and logged.
6. **Never cull.** The model never deletes an object, a lot or an alarm. Spawned children that EA would have deleted
   are deleted by EA's own callback in the catch-up.
7. **Clean up on load.** Parking writes nothing into EA state (timers stay in EA's queue untouched, §4.1). A load with
   the switch off, or after a crash, finds overdue timers that EA fires once on the first pass: the same as a long lag
   spike in vanilla. The sidecar lets the model run the catch-up for those lots on the first pass when the switch is on.

### 1.3 Tier ladder (lots)

Viewer points as docs/324 §1.3: camera target, camera position, every household Sim. Lot distance = distance from the
nearest viewer point to the lot's centre minus its half diagonal (docs/329 lot table, `Lot.GetCenterPosition`,
`GetClosestCornerToPoint` [verified there]), so a big lot counts by its near edge. Radii in metres from the ini, never
fractions of the world.

| Tier | Which lots | Enter | Leave | What runs |
|---|---|---|---|---|
| **H** | rule 1 | always | never | full EA |
| **L1 Live** | lot distance < 150 m; in the camera frustum; holds an EA-owned Sim or one routes to it; has a fire, a burning object or a held-never timer due within `WakeLeadMin`; in a situation, party, service visit or opportunity; observed (map selection, Edit Town, lot info) | at once | to L2 when no trigger holds | full EA |
| **L2 Ready** | 150-200 m, or past 200 m for less than `ParkDwellMin` (30 sim-min) | from L1 | to L3 at a periodic pass (every 5 s real) past 200 m after the dwell | full EA (hysteresis band; catch-up is done here on the way back) |
| **L3 Parked** | past 200 m, dwell met, eligible (§3) | from L2 at a safe point (§4.1) | unpark by time-to-view, wake timer, rule-1 trigger, Sim arrival, save, travel, switch off | lot alarm manager skipped; door privacy, zombies and reaction pulses skipped; held timers waiting for catch-up |

Why 200 m and not docs/324's 450 m: a parked lot is not a moved Sim. Catch-up is a state write out of view, with no
spawn or route (except allow-listed spawner children, placed by EA's own code), so the risk is lower; and a lot with
an EA-owned Sim (docs/324 T1 / T2, < 450 m) never parks anyway (rule 3). In practice an NPC-occupied lot parks only
when its Sims reach T3. Per-world T3 edge changes in docs/324 (decision 1, ~300 m for SV) move this indirectly.

**Lot level versus object level.** Lot-level parking is the default: EA's driver is the lot (§2.2), the lot table
already exists (docs/329), and one check per lot per pass covers all its objects. Object-level holds are needed only
for (a) objects on the world lot (`AlarmManager.Global`, no lot), and (b) objects with their own script thread
(`TreeOfProsperity` runs a `OneShotFunction` loop every 0.25 sim-min [verified]). (a) is phase P5 behind
`farobjworld` and shares the dispatch-hold hook docs/324 §5.2 needs for alarms on T3 Sims. (b) is left live in this
design: holding a coroutine is what docs/243 rejected (stale waits, wake storms) [verified there].

## 2. Inventory: what scales with world size or object count

### 2.1 Measured split (nonsim-split-1122, 2026-11-22, all jobs PASS) [measured]

`node tools/harness/nonsim-split-report.ts` in the `nonsim-split-1122` worktree. ms per wall second over a 698-699 s
dump, seed 12345, `-disablestoryprogression`, heavy probes on (self cost ~0.3 us per run). Rows are the docs/329 owner
classes; "far" = bands >= 150 m, household rows apart. Class b = per-lot / per-object state.

| Owner (class) | BP total / far | IP total / far | SV total / far | Model |
|---|---:|---:|---:|---|
| `SimUpdate` (b, Sim-driven) | 101.4 / 28.0 | 97.4 / 26.5 | 108.8 / 34.6 | docs/324 (far part); household 60-67 stays |
| `StateMachine` tasks (c, global) | 34.4 / - | 35.4 / - | 34.3 / - | unknown owners (§7); not this model until placed |
| `Lot`: reaction broadcaster pulses (b) | 26.1 / 19.4 | 22.4 / 18.7 | 7.6 / 5.9 | this model; residential part shared with docs/324, commercial lots pulse even when empty |
| `WorldLot` (b, global: world alarm manager) | 20.0 / ? | 27.5 / ? | 24.1 / ? | this model for lot-less objects (P5); Sims' alarms are docs/324 |
| `Lot`: zombies, door privacy, rest (b) | 8.9 / 6.7 | 15.7 / 13.1 | 6.1 / 4.7 | this model |
| `Lot`: alarms, other callbacks (c) | 11.9 / 8.9 | 12.0 / 10.0 | 13.7 / 10.5 | partly (allow-listed callbacks only) |
| `Lot`: detail priority (c) | 9.7 / 7.2 | 11.2 / 9.3 | 6.1 / 4.7 | no (engine LOD request; stays) |
| `Lot`: alarms, object state: spawners, plants, wildflowers, spoil (b) | < 3 / - | 2.2 / 1.9 | < 3 / - | this model; low in a 10-min window (§2.3) |
| `AlarmOneShot` (b, global: yielding alarms) | 7.8 / ? | 9.7 / ? | 12.5 / ? | this model via its owner's lot (P0 places them) |
| `OneShotFunction` (b, global) | 10.9 / ? | 2.2 / ? | 3.1 / ? | per-object threads (e.g. Tree of Prosperity): live (§1.3) |
| `Services` (b, global) | 10.8 | 13.7 | 10.7 | no: service Sims are docs/324 / throttle |
| `UpdateTrafficTask` (b, global) | 10.7 | (< 2) | (< 2) | no: ambient cars, throttle (§3.3) |
| `SeasonsManager` (b, global) | 5.8 | 9.4 | 7.9 | no: one world-global loop, closed form but visible (weather) |
| our loops: `DeadRefSweepRun`, viewer push, `StuckWatchdog`, `OdSweep` (c) | 36.2 | 35.9 | 41.4 | docs/330 (ours, fixed without any model) |
| `SimBuilderTask` (c) | 6.7 | 16.7 | 15.0 | no |
| engine (d): anim / loco / publish of non-Sims, preLoco, svcUpdate, scheduler, rest | 304.7 | 288.1 | 300.3 | no (anim of far objects: §3.3 note) |

Report line "far-lot model could remove (class b, >= 150 m, household excluded)": **27.7 / 33.9 / 11.8 ms/s**
[measured]. It counts the lot rows above plus small object rows; it excludes `SimUpdate` (docs/324) and the
no-position rows.

### 2.2 Top classes, ranked by measured far ms/s

| Rank | Class | Far ms/s (BP / IP / SV) | Closed form? (§3) |
|---|---|---|---|
| 1 | Lot reaction pulses (`Lot.UpdateReactions`) | 19.4 / 18.7 / 5.9 | not state: broadcaster pulses; residential lots pulse only with Sims, commercial lots always |
| 2 | Lot alarms, other callbacks (pets, phone, meta autonomy, neighbour chores, ours) | 8.9 / 10.0 / 10.5 | per callback: some fire-once, most wake (§3.2) |
| 3 | `Lot.Simulate` rest: door privacy, zombies | 6.7 / 13.1 / 4.7 | no state to compute: Sim-driven, skipped while no Sim |
| 4 | World-lot alarms of lot-less objects (inside `WorldLot` 20-28) | unmeasured share | per callback (P5) |
| 5 | Object-state alarms: plants, spawners, wildflowers, fish tanks, spoil | ~2 (10-min window) | plants partly, spawners by seeded replay, fishing spots and puddles yes (§3.2) |

Unmeasured (not in the 10-min window or no position): daily plant evaluation bursts at ~05:00, spawner rolls,
wildflower lifecycles, Seasons-era plant dormancy, story progression's object side (off in the queue), pets' objects,
Edit-Town-placed community-lot objects, traffic by band, `StateMachine` owners. §7 measures them.

### 2.3 Why object state is small in the window, and why it still matters

Plants evaluate once per sim-day [verified, `Plant` daily alarm], spawners every few sim-hours, fish tanks every 8-13
sim-hours [verified, agent read of the classes listed in §3.2]. A 10-minute run covers well under one sim-day at the
harness speed, so these rows sit near zero, and the cost they do have comes in bursts: one alarm pass per lot when the
day's alarms come due. docs/320 §2 row 7 measured a 956 ms world lot alarm pass [measured there]. With N lots this
burst grows with N; parking flattens it to the lots near the viewers, and catch-up runs spread (§5).

## 3. The state model per class

### 3.1 How EA advances non-Sim state [verified]

- `GameObject.AddAlarm*` puts an alarm on `mLotCurrent.AlarmManager`; only a Sim or an object with no lot uses
  `AlarmManager.Global` (the world lot's manager).
- `Lot.Simulate` is a threaded script loop per lot: its `AlarmManager.Simulate()`, `UpdateDoorPrivacy()`,
  `UpdateDetailPriority()`, then `UpdateReactions` (+ `UpdateNumZombiesOnLot` with EP7) when `ShouldSimulate` (active
  lot, world lot, active Sim's lot or any commercial lot) or when `mBroadcastersWithSims` is not empty; otherwise it
  sleeps `kInactiveLotSleepTicks` (30). An inactive far lot therefore still runs its alarm pass every ~30 ticks.
- `AlarmManager.Simulate` pops every due timer in time order. A repeating timer that is late is rescheduled past "now"
  and **fires once**; the missed periods are skipped. A timer whose callback target is a script object with no proxy is
  dropped. A yielding timer becomes an `AlarmOneShot` task (`Simulator.AddObject`); a throwing repeating timer is
  removed for the session (`AlarmKillLog.cs` covers this).
- `UpdateAlarmTime` / `SetNewAlarmTime` reschedule a timer through a clone and keep its handle (EA's own API).

### 3.2 Per class

Formulas use EA's tuning field names as read in the decompile (values from tuning, not quoted). "Seeded replay" =
run EA's own roll per missed period with `S = H_v(lotId, objectId, periodIndex, worldId)` (fixed 64-bit mix, generator
version v, docs/324 §2.1 style), so the same save + same version gives the same catch-up.

| Class | Driver + interval [verified] | Closed form? | State at t (formula) | Breaks closed form / side effects | Handler |
|---|---|---|---|---|---|
| **Plant** (`Gardening.Plant`, `EvaluatePlantGrowth`) | daily `AddAlarmDay` at ~5:00 + jitter `kDailyEvaluatePlantGrowthVarianceInSimMinutes`, persisted | **partly** | per day: perf = `kGrowthPerformanceBase` + `PerformanceBonusFromWater[dampness]` + `kGrowthPerformanceFertilizer` x `mFertilizerValue`, x (1 - `kGrowthPerformancePenaltyWeeds`) with weeds, clamped [`mPlantSpecificMinPerformence`, 100]; `GrowthProgress` += perf, >= 100 = next stage; water -= `WaterDecay` x hours (rain unsheltered = full); dampness thresholds `kSoilWetWaterLevel` / `kSoilDryWaterLevel`; fertilizer days -1 per day; dormant when `SeasonsManager.FrostLevel` > `kDormantFrostThreshold` | weed roll each day (`RandomGen`) feeds back into perf: path-dependent; `kPlantChangedGrowthState` / `kGrewPlantToMaturity` events; death at min perf | seeded replay day by day (pure arithmetic + one roll per day), then one EA evaluation for the last day; events raised once |
| **HarvestPlant** (`PostGrowthEvaluation`, `CreateHarvestables`, `DeleteHarvestables`) | on entering Harvest; one-shot fade alarm after `HarvestStateDurationMin..Max` days | **no** | yield = round(Gauss(`NumHarvestablesMin`, `NumHarvestablesMax`)) capped by `NumLifetimeHarvestables` | spawns objects with Gaussian quality, deletes them later, barren -> `SetDead` | EA's own callbacks in order at unpark, once per missed transition (exact EA code, spread) |
| **ObjectSpawner** (rocks, gems, insects, seeds, dig sites) | one-shot re-armed by `UpdateSpawnAlarm`: `SpawnFrequency[0..1]` hours; at capacity `DeleteUntakenObjectFrequency`; NeverPersisted | **no** (expected value yes) | per roll: spawn if r < `SpawnChance` + `PercentChanceBoost`, up to `MaxSpawnCapacity` | spawns at random spots; deletes the oldest untaken; opportunity hooks; save resets the alarm (NeverPersisted) | replay k = missed rolls, capped at `MaxSpawnCapacity` (bounded work), EA's callback |
| **Wildflower** | lifespan alarms `kBaseLifespan` + jitter days; spring global hourly spawn per community lot | no | - | random lot order and placement; winter kills all | world-global spawn alarm: live; per-flower lifespan alarm: fire once (death is idempotent) |
| **FishingSpot** | 3 daily alarms at `HourActive` / `HourDeplete` / `HourInactive`, NeverPersisted | **yes** | active iff hour in [`HourActive`, `HourInactive`) | VFX only | fire-once of the latest due alarm = exact state |
| **FishTank** | repeating: dirt every `kIntervalToIncreaseDirtiness`, filthy kill every `kIntervalToKillFishWhenFilthy`, hunger kill every `kIntervalToKillHungryFish`; per fish unfed after skewed `kTimeForFishToBecomeUnfed` | **partly** | dirt = floor(dt / interval) steps (+ Bernoulli `kChanceForAdditionalDirtinessIncrease` per fish) | random fish killed; woohoo spawns fish | seeded replay of k steps (dirt), EA's kill callback per step; tanks are rare far from the household [inferred] |
| **Puddles** (`PuddleManager`) | lot one-shot `EvaporatePuddle` after `kPuddleTerrainLifetime` / floor lifetime; flowing puddles repeat `SpreadPuddle` | evaporation yes, spread no | gone iff t > spawn + lifetime | random tile spread | evaporation: fire once; a spreading source (broken object) = wake (it is a broken-object state the lot owner fixes) |
| **Seasons snow / frost / leaves** (`SeasonsManager.Simulate`) | one global threaded loop | yes given the weather queue | snow += 100 h / `kSnowAccumulationTime[i]`, minus melt terms, clamp 0-100 | world-global, visible | **not parked**: global, cheap (6-9 ms/s), visible everywhere |
| **LeafPile** | no timer (created by Rake) | static | - | - | nothing to do |
| **Tree of Prosperity** | own `OneShotFunction` loop every 0.25 sim-min + 4 h fruit alarm | fruit cycle yes, rest no | fruit index = start + floor(dt / `kHoursToTreeReset`) | AOE queries, random VFX shows | live (own thread, §1.3); fruit alarm fire-once |
| **PreparedFood spoil** (`ForceSpoil`, `mSpoilageAlarm`) | one-shot, persisted, re-armed per stage: `kBaseTimeToNextFoodSpoilageStage` hours, x `FridgeSpoilageMultiplier` in a fridge (`FridgeTuning.SpoilageMultiplier`; -1 pauses: alarm removed, `mSpoilageTimeLeft` kept) | **yes** while the food does not move | stage n reached at n x base x multiplier after `mTimeOfCreation`; quality steps down to the last spoil state, then stops | each stage makes a disgust broadcaster + flies VFX and calls `SharedFridgeInventory.FoodSpoiledCallback` (docs/615 `spoilbroadcast` fixes a leak here) | closed form: run EA's `ForceSpoil` once per missed stage (bounded: few stages) so broadcasters and callbacks are EA's |
| **Dirty dishes** (`ServingContainerSingle` / `Group`, `mDirtyAlarm`) | one-shot `kMinutesUntilDirty` after eating | **yes** | dirty iff t > eaten + `kMinutesUntilDirty` | dirty broadcaster | fire once |
| **TrashPile, LitterPile** | one-shot `kMinutesToOld`, `kMinutesToAncient`; `kMinutesToStartStinkEffect` | **yes** | age class by elapsed minutes | smelly broadcaster, flies VFX | fire each missed one-shot once, in order |
| **Dirt, breakage, trash cans, pet bowls, litter boxes, water troughs** (`CleanableComponent.DirtyInc`, `RepairableComponent.UpdateBreakage`, `Trashcan`, `PetBowl`, `LitterBox`, `WaterTrough`) | **use only** (no timer) | n/a | unchanged while no Sim uses them | - | nothing to do: a parked lot has no EA-owned Sim |
| **Fireplace** catch-fire check | repeating `MinsPerCatchOnFireCheck`, `kChanceCatchFire` / `kChanceCatchFireWhenNoSimsInRoom` | no | - | can start a fire | never held: a lit fireplace keeps the lot L1 (§3.3) |
| **Lot reaction pulses** (`Lot.UpdateReactions`) | residential lot: every pass while `mBroadcastersWithSims` is not empty; **commercial lot and world lot: every pass, full lot** (`ShouldSimulate`); each broadcaster pulses about once per sim-minute with one `Queries.GetObjects<Sim>` per pulse | n/a (no state) | - | needs Sims in its radius to do anything | skipped while parked: a parked lot has no EA-owned Sim (rule 3), so the pulses find nobody [inferred: model-owned T3 Sims are hidden and inert, docs/324 §5.2]. Far **commercial** lots pulse even when empty, so part of this row is this model's alone (I-585-2) |
| **Door privacy, zombies** (`UpdateDoorPrivacy`, `UpdateNumZombiesOnLot`) | every lot pass | n/a | - | Sim-driven | skipped while parked, same reason; the next live pass recomputes from the Sims present [inferred, I-585-3] |
| **Detail priority** (`UpdateDetailPriority` -> `World.LotSetDetailPriority`) | every lot pass | n/a | - | engine LOD request | kept: render-facing and cheap per lot |

### 3.3 Classes that stay live (never parked, never held)

Fire (`Fire`: smolder, spread and go-out alarms with random spread, object destruction and firefighter situations
[verified]; a burning object anywhere on the lot or within its spread radius makes the lot L1). `FireManager.AddFire`
by default creates fire only on a lot the active household owns or one already in a fire emergency [verified], so far
NPC lots rarely burn; the callers (stoves, fireplaces, candles, fireworks, meteors, solar panels and more) stay live
regardless, and a fireplace's catch-fire check is never held. Anything that spawns or kills Sims, burglars and repo, ghosts, service visits and
situations, opportunities with a lot alarm (`Lot.AlarmManager` opportunity activation [verified, `Lot.cs`]), anything
with household money, neighbour chores that create Sims' interactions, ambient traffic (`TrafficManager.UpdateTrafficTask` sleeps a random
0.5-1 h, then spawns `CarTaxiLightweight` per lot, each with a `LiteDriver` task that drives to random commercial
lots and destroys itself after 0.5-1 h [verified]: transient random spawns, not state; the fitting fix is a throttle
that spawns only near the viewers (docs/326 #12), outside this model), `SeasonsManager`, objects with their own script
thread. Rabbit holes have no per-tick work, only per-visit alarms [verified]; lights switch by room events, not timers
[verified]; `Situation` and service alarms live on `AlarmManager.Global` [verified] and are docs/324's. These timers wake
the lot (§4.2). Anim / locomotion of far non-Sim rigs (engine row, 47-75 ms/s) is not script work and not in scope;
docs/329 lists it as class d [measured there].

## 4. Ownership, park, wake and catch-up

### 4.1 Park (EA -> model) at a safe point

A lot parks at the periodic pass (every 5 s real) when it is in L2 past 200 m, the dwell is met, and:
- no EA-owned Sim on it or routing to it (route destinations from the native route table or `Sim.RoutingComponent`
  destination, read only); no Sim inside a portal on its edge;
- no running interaction targets one of its objects; no reservation or use list holds an EA-owned Sim;
- no fire, no burning or broken-and-spreading object (puddle source);
- no timer that is not allow-listed due within `WakeLeadMin` (default 10 sim-min);
- not saving, travelling, in Edit Town, build/buy or CAS; the household table is fresh (rule 1).

On park: record `parkStart` (sim ticks) and the lot's held-timer census (handle, callback type and method, due time,
repeat length) in memory; set the lot's owner flag. **Nothing in EA's state changes**: the timers stay in EA's queue.
Our hook around `AlarmManager.Simulate` (`Patch` with orig, the `AlarmKillLog.cs` pattern [verified our source])
returns at once when the manager's `LotId` is a parked lot; hooks on `UpdateDoorPrivacy` (already hooked by
`Batch591Logic.cs`, chain inside the same hook), `UpdateNumZombiesOnLot` and `UpdateReactions` return early for parked
lots.

### 4.2 Wake (model -> EA)

Triggers (each queues an unpark, priority by time-to-view as docs/324 §6.2):
- the lot enters L1 (distance, frustum, pre-expand ring along camera motion, observation);
- a not-allow-listed timer's due time minus `WakeLeadMin` is reached (the periodic pass reads the next such due time
  from EA's queue, read only);
- a Sim is promoted onto the lot or starts a route to it (docs/324 promotion, any household route);
- an EA or mod call reads a held object's state (on-demand guard, §6.2);
- save, travel, world change, Edit Town, switch off (flush, §4.4).

### 4.3 Catch-up at unpark

1. Compute `elapsed = now - parkStart`.
2. Walk the held timers of the lot in due-time order. For each, its handler (§3.2): closed form (write the EA fields
   through EA's setters where they exist), seeded replay (k = missed periods, EA's own roll arithmetic, one seeded
   draw per period), EA callback replay (EA's own callback, k times, each bounded) or fire once.
3. After the handler, the timer is left in EA's queue with its EA due time (now overdue), so EA's next pass fires it
   once and reschedules it exactly as it would after a lag spike. Handlers that already applied the last period skip
   that fire through a one-shot "applied" mark checked in the dispatch hook.
4. Clear the owner flag. The lot is L2; it can re-park only after a full dwell.

**Seen-in-view guard** (docs/326 P1): a catch-up that changes a visible object (growth stage model swap, spawned
children, dead fish) never runs while the lot is in the frustum. A lot that must unpark while already in view (camera
jump) unparks without the visible handlers, which wait until the camera turns away or until 1 real second at most,
then run with EA's own fade (`kGlobalObjectFadeTime` paths) [inferred: the swap is a model change, the same as a plant
growing while the player watches in vanilla]. Counter `catchupInView` must stay near 0.

**Partial periods** are credited: the handler applies only whole missed periods; the timer's own next fire handles the
rest (it is rescheduled from its EA due time).

### 4.4 Save flush

Before `OptionsModel.SaveGame` (the `UnseenOutfitDefer` `DisposeSaveHook` precedent, docs/586 [verified our source]):
unpark every lot through §4.3, unthrottled (the save screen hides it). The .sims3 then holds plain EA state: EA fields,
EA timers. The sidecar keeps only `{version, lotId, parkStart}` rows written at park time and cleared at unpark, so a
crash between park and save loses nothing: the save on disk predates the park. A save from a mod path that skips
`OptionsModel.SaveGame` (NRaas save helpers) writes overdue EA timers only, which EA fires once on load: vanilla lag
semantics, logged (I-585-5).

### 4.5 One owner

Ownership flag per lot in ts3fixes, mirrored to native only if a native consumer appears (none in this design). With
docs/324: a lot parks only when its Sims are model-owned or absent; a Sim promotion onto a parked lot unparks the lot
first, in the same queue item, before the Sim's first live tick. A model-owned Sim never uses, reserves, dirties or
breaks an object (docs/324 §3.10 [design there]), so no object state on a parked lot depends on far Sims.

## 5. Spread and budget

Catch-up runs in a sim-thread task with the EaSpread pattern (`EaSpreadCore.SliceFull`, `SlicedPass<T>`; docs/146,
147), as docs/324 §6.1:
- **budget 2 ms of catch-up per sim frame**, none in a frame already over 25 ms (existing frame counters);
- one lot is the unit of priority, a held timer the unit of work: a lot's catch-up may span frames; the lot stays
  parked (dispatch skipped) until its last handler ran, then the flag clears in one step (no half-advanced lot);
- EA callback replays that spawn objects (harvestables, spawners) are capped per frame (start: 4 spawns) because
  `CreateObject` cost is unmeasured for small objects [inferred];
- priority = time-to-view (docs/324 §6.2), wake timers by due time, save flush unthrottled;
- throughput check: one lot with 20 plants x 3 sim-days = 60 daily steps of arithmetic + 20 EA evaluations [inferred:
  well under 2 ms]; the cap matters only for spawners.

## 6. Interplay

### 6.1 Far-Sim model (docs/324)

- Shared parts: viewer points, TTV priority, periodic pass, spread task, save flush, sidecar folder, and the **alarm
  dispatch hold** docs/324 §5.2 needs for T3 Sims' alarms (same hook on `AlarmManager.Simulate`, one owner table with
  Sim ids and lot ids). Build it once (P1).
- Order of promotion: lot first, then its Sims. Order of demotion: Sims first (to T3), then the lot.
- Gain overlap: on residential lots, reaction pulses run only while broadcasters hold Sims; with docs/324 T3 on,
  far ones mostly stop. Commercial lots pulse every pass whether or not a Sim is there (`ShouldSimulate`), so that
  part is this model's alone. §9 counts the residential overlap once.

### 6.2 Mods that tick objects (docs/328)

- NRaas StoryProgression and Overwatch read lot objects (harvest, cleanup) and mark alarms (Overwatch marks one-shot
  alarms to run in its own task every 15 sim-min, docs/318 [verified there]). Our hold sits at `AlarmManager.Simulate`
  (before any marking), as docs/324 §5.2 decided. A mod reading a parked lot's object (harvest, `HarvestEx.DoHarvest`,
  docs/328 §7.3 `harvestextras`) goes through the on-demand guard: the first read of a held object unparks its lot
  before the read (hook on the read site where one exists; else the lot's wake by the mod's own alarm on that lot).
- Rule (docs/328 resolution policy): a mod that ticks a parked lot's objects with its own timers (not EA's queue) is
  outside the hold; where it changes held state, the catch-up runs before its read (guard) or the class is removed
  from the allow-list while that mod is loaded (stand-down by assembly name, the `CompatResolve.cs` table pattern).
  Default: stand down per class, not per lot.
- Story progression (EA and NRaas) acts on Sims and households, not lot objects, except move-in / move-out (lot
  becomes household: rule 1 makes it H at once) and lot sales / Edit Town (flush first). With
  `-disablestoryprogression` off, the P0 run measures its object side.

### 6.3 Our existing fallbacks and throttles

- Unseen-Sim fallbacks and throttles (`autunseen`, unseen park D1, docs/243 / 322) act on Sims: unchanged.
- `deadrefsweep` and the viewer push (docs/330) are ours and get cheaper on their own; the viewer push's lot table
  (docs/329 `PushLots`) is this model's input, no second walk.
- `autoffbcast` (docs/208, off) moves broadcaster candidate sets to the worker for live lots; parked lots skip the
  pulse entirely, so the two do not overlap.
- `lotmgrcallbacks` (docs/611), `spoilbroadcast` (docs/615): EA bug fixes on the same classes; they stay and run on
  live lots and in catch-up (exact EA code paths keep their fixes).

## 7. Final split measurement (P0, design only, not queued)

The docs/329 split ran (§2.1). Four gaps remain, and closing them needs code beyond a small diag, so this doc
designs it and queues nothing:
1. **No-position owners:** `WorldLot` (20-28 ms/s) and `AlarmOneShot` (8-13) are global rows; their timers carry an
   owner (`Timer.ObjectRef`, `IAlarmOwner`) [verified field], which has a position. The world lot also pulses its
   lot-less broadcasters every pass (`ShouldSimulate`, broadcasters with no lot register on the world lot [verified]),
   so part of `WorldLot` is reaction pulses, each with a position.
2. **Lot sub-owners are a sample mix** (I-582-5): per-callback time inside a lot's alarm pass is not timed.
3. **Window:** 10 minutes cover less than one sim-day; daily bursts (plants ~05:00, neighbour chores) are missed.
4. **Story progression off** in the queue.

**Probe `[Diag] FarObjProbe`** (ts3fixes, default off; agent ~1.5-2 h; not built):
- hook around `AlarmManager.Simulate` (`Patch` + orig): before orig, read the due timers (read-only walk of the
  queue head, `Timer.CallBack.Method`, `ObjectRef`); time the orig call (one `Stopwatch` pair); split the measured
  time across the due timers by count (exact when one timer is due, which is the common case) [inferred share
  otherwise]; key = callback declaring type + method, band of `ObjectRef` (or of the lot centre), lot kind (household /
  residential / commercial / world). Also count `AlarmOneShot` tasks by the same key at creation (`InvokeYieldingAlarm`
  caller).
- "would park" census per lot per periodic pass: tier by §1.3, eligibility reasons (§4.1), held / wake timer counts,
  next wake due. Measurement only, no skip.
- `StateMachine` owner: the creating object of each `StateMachine` task (constructor caller class), band by it.
- dump every 60 s into ts3native.log through the existing TaskSeam writer (`farobj:` lines); report extension
  `nonsim-split-report.ts --farobj`.

**Queue when built** (`far-object-split-<mmdd>.json`, Bin state `apex`, same saves and seed as nonsim-split-1122):

| Job | What | Pass |
|---|---|---|
| `bp-farobj-split-smoke` | 3 min, all probes, stops the queue on fail | version, `farobj:` dump with keys and bands, 0 script errors |
| `bp-` / `ip-` / `sv-farobj-split` | 10 min seeded, `[UnseenProbe] Bands=150,200,450,1000`, TaskSeam + NonSimSplit + FarObjProbe | same; attribution, not timing |
| `bp-` / `sv-farobj-day` | 25 min at speed 3 across 05:00 (one full sim-day), story progression ON | daily burst rows present; `would park` census |

Placement: after every chain listed by `node tools/harness/track.ts status` (empty at 2026-11-23 06:16 PHT), waiter
without the `chain-` prefix, never preempting. Est ~90 min of game time. Correctness only, no timing.

## 8. 4x and streamed worlds

- Lot count grows ~4x with area (BP 83, IP 120 lots in the run [measured]); today every far lot runs its alarm pass and
  its object alarms, so the class-b far rows grow with it [inferred: ~linear]. With parking, live lots are those near
  the viewers, the household's and those with EA-owned Sims; the cost stops following the lot count.
- Keys are lot id and object id; radii are metres from the viewers; the lot table grows with the lot count (docs/329,
  no cap). No fixed tables.
- A parked lot is the natural page-out candidate of docs/320 §7.5 (quiesced: no Sim, no route, no alarm holding an
  object, which are §4.1's rules). Page-out = park + serialize; page-in = deserialize + catch-up. The catch-up handlers
  are the "fast-forward on page-in" a streamed world needs.
- Needs docs/321 lane A (lot load / unload hub, `lotstream.cpp`) for streamed lots: a lot that streams in while
  parked state exists runs its catch-up first.
- Sidecar `<Save>.farobj.json` shares the `<Save>.lw/` folder on a streamed world.

## 9. Gain estimates [inferred]

| | BP | IP | SV | Basis |
|---|---:|---:|---:|---|
| measured far class b, household excluded | 27.7 | 33.9 | 11.8 | §2.1 [measured] |
| + far share of no-position rows (`WorldLot` + `AlarmOneShot` + `OneShotFunction`, minus Sims' alarms) at 30-60% | 11.6-23.2 | 11.8-23.6 | 11.9-23.8 | [inferred]; P0 measures |
| **ceiling** | **39-51** | **46-58** | **24-36** | |
| of which reaction pulses (residential part overlaps docs/324) | 19.4 | 18.7 | 5.9 | counted once: whichever model lands first |
| exclusions (wake timers, lots with EA-owned Sims, own-thread objects) and catch-up cost | -20 to -50% | | | P0 census |
| **realised** | **~20-40** | **~23-46** | **~12-29** | 2-5% of the sim thread |
| hitch | daily alarm burst flattened to near lots | | | docs/320 §2 row 7 (956 ms worst) |

Catch-up cost: arithmetic per missed period plus EA callbacks for spawners and harvests, spread at 2 ms per frame; at
a few unparks per minute, < 1 ms/s [inferred]. Memory: none (no object removed). On a 4x world the removable part
scales with the far lots, so the gain grows ~4x while the cost stays near-only [inferred].

## 10. Phased plan and tests

Agent wall-clock time (CLAUDE.md effort rule); game runs separate. Every switch default off, household exemption in
code, one repro per behaviour (AGENTS.md).

| Phase | Work | Agent time | Game runs |
|---|---|---|---|
| P0 | `[Diag] FarObjProbe` (§7) + report; static census of every `AddAlarm*` callback on lot managers in the shipped packs (allow-list candidates: class, method, side effects, persisted or not); NRaas / top-100 mods census of object ticks (docs/328 matrix) | ~2-3 h | smoke + 3 x 10 min + 2 x 25 min (§7) |
| P1 | Shared hold hook on `AlarmManager.Simulate` with docs/324 (lot skip + dispatch hold table), park / wake / owner flag, periodic pass, eligibility, save flush, sidecar; **shadow mode** (`farobjlot` with `Shadow=1`: census and would-park only, nothing skipped) | ~3-4 h | 1 correctness + shadow 3 x 10 min |
| P2 | Catch-up handlers for the P0 top classes: plants (seeded replay), spawners, harvest replay, fishing spots, puddles, fish tanks, fire-once list; spread task; seen-in-view guard | ~3-5 h | repros 1-9 |
| P3 | **Shadow calibration** (docs/326 #9): park in shadow, let EA run, compare the handler's catch-up against EA's real state at unpark per class (growth stage, water, spawned count, dirt) over 2 sim-days | ~1-2 h | 2 x 25 min (BP, IP) |
| P4 | Timing: in-load A/B, `farobjlot` off / on, BP / IP / SV, docs/324 off in both arms; then with docs/324 T3 on in both arms (overlap) | ~30 min | smoke + 3 x 2 arms x 10 min; + 2 arms x 25 min day run |
| P5 | `farobjworld`: dispatch hold for lot-less objects on `AlarmManager.Global` by `ObjectRef` band | ~2-3 h | 3 repros + 1 timing pair |
| P6 | Streamed-world hand-off: park as page-out precondition, catch-up on page-in (with docs/320 §7.5 work and docs/321 lane A) | ~1-2 h | 4x world proof (`tools/world-gen.ts`), 3 jobs |
| **Total** | | **~13-20 h** | **~20 jobs** (+ P4 timing on a quiet machine) |

**Correctness repros** (each a `tools/harness/repros.json` entry with off / on arms, rewind on):

1. `farobj-household-never`: 10-min soak, household spread over town (home, work, a community lot, a friend's lot);
   counter `parkedHousehold` = 0; every lot with a household Sim or route destination stays L1.
2. `farobj-pan-promote`: camera pans to a parked lot with plants mid-growth; catch-up done before the lot enters the
   frustum, `catchupInView` = 0, growth stage equals the shadow prediction.
3. `farobj-save-parked`: save with parked lots, reload with the switch off; .sims3 holds only EA state (save hash of
   EA fields vs an off-arm save at the same sim time within tolerance), 0 script errors (save matrix).
4. `farobj-travel`: household travels to a parked community lot; the lot unparks before arrival, objects in their
   caught-up state.
5. `farobj-harvest`: a far NPC garden parked for 3 sim-days, then the household visits and harvests; harvestables
   exist, counts within EA's range, no duplicates, fade alarms correct.
6. `farobj-spawner`: a parked lot with gem / insect spawners for 2 sim-days; spawned count <= `MaxSpawnCapacity`,
   distribution vs the off arm over 5 runs.
7. `farobj-spoil`: food left on a far lot's counter, lot parked past its spoil time; on unpark the food is spoiled
   (or as the off arm), flies / disgust broadcaster per EA (and `spoilbroadcast` fix).
8. `farobj-fire-never-parked`: (a) a lit fireplace on a far NPC lot: the lot stays L1 (catch-fire check never held);
   (b) a fire forced on a lot in a fire emergency (agent action, `FireManager.AddFire` with off-home-lot allowed): the
   lot never parks while it burns and the firefighter situation runs as in the off arm.
9. `farobj-wake-timer`: a not-allow-listed lot alarm (e.g. opportunity activation) due on a parked lot fires at its
   real time (log time vs the off arm), lot unparked `WakeLeadMin` before.
10. `farobj-farsim-order`: with docs/324 T3 on, a far NPC promoted onto its parked home lot: lot unparks first,
    `ownerConflict` = 0.
11. `farobj-nraas`: Overwatch + StoryProgression installed; a mod harvest on a parked lot unparks it before the read;
    no double catch-up.
12. `farobj-crash-parked`: kill the game while lots are parked (harness kill), reload with the switch on and off; the
    sidecar runs the catch-up (on) or EA fires once (off), 0 script errors.

**Timing:** in-load A/B (`profile.ab`), 10 min per arm, Bin state `apex`, docs/322 band probe and NonSimSplit on to read
the per-class rows per arm; ABBA order; judge by sim ms/s by band, hitch p99 / p99.9 / max, sim it/s; **needs quiet
machine**. queue.ts runs the measurement smoke first. No timing before P3 shadow calibration passes.

## 11. Open questions for Rodney (each with a recommendation)

1. **Park radius 200 m (lots) vs docs/324's 450 m (Sims).** Recommend 200 m: a lot with EA-owned Sims never parks
   anyway, and catch-up is an out-of-view state write. Shadow (P3) can raise it per world.
2. **Fidelity of catch-up: seeded replay vs exact EA replay.** EA's own rolls use the shared game RNG, so no catch-up
   can match an unparked run draw for draw (and vanilla is not draw-for-draw repeatable either). Recommend seeded
   replay (repeatable per save) for arithmetic classes, EA callback replay for spawns; judge by distributions in P3.
3. **World-lot objects (P5).** Recommend after P4: the lot-level gain is measurable alone, and P5 shares the risky
   dispatch hook with docs/324 T3, which should land first.
4. **Mods that tick held classes.** Recommend stand-down per class per mod (remove the class from the allow-list
   while that assembly is loaded) over waking lots on every mod read; log one line per stand-down.
5. **Build the P0 probe now or wait for docs/324 P1?** Recommend now (~2 h, measurement only): it decides whether the
   no-position rows (~40 ms/s) are far objects or Sims, which sets this model's priority against docs/324.
6. **Ship order.** Recommend: docs/330 loop fixes (ours, no model) first, docs/324 T3 second (bigger gain, removes the
   reaction-pulse overlap), this model third. Its main payoff is 4x / streamed worlds and daily-burst hitches.

## 12. docs/51 entries

Written in docs/51 §585 (I-585-1 .. I-585-6).

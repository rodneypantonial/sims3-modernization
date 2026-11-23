# 333. Our two background loops on unbounded worlds: cost now, scaling, off-thread value (2026-11-23)

Rodney (2026-11-23): "what's the total cost now and how large will that grow if we have unbounded worlds? If we do move it off
thread, will that help us later on unbounded worlds? We investigate first." Investigation only: no build, no game run, no queue.

Subject: the ts3fixes dead-reference sweep (`DeadRefs.cs`, sub-switch `deadrefcadence`) and the viewer push (`UnseenViewers.cs`
`ViewerPushLoop`, sub-switch `viewerpushdelta`), both default ON. Sources: docs/330 (branch `feature/ts3fixes-loop-cost-1122`,
§8.2 timing 2026-11-23, build `-1122d`), the per-slice counters in that lane's
`probe-out/profile/ts3fixes-loop-cost-time-1122-2026-11-23-{bp,ip-...-retry,sv}-loopcost-ab-ab-fixes.jsonl` (slices 2-3 = on, 1 and
4 = off, 300 s each), docs/324 (far-Sim model, branch `feature/far-sim-model-1122`), docs/331 (far-object model, branch
`feature/far-object-model-1123`), docs/332 (packages, branch `feature/unbounded-packages-1123`), docs/121 / 122 / 125 and
`docs/data/ic-safety.csv` for the native side. Ledger §587.

Tags: **[verified]** read in our source, the decompiled scripts, our native source or the IC safety table; **[measured]** the
2026-11-23 timing run (one 25-min load per world, ~10 min per arm); **[inferred]** arithmetic or reasoning on those, to confirm
(docs/51 §587).

## 0. Short answer

- **Now (ON):** 11.9 / 14.4 / 15.6 ms/s (BP / IP / SV) [measured]: sweep 8.2 / 11.0 / 11.4, viewer push 3.6 / 3.4 / 4.2. The
  sweep is one ~47-50 ms pass per sim hour, spread in ~26 slices; at the harness speed that is 0.18-0.23 passes/s. Four fifths of
  a pass is the object step (phase 10, 3.65 us per world object). Worst slice 10.4-13.2 ms; viewer wake max 0.9-1.0 ms
  [measured].
- **Scaling with today's code (a):** nearly everything is linear in the whole world. Per pass ~62 ms x content factor, viewer
  push linear in `LotManager.Actors`. **4x: ~56 / 63 / 71 ms/s, 10x: ~139 / 155 / 175 ms/s** [inferred]. The unsliced phase
  gathers (world snapshot plus type filters, ~6 ms today) grow into a ~60 ms atomic slice at 10x, i.e. a once-per-sim-hour hitch.
- **With parking (b):** the docs/331 parked lots keep their objects in the world, and the docs/324 T3 Sims keep theirs. So the
  models alone do **not** bound these loops. They are bounded only when the loops skip parked lots and model-owned Sims (or
  when streaming / T4 removes the objects). Then: **4x ~10 / 10 / 13, 10x ~17 / 18 / 21 ms/s** [inferred]. What remains
  linear is the description phases (all SimDescriptions persist).
- **Off-thread:** low value for both loops. The world object list (`Query_GetObjects` `0x749630`) and the destroyed test
  (`Simulator_GetTaskImpl` `0x76CA60`) are sim-thread-only (PROXY, unlocked reads) [verified ic-safety.csv]. The holders are
  managed lists that the sim thread mutates. A worker would still leave the snapshot, the description phases and the apply on
  the sim thread: ~2.2 ms/s now, ~9 at 4x, ~22 at 10x (SV), with a ~35 ms atomic snapshot at 10x [inferred]. Bounding the live
  set plus incremental (change-keyed) bookkeeping does better at every size, with no worker.
- **Order:** LC-1 one-pass partition (exact, ~1.5-2 ms/s now) -> LC-2 measure the per-item split and the worst slice -> LC-3
  static holder-write census -> LC-4 viewer push without Actors walks -> LC-5 change-keyed object step -> LC-6 far-model hooks
  (after FO-4 / FS T3) -> LC-7 description phases keyed by event (§6).

## 1. Cost now (ON, 2026-11-23 timing, in-load ABBA) [measured unless marked]

### 1.1 Per loop and per phase (ms/s, on arm)

| | BP | IP | SV |
|---|---:|---:|---:|
| **ours total** | **11.87** | **14.41** | **15.56** |
| deadrefsweep | 8.23 | 11.04 | 11.41 |
| - p10 merged object step (use lists, owner, ObjectDisposed handlers, cooking) | 5.52 | 7.66 | 7.94 |
| - Sim group p4, p5, p7-p9, p13, p15 | 2.38 | 2.97 | 3.04 |
| - description group p1-p3, p6 | 0.32 | 0.29 | 0.35 |
| viewer push | 3.64 | 3.38 | 4.15 |
| off arm, for reference: ours / sweep / push | 26.96 / 17.70 / 9.26 | 29.88 / 22.48 / 7.39 | 37.06 / 27.53 / 9.53 |

Source: `loopcost-report.ts` output in `probe-out/queue/chain-ts3fixes-loop-cost-time-1122-report.txt`, and docs/330 §8.2.

### 1.2 The pass: cost per sim hour against its spread ms/s

| | BP | IP | SV |
|---|---:|---:|---:|
| passes per real s (harness speed) | 0.177 | 0.222 | 0.230 |
| sim hour = real s | 5.7 | 4.5 | 4.3 |
| **ms per pass (= per sim hour)**, on / off | **46.6** / 101.0 | **49.8** / 101.9 | **49.6** / 120.3 |
| slices per pass, on / off | 25.1 / 54.9 | 27.0 / 54.8 | 26.6 / 63.4 |
| object walks per pass (event-gated, `kSimDestroyed`) | 0.78 | 0.88 | 0.83 |
| Sim-group runs per pass | 0.79 | 0.89 | 0.85 |
| description-group runs per pass | 0.35 | 0.32 | 0.35 |

- The pass is not an hourly spike. Its ~47-50 ms are spread at ~2 ms per slice, one slice per `Simulator.Sleep(0)`, and the
  ms/s is ms per pass x passes per second. At normal game speed (about 1 sim hour per 60 real s) the same pass would cost about
  0.8 ms/s [inferred: the pass is driven by sim time, `AddAlarmRepeating(1, Hours)`, DeadRefs.cs `StartDeadRefSweep`].
- **Pre-save pass** (`DeadRefSavePass`, called from `DisposeSpread.cs` before each save): relationship keys, aging states and
  alarm owners only. One sample: BP 581 us, nothing removed (`bp-deadrefs-check-cadence`, correctness run 2026-11-22)
  [measured, 1 sample]. No save happened in the timing run (`deadrefsweep_max_save_us` 0). It is linear in relationship keys,
  aging states and global alarm owners [verified source].

### 1.3 Hitch contribution

- Longest sweep slice (lifetime max over the load, the on arms included): 13.2 / 11.3 / 10.4 ms. BP and IP reached their max in
  an on slice; SV reached it in the warm-up slice, which ran with the switches on [measured, `deadrefsweep_max_slice_us`
  deltas]. The 2 ms budget is checked only between items, and each phase's **gather** (the snapshot, the type filters, the
  description lists) runs unsliced inside its first slice. The p5 gather (snapshot plus `Sim` filter, ~6 ms mean) is therefore
  the likely worst slice [inferred, I-587-3].
- Longest viewer-push wake: 1.02 / 0.90 / 0.87 ms [measured].
- Inside the IP >= 300 ms iterations: DeadRefSweepRun 2-3.4 ms, in off and on arms alike; ViewerPush never [measured, docs/330 §8.4].
  Both loops are a minor hitch source at 1x.

## 2. Per-item costs and what each phase grows with

On arm, ms divided by items or runs [measured]; the "grows with" column is from the source [verified DeadRefs.cs, UnseenViewers.cs].

| Phase | Items per run (BP / IP / SV) | Cost | Grows with |
|---|---|---|---|
| p10 object step | 10,915 / 10,784 / 11,452 objects | **3.65 us per object** (all three worlds) | every world object (`GetObjects<GameObject>`), x object-walk rate (one walk per pass with a `kSimDestroyed` event: grows with Sim churn) |
| world snapshot + type filters (gathers of p5, p6, p7, p8, p9) | over the same ~11k objects | ~2.6-2.8 ms per managed filter pass (~0.25 us per object), and ~6 ms for p5 (snapshot plus `Sim` filter) | world objects; 5 filter passes per Sim-group run |
| p4 household descriptions | 266 / 235 / 223 | 7.0 us | every SimDescription (`Household.EverySimDescription`) |
| p5, p13, p15 Sims | 97 / 66 / 81 | ~2 us per Sim (p13, p15); p5 is gather-dominated | instantiated Sims |
| p7 vehicles, p8 horseshoe, p9 darts | 61 / 37 / 26; 0; 0-7 | gather-dominated (the 2.6 ms filter) | objects of that type, but the filter cost follows all objects |
| p1 relationship keys | 220 / 193 / 204 | 4.1-5.8 us | relationship keys = descriptions with relationships; event-gated (disposals) plus a 4 h floor |
| p2, p3 aging states, alarm owners | 0 gone | 0.14-0.43 ms per run (a scan of all states / the alarm index) | descriptions, global alarm owners |
| viewer push, per wake | household <= 32, plus `LotManager.Actors` 1 walk in 4 | **~21 us + 0.74 us x Actors** per wake (fit over the three worlds; ~2.9 us per actor walked); 41-52 wakes/s | `LotManager.Actors` (every instantiated Sim); walks every wake while any NPC ride is in progress |

- Measured off-arm typed queries confirm the gather cost: `Objects<HorseshoeCourt>` returns 0 items and still costs ~3.1 ms per
  run (one native walk), and the managed `is` filter over the snapshot costs ~2.7 ms [measured, p8 off vs on]. A managed filter
  pass is about as dear as a native world walk, so the five filters per Sim-group run (~13 ms) are a cheap exact cut (LC-1)
  [inferred].
- Viewer fit: on-arm us/wake against Actors per walk, BP (91.9, 88.9), IP (65.4, 69.4), SV (81.4, 80.3). The slope is 0.74 us
  per actor per wake at 1 walk in 4 wakes, the intercept 21 us. The off arm (a walk every wake) has a slope of ~2.7 us per actor
  [measured points, inferred fit].

## 3. Projection at 2x, 4x, 10x the world content

Model [inferred, I-587-1]: content factor k multiplies objects, Sims, descriptions and Actors. At k >= 2, Sim churn is assumed to
make the object walk, the Sim group and the description group run on every pass. Pass rate stays at the measured harness rate;
if a bigger world runs the sim slower, ms/s falls but ms per sim hour stays. At 1x the model gives 8.25 / 11.05 / 11.41 ms/s for
the sweep against the measured 8.23 / 11.04 / 11.41.

### 3.1 (a) Today's code

| | 1x (measured) | 2x | 4x | 10x |
|---|---:|---:|---:|---:|
| BP sweep / push / total ms/s | 8.2 / 3.6 / **11.9** | 22.0 / 6.4 / **28.4** | 44.0 / 11.9 / **56** | 110 / 28.5 / **139** |
| IP | 11.0 / 3.4 / **14.4** | 26.1 / 5.7 / **31.9** | 52.3 / 10.4 / **63** | 131 / 24.5 / **155** |
| SV | 11.4 / 4.2 / **15.6** | 28.6 / 7.3 / **35.9** | 57.2 / 13.5 / **71** | 143 / 32.1 / **175** |
| ms per pass (sim hour), SV | 49.6 | 124 | 249 | 621 |
| worst slice: unsliced p5 gather, SV [inferred] | ~6 (max 10-13) | ~12 | ~25 | ~60 |
| push with an NPC ride always in progress (walk every wake), SV | - | 25.5 | 49.9 | 123 |

On a 10x world, NPC horse rides are likely in progress most of the time, so the push degrades toward its walk-every-wake row
[inferred]. **Everything above is linear in the whole world.** Not one phase is bounded by what is near the player.

### 3.2 (b) With the far-object (docs/331) and far-Sim (docs/324) models

What the models change by themselves [verified in the design docs]:
- docs/331 §6.1: parking changes nothing in EA's state; parked objects stay in the world, so `GetObjects<GameObject>` and the
  object step still see them.
- docs/324 §5.2 and §7: a T3 Sim keeps its object and stays in `LotManager.Actors` (the doc lists our hourly sweeps as T3
  residual). Only T4 / streamed page-out removes Sim objects. T4 demotion goes through `Sim.Destroy`, which fires
  `kSimDestroyed` and so asks for one more object walk.
- SimDescriptions persist in every tier, so p1-p4 stay linear in the world population.

**(b0) models on, loops unchanged:** same as (a). The objects stay; T4 adds `kSimDestroyed` events.

**(b1) the loops skip parked lots and model-owned Sims, or streaming / T4 removes them:** near share of objects q = 0.3 at 1x
[inferred: household lot + L1 / L2 lots]. The near set stays constant in absolute size as the world grows. Viewer Actors =
household + T1 / T2 Sims (docs/324 §1.3 bands: 35 / 22 / 87% of NPCs inside 400 m).

| | 2x | 4x | 10x |
|---|---:|---:|---:|
| BP sweep / push / total ms/s | 5.3 / 1.8 / **7.2** | 7.7 / 1.8 / **9.6** | 15.0 / 1.8 / **16.8** |
| IP | 6.1 / 1.6 / **7.6** | 8.6 / 1.6 / **10.1** | 16.1 / 1.6 / **17.6** |
| SV | 6.6 / 3.8 / **10.4** | 9.3 / 3.8 / **13.1** | 17.5 / 3.8 / **21.3** |
| ms per pass, SV | 29 | 41 | 76 |

Bounded by the near set in (b1): the object step, the gathers and filters (only if they come from per-lot lists, LC-6), and the
viewer Actors walk. Still linear in the world: p4 household descriptions (7 us x every description, each Sim-group run), p1-p3
(relationship keys, aging states, alarm index; event-gated), the pre-save pass, and the native snapshot if it stays a world
query. At 10x, about 75% of the remaining sweep cost is the description phases, which LC-7 addresses.

**(c) change-keyed bookkeeping (no full walks; LC-5, LC-7):** each pass touches the holders of the Sims destroyed and the
descriptions disposed since the last pass, plus the parked lots that are due at promotion or save. That is ~1-3 ms/s at any
size, plus a 24 h full-walk floor spread over ~a day of passes, plus the push at ~1 ms/s (LC-4) [inferred, I-587-4].

## 4. Off-thread value per phase

What the reads are and whether a worker may make them:

| Part | Reads | Off the sim thread? |
|---|---|---|
| world snapshot (`Queries.GetObjects<T>`) | `Query_GetObjects` `0x749630` -> host `0xD798F0`, walks the host per-class object maps `+0x1658` / `+0x1678` and allocates a managed array | **no**: ic-safety.csv verdict PROXY (sync), "unlocked read of sim-mutated state", allocates (needs GC thread registration, docs/30) [verified table; docs/121] |
| destroyed test (`HasBeenDestroyed` = `Simulator.GetProxy`) | `Simulator_GetTaskImpl` `0x76CA60` -> host vtable `+0x18` `0xD74240`, proxy hash map | **no**: PROXY (sync), unlocked [verified table; docs/122 IC table] |
| use lists, reference lists, owner component, ObjectDisposed invocation lists, cooking handlers (p10) | managed fields (`List<T>`, delegates) that the sim thread grows and shrinks | only from a managed worker inside a consistent window: the `[AutShadow]` Satb barrier window (docs/206 option 2b) or a sim-paused span. A free-running read races `List<T>` resizes [inferred] |
| relationship keys, aging states, alarm index (p1-p3), `Household.EverySimDescription` (p4) | managed `Dictionary` / `List` mutated by the sim thread | same as above; a concurrent `Dictionary` read during an insert can loop or throw [inferred] |
| re-check and apply (EA `Remove*`, `RelRemoveKey`, owner relink) | writes game state through EA methods | **sim thread only** (writes, events) |
| viewer push: household positions | `Sim.Position` -> native transform | the native side can already read a position from an object id: ts3native `unseen.cpp` resolves objects by id (`0x939560`) and reads the transform position (`0x959000`) [verified our source]. That runs on the sim thread at the consumers, so it needs no worker |
| viewer push: ride test | managed `Posture`, `CurrentInteraction` | managed worker only; not worth it, see LC-4 |

Remaining sim-thread cost with a worker doing every scan (sweep, SV) [inferred, I-587-2]: snapshot ~3-3.5 ms x k per pass,
description phases ~4.5 ms x k (if not moved) and apply ~0. That is **~2.2 ms/s at 1x, ~9 at 4x, ~22 at 10x**, with an atomic
snapshot of ~35 ms at 10x. Add the cost of the worker itself: a Satb window, GC registration, and a copy of the object list into
the worker, all new risk on the sim-thread hot path. Viewer push: worker saving < 3 ms/s at 1x; LC-4 removes the same walk on
the sim thread.

**Verdict: off-threading these loops is not worth building.**
- Today the full-walk loops cost 12-16 ms/s. The sim-thread residue of an off-thread version (snapshot, apply, the
  description phases) is still linear in the world.
- Once the loops follow the near set (b1) or the change (c), the total is 7-21 ms/s at 2x-10x with no worker, and it shrinks
  toward ~2-4 ms/s once the description phases are keyed by event. At that point a worker has nothing left worth moving.
- For unbounded worlds the better path is region / lot-keyed and incremental bookkeeping. Off-threading would only move a
  cost that the bookkeeping removes. This fits the offload goal (docs/23 #17): move what is left after the work stops scaling
  with the world, and nothing of this is left.

## 5. Open facts

1. Split of the 3.65 us per object: `HasBeenDestroyed` icall vs `UseListGone` (up to 3 lists) vs owner vs handler list (LC-2).
2. Which slice is the 10-13 ms max: the p5 gather, a big phase-1 relationship dictionary, or a GC pause inside a slice (LC-2).
3. Holder write sites, i.e. whether a Sim -> objects reverse index can be kept by hooks: `mActorsUsingMe`, `mReferenceList`,
   routing references, owner component fields, `ObjectDisposed` adds (LC-3). docs/575 lists 243 readers of `mActorsUsingMe`.
   Writers are not yet counted.
4. Cross-lot holders: can a destroyed Sim's refs sit on a lot it never visited (inventory moves, owner of a bought object,
   relationship handlers on a lot's objects)? This decides between a per-lot dirty set and the reverse index (LC-3).
5. Ride start sites for the push: `BeingRiddenPosture` is created at one site (`RidingPosture.cs:458`) and set through the
   `Sim.Posture` setter (`Sim.cs:46385`) [verified decompiled]. Are there other `mPosture` writers, and is there a hookable
   entry for the `Mount` / `Dismount` / `BeingDismounted` interactions (LC-3 / LC-4)?
6. Near-object share q at 1x (0.3 assumed) and Actors per band: FO-1 / ME-1 counters (docs/332) can give them.
7. Scale proof needs the purpose-built test world (docs/332 WS-0; no large-world tests until then). Until it exists, the only
   check is the per-item linearity across BP / IP / SV (3.65 us per object in all three) [measured].

## 6. Packages (docs/332 format; agent minutes + game runs)

| ID | Goal | Inputs | Outputs | Done check | Dep | Kind | Est | HH |
|---|---|---|---|---|---|---|---|---|
| LC-1 | One partition pass of the snapshot: `Sim`, `Fish`, vehicles, horseshoe, darts in one loop (sliced every 8 items), instead of 5 `DrOfType` filters; same items, same order per type | DeadRefs.cs, docs/330 §2 | ts3fixes build on the loop-cost lane, `deadrefcadence` unchanged | selftest (partition = 5 filters on synthetic lists); next loop-cost timing shows p5+p7-p9 per run from ~14 to ~4-6 ms; correctness rows of docs/330 §6 PASS | docs/330 merged | build + game-run | 30 + 1 correctness + folds into the next timing | R (same items) |
| LC-2 | Measure: per-part us of the object step (destroyed test, use lists, owner, handlers) on a 1-in-64 sample, longest slice per phase, gather ms per phase | DeadRefs.cs counters 1543-1584 | 3 new counter groups (reserve slots), report columns in `loopcost-report.ts` | report self-check; a 10-min BP smoke row shows them | LC-1 | build + game-run | 40 + 1 smoke | R |
| LC-3 | Static census: writers of every p10 holder field and of `mPosture`; cross-lot holder cases; `Mount` / `Dismount` entry points | decompiled Sims3GameplaySystems / Objects | table in this doc §7 (new), docs/51 §587 entries | each writer site listed with file:line; verdict reverse index vs per-lot dirty | - | static | 45-60 | R |
| LC-4 | Viewer push without Actors walks: ride set from posture / interaction-start hooks; ts3native reads household positions by id at its consumers (`0x939560` + `0x959000`, as `unseen.cpp`), managed side sends ids on membership change | LC-3 items 5, `UnseenViewers.cs`, ts3native unseen*.cpp | ts3fixes + ts3native builds behind a new sub-switch (default off until measured) | selftest; correctness: held table equals the walk-every-wake table on the 3 worlds (shadow compare), `utViewerBad` 0; timing push ms/s from 3.4-4.2 to <= ~1.5 | LC-3 | build + game-run | 60 + 3 correctness + 3 timing | H (household positions every consumer read; unknown = household) |
| LC-5 | Change-keyed object step: hold the Sims destroyed and descriptions disposed since the last pass; test holders against that set (no icall per listed Sim); full walk only at load, at `sweep`, and on a 24 h floor spread over passes; reverse index or per-lot dirty per LC-3 | LC-2, LC-3 | ts3fixes build, sub-switch `deadrefdelta` (default off) | the eight docs/330 deadref repros PASS in delta mode; shadow compare: delta finds = full-walk finds over 3 x 10 min; p10 ms/s < 1 | LC-2, LC-3 | build + game-run | 60 + 8 correctness + 3 timing | R (same removals; household descriptions as today) |
| LC-6 | Far-model hooks: skip objects on parked lots and model-owned Sims; parked lots get the object step at promotion (materialisation) and in a spread pre-save pass only when dirty since park; per-lot object lists (`Query_GetObjectsOnLot` / our lot table) instead of the world snapshot | docs/331 FO-4, docs/324 FS (T3 owner flag) | ts3fixes build | repro: a Sim destroyed while its owned object's lot is parked is cleaned at promotion and before save; `parkedHousehold` 0 | FO-4, FS T3, LC-5 | build + game-run | 45 + 2 correctness | H (household lots never park; unknown scope = live) |
| LC-7 | Description phases keyed by event: p4 visits only descriptions that reference a disposed one (reverse lookups from LC-3) and p1-p3 stay event-gated; full scan at load and on the 4 h floor | LC-3 | ts3fixes build | deadref repros PASS; p1-p4 ms/s ~0 between events | LC-3 | build + game-run | 45 + 2 correctness | R |

Order: LC-1 (exact, cheap, now) -> LC-2 and LC-3 in parallel -> LC-4 and LC-5 -> LC-7 -> LC-6 once the far models have their
owner flags. Game time: ~3 h of correctness and timing spread over the existing loop-cost queues; nothing needs a large world
before WS-0.

## 7. Static census (LC-3, to fill)

Empty until LC-3 runs.

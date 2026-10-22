# 161. Hitch baseline: what players notice, per world, and what leads it

Written 2026-10-22. **Data only (existing captures 2026-10-20..22), no game run.** Target = hitches a player notices (one Simulate iteration of 300 ms or more, and the 1 s+ freezes), not iterations per second. This ranking picks the weekend work.

## 1. Tool: `tools/harness/hitch-ab.ts`

- `node tools/harness/hitch-ab.ts <tag or prefix> ...`: per run and arm: iterations, minutes, p99, p99.9, max, counts of iterations >= 100/300/500/1000/2000 ms and the same per 10 min. Arms: an `--ab` run gives `on` / `off` (profile-compare.mjs rules: warm-up slice out, 15 s after each switch out, a last slice under half length out); any other run gives `all` (first 60 s out: load). Pairs: `<base>-offfirst` + `<base>-onfirst` = both orders (pair means, on - off with %); `<base>-off[-N]` + `<base>-on[-N]` = two loads. Runs whose profiler stopped early (< 80% of its seconds rows) are listed and left out.
- p99 / p99.9 use the **total** iteration count (`iters` in `-seconds.csv`): `-hitches.jsonl` holds only iterations >= 50 ms (profile-world.ts starts the profiler with `hitchMs 50`). When the rank falls below the slowest recorded iterations the value prints as `<50` (bounded, not measured). In play runs p99 is usually 50-110 ms and p99.9 100-250 ms; in quiet SV crowd runs p99 is `<50`.
- `--pool <label> [--wh worst-hitches.json] [--arms off,all]`: one row with those arms of every given run pooled; with `--wh`, iterations worst-hitches.ts classes as a harness step (repro step, save) are dropped (only those >= its `--min` are known).
- `--causes [--wh ...] [--arms off,all]`: ranking of >= 300 / >= 1000 ms iterations by the work that leads them (§3).
- `--self-check`: fixture (split, bounded percentiles, slices, causes, plan match) and the real run `clean-night-0.2.0-2026-10-21-bp-fb-play-onfirst` when `TS3_REPO` points at the data. Queue result notes can import `hitchReport(tags)`, `poolReport`, `causeReport`, `armStats`.
- `worst-hitches.ts --json` now also writes `roots` (task root per managed sample, taken before the 12-frame cut).

## 2. Baseline per world (release-default-like, v0.1.4 ini)

Set (all with the master/v0.1.4 ini, every v0.2.0 candidate off): `release-vs-baseline*` `-rel-N` runs (whole run), `release-validate-2026-10-20-*-rel-play`, `freeze-data-2026-10-20-*-frz-play`, and the **off arms** of `clean-night-0.2.0` A/Bs (fb, slotro, spreads, unseen, ut). Crowd/route-bits: `release-validate` and `freeze-data` `big-crowd` / `route-bits` repros, the `-off` load of `clean-night-0.2.0-*-fb-crowd` / `-fb-routebits`, off arms of `*-ut-crowd` / `*-unseen-crowd`. IP has no crowd/route-bits repro in this window. Daytime A/Bs (fbfix-ab, routesrc-ab, unseen-*) are left out: other defaults or a noisy machine.

| World / set | runs | iterations | min | p99 ms | p99.9 ms | max ms | >= 100 | >= 300 | >= 500 | >= 1000 | >= 2000 | per 10 min (100/300/500/1000/2000) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| BP play | 16 | 274,071 | 90.9 | 85 | 150 | 1,985 | 1,622 | 43 | 3 | 2 | 0 | 178.4 / 4.7 / 0.3 / 0.2 / 0.0 |
| BP crowd/route-bits | 9 | 365,426 | 41.8 | 54 | 111 | 362 | 515 | 10 | 0 | 0 | 0 | 123.2 / 2.4 / 0.0 / 0.0 / 0.0 |
| IP play | 11 | 214,651 | 55.3 | 112 | 252 | 10,106 | 2,868 | 120 | 13 | 3 | 2 | 518.8 / 21.7 / 2.4 / 0.5 / 0.4 |
| SV play | 13 | 421,613 | 73.7 | 52 | 118 | 2,518 | 707 | 42 | 12 | 5 | 1 | 96.0 / 5.7 / 1.6 / 0.7 / 0.1 |
| SV crowd/route-bits | 5 | 288,347 | 30.4 | <50 | 98 | 7,394 | 262 | 24 | 7 | 5 | 2 | 86.3 / 7.9 / 2.3 / 1.6 / 0.7 |

Harness-step iterations >= 300 ms dropped (8, all crowd/route-bits). Reading [verified, data]: IP plays worst by count (21.7 hitches >= 300 ms per 10 min, 4-5x BP/SV); SV crowds have the worst freezes (1.6 per 10 min >= 1 s, 0.7 >= 2 s, max 7.4 s); BP is mostly 100-300 ms texture (178 >= 100 ms per 10 min) with rare 1-2 s freezes.

Command: `poolReport` per set over `probe-out/profile` with `--wh` from `worst-hitches.ts --min 300 --since 2026-10-20 --json` (the run list is the set above).

## 3. Causes of >= 300 / >= 1000 ms iterations (same set, 292 profiled minutes)

Each iteration goes to the largest of its disjoint shares (`causeOf` in hitch-ab.ts): sim-thread route plans (`route` minus the plan's wait for the job), route-job waits (`rtLock + rtOtherLock + rtJob + rtPlanWait`, named by `rtMaxKey`), GC (`gcMark + fin`), script (TaskObjects + ThreadedObjects + one-shot - nested route and waits), locomotion, animation, other (untimed). Sync plans get their reason from the run's `*-ts3native.log` `sync plan N ms, IC X, reason R` line of the closest length (within max(10 ms, 10%)): the log has no time stamp, so the match is by duration [inferred]; runs without `LogFallbackMs` say "reason not logged". Script iterations name the most frequent managed task root of the samples worst-hitches.ts aligned to them; most runs had no managed sampler then.

| # | Cause family | >= 300 ms | >= 1000 ms | worlds | Fix status |
|---|---|---|---|---|---|
| 1 | **Sync `Route.Plan` fallback, `NoStart` / `Foreign`** (logged) + unlogged `Route_Plan` | 21 (NoStart 10, Foreign 3, unlogged 8) | **12** (NoStart 8, Foreign 1, unlogged 3) | BP SV (crowd, route bits, play) | **Built + switch:** `[RouteAsync] FallbackAsync=1` + `M1Retry` (`--ab fallbackasync,m1retry`), `SyncCapMs` (1000 decided, docs/134 §10); NoStart callers ranked (docs/163, queue `nostart-fix-ab.json`). Pairs in progress (PLAN v0.1.5 targets 1-2). |
| 2 | **Script batch, TaskObjects stage** (no managed sample) | 74 | 0 | BP IP SV | Frame unknown. Built + switch candidates: `overwatchspread`, `easpread*`, `errortrapspread`, `unseenbroadcast/env/motives` (docs/144-147). Needs managed samples inside these hitches (sim-budget queue, docs/160). |
| 3 | **Sync replans on the sim thread** (`Route_ReplanFromPosition` 14, `Route_Replan` 10, `Route_PlanFromPoint` 3; reason not logged / no logged fallback) | 27 | 1 | IP (mostly), SV | `SyncCapMs` bounds them (built, every sim-thread sync plan); async ReplanFromPosition P5c parked, `asyncreplan` dropped (keyed +7.4); early-out observe probe built (docs/142); replan callers designed (docs/141). |
| 4 | **Locomotion** | 29 | 1 | BP IP SV | Built + switch: `[UnseenThrottle]` phase 1 (`--ab unseenthrottle`, docs/143), not yet a measured gain. |
| 5 | **Script batch, ThreadedObjects stage** (29 no sample; with a sample: `Sim.Simulate` 8, `FunctionTask.Simulate` 7, `SimUpdate.Simulate` 1, `Lot.Simulate` 1, no script 6) | 52 | 1 | BP IP SV | None specific; docs/74 hot-spot designs (Stereo, tooltips, lot detail) and docs/129 offload candidates. |
| 6 | Route-job waits by key (steering obstacle query 7, UpdateSimFootprint 3, gate 12 LotTable_Contains 3, avoidance A 2, ObjectFootprintFromTool 2, gate 12 F-G 2, `0x85F6CB` 2, `0x75A64C` 2, destroy 1, gate 10 1, gate 0 1, UpdateObjectLot 1, `0x85FE81` 1) | 28 | 0 | IP SV | Built + switch: SteerRO/S2, `[AvoidRO]`, `[SlotEnabledRO]`, DeferFP (design U), DestroyPark (design G); RouteToObjRO designed (docs/140). None leads a >= 1 s freeze. |
| 7 | `M1Pending` sync plans | 4 | 0 | IP | Built + switch: `M1Retry`. |
| 8 | Other (untimed) | 4 | 0 | IP SV | none |
| 9 | **GC** | 0 | 0 | - | Not a hitch leader in release-like runs [verified, data]. |

Crowd/route-bits alone: 5 of 5 >= 1 s iterations are `NoStart` sync `Route.Plan` (SV, 18.9 s in total). Play alone: >= 1 s = NoStart 3, unlogged Route_Plan 3, Foreign 1, ReplanFromPosition 1, locomotion 1, ThreadedObjects 1.

**Weekend order this gives:** (1) the fallback/NoStart family (12 of 15 >= 1 s iterations; fix built, finish the pairs and the NoStart callers); (2) a managed-sampled run per world to name the TaskObjects batches (largest >= 300 ms count, 74 + 52 script); (3) IP replans (27 >= 300 ms, IP's own hitch rate); locomotion and route-job waits after that; GC needs nothing.

## 4. Whole-window context (every run 2026-10-20..22, all variants)

`worst-hitches.ts --min 300 --since 2026-10-20` over 2,252 profiled minutes (all A/B arms, probes, repros): ThreadedObjects no route 868, route search 667, TaskObjects burst 680, first minute after load 601, harness step 234, locomotion 296, mixed 127, other 51. The same order as §3 (script and route lead by count; route leads the long ones), but it mixes fix-on arms and probe builds, so §2-§3 is the baseline.

## 5. Limits

- 292 release-like minutes: the >= 1 s counts are small (15 iterations); SV crowd's 5 come from 3 runs.
- Fallback reasons are matched by duration [inferred]; `release-vs-baseline` and `release-validate` had no `LogFallbackMs`, so their route-led hitches show the entry only.
- Harness steps are known only for iterations >= 300 ms (worst-hitches.ts classes); the >= 100 ms counts may include a few.
- `release-vs-baseline` runs had high other-CPU noise (PLAN 2026-10-21); counts of >= 300 ms iterations are less noise-sensitive than it/s but not immune.
- Ledger: docs/51 §253.

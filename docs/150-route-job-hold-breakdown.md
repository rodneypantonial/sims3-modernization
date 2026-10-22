# 150. Route job `+0x918` hold: breakdown by job kind and by phase

Written 2026-10-22. **Static plus existing data only:** no game run, no queue, no build. Ledger rows: docs/51 §222. Question (docs/143 §8.14-8.15): the sim thread's summed `+0x918` wait is bounded by the route worker's lock hold (`asyncUs` ~115 ms/s on BP); where does that hold go, and which parts can shrink?

Sources: `probe-out/profile/*-ab-native.jsonl` (all 2026-10-20..22 BP jobs, per-slice deltas), `probe-out/profile/*-bp-*-simstack.jsonl` since the 2026-10-16 sampler fix (72 files, 58,211 sim-thread samples, 11,935 s), `probe-out/queue/*-ts3native.log` (`long job` lines), `native/ts3native/ts3native.cpp` (`ServeAsync`, counter definitions), static callee tree `docs/data/route-planlocked-callees.csv` (new tool `tools/route-job-callees.py`, below).

Tags: **[measured]** = counters or samples of real runs; **[inferred]** = derived with the method named; **[verified]** = code or bytes read.

## Summary

- **What `asyncUs` is** [verified, `ServeAsync`]: the time from the worker's `LockAcquireHook(+0x918)` to its `LockReleaseHook`, i.e. the hold itself: the whole route IC of the job's kind (start points, `Route_PlanCommon`, `Route_PlanLocked 0x82C6E0`, result mapping) plus the waits for the sim thread to run the job's managed calls (`hostCalls`, ~270/s on BP). Back-offs before the acquire are outside.
- **By kind** [measured]: in the release config (A10 off) the hold is almost all **own START** jobs (`IC_Route_Plan`, IC kind 0): ~115 ms/s on BP play/route-bits (86-100 in crowd), 22-25 jobs/s, mean ~5 ms. **FallbackAsync** foreign jobs add ~26 ms/s (on slices 148 vs off 122, ~9 jobs/s, ~3 ms mean) while taking ~22 ms/s of sync plans off the sim thread; rare multi-second tails (docs/134). **A10** kinds, when on: ReplanFromPosition 26-45 ms/s (1.2-1.6 jobs/s, **19-31 ms each**, 4-6x an own START), Replan 6.0, PlanFromPoint 3.3. Discourage drains and D applies run on the sim thread, not in the hold (~0 ms/s of hold); pending lot applies inside jobs are ~0.2 ms/s.
- **By phase** [measured on sim-thread sync plans, applied to the job: inferred]: the sim thread runs the same planner for its own sync plans (`g11PlanUs` 47-55 ms/s on BP); its samples inside the planner (2,560 = 4.40% of samples = ~44 ms/s, matching `g11PlanUs` to ~10%) split as: **in-room cell A\* 30%**, **path-node post pass `0x64E380` 19%**, **`PathNodes_Insert` 13%** (mostly allocation), world A\* 10.5%, lot leg loop (`LotPlan_Inner`) 10%, candidate / goal-lot loops 7%, job bookkeeping 5%, portal A\* 1.4%, `LotGraph_Build` 0.8%, pending applies 0.2%. Across phases, **allocator calls are 28%** and terrain height lookups 9%.
- **Long plans are cell A\*** [measured, small n]: in the 7 sim-thread plans that ran >= 1 s (57 samples, all worlds) cell A\* is 56%, water paths 19%, world A\* 14%; `LotGraph_Build` and pending applies 0%. This is the best existing evidence for I-218-5 (the ~1.6 s non-A\* work the cap cannot see): **the in-room quadtree A\*, not lazy builds or pending applies** [inferred: same planner, sim-thread plans, not the foreign job itself].
- **Wait follows hold** [measured correlation, 293 BP slices]: sim `+0x918` wait (`haUs[0]`) = 0.67 x `asyncUs` - 10.5 ms/s (r² 0.93); `asyncPumpUs` = 0.71 x `asyncUs` - 11.9 (r² 0.93). Reading the slope as causal (docs/143 §8.15: the wait is conserved across acquirers, so it tracks the hold) gives ~0.67 ms/s less sim wait per ms/s of hold removed [inferred].
- **Top 5 shrinkable chunks** (§4): in-room cell A\* (~34 ms/s), allocation (~32, overlaps), post pass (~22), A10 ReplanFromPosition / redundant replans (26-45 when on), world A\* + candidate loops (~20 mean, the multi-second tail). Chunks 1-3 together: hold -28..-53 ms/s, **sim wait ~-19..-35 ms/s** [inferred]. Prebuilding LotGraph is not worth it on average (0.9 ms/s).
- **Missing:** host-call wait share inside jobs (all kinds), the job's IC time outside `Route_PlanLocked`, worker-side lock waits, phase mix of the worker's own jobs (vs the sim's sync mix). §6 specs the counters (or a worker-thread sampler) for one short day job.

## 1. Hold by job kind (BP)

All rows [measured] from `-ab-native.jsonl` deltas over whole runs or switch slices; ms/s per wall second.

| Kind | Config / runs | Jobs/s | Mean per job | Hold ms/s | Notes |
|---|---|---|---|---|---|
| Own START (`IC_Route_Plan`, kind 0) | release config, 50 BP runs 2026-10-21/22 (A10 off; `fbMode` 0 or off slices) | 22-25 (play), 15-17 (crowd) | 4.8-5.4 ms | **112-125** play / route-bits, 86-101 crowd, 57-59 cars | `ownJobMaxUs` 130-470 ms; 75 `long job` lines (>= 200 ms) in all logs: median 218, max 531 ms |
| Foreign START (FallbackAsync) | `bp-fb-play` both orders, on vs off slices | ~9.4 | ~2.8 ms (mean of the delta) | **+26** (on 148 vs off 122) | sim `g11PlanUs` falls 57 -> 35 ms/s in on slices (plans moved off the sim thread); tails: BP 1,948 ms, SV 7,755/7,874 ms (docs/134 §11) |
| A10 ReplanFromPosition | `wr-*`, `snap-p5c-ab`, `avoidro` BP (A10 RFP on, 2026-10-20/21) | 1.2-1.6 | 19-31 ms | **26-45** (`arJobUsReplanFromPosition`) | incl. P5 clone time `m2JobUs` 3-11 ms/s; P5b lends 3.6-8.7 ms/s of it back (`p5bWinUs`) |
| A10 Replan | `wr-asyncreplan` BP 2026-10-20 | 0.52 | 11.6 ms | **6.0** | |
| A10 PlanFromPoint | same | 0.52 | 6.4 ms | **3.3** | |
| A10 all three | `clean-night-2 ip-ar-ab-wait` IP 2026-10-18 | 0.29 / 0.56 / 0.62 | 18-22 ms | 5.4 / 10.2 / 13.3 | IP, for scale |
| Pending lot updates applied in a job | all BP runs | `vfRtPendingInJob` 0.1-0.35 | - | ~0.2 (0.2% of planner samples) | plus `LotGraph_Build` from it, 0.8% |
| Discourage drains, D applies | all BP runs | `discApplied` ~3.5 | - | **~0** of hold | applied on the sim thread at drain points; `discDrainWaitUs` < 1 ms per run; the sim's job waits (`haUs[2]`, `RtWaitJob` + drains) are 5.5-9.6 ms/s, 2.2-3.2 with DestroyPark |
| Total `asyncUs` | release BP play | 22-25 | ~5 ms | **~115** (docs/143 §8.14), 137-148 with FallbackAsync on | |

Not split by any counter today: how much of each job's hold is spent waiting for the sim thread to run its managed calls (`t_jobHostUs` exists only for foreign jobs, max only) and how much is IC work outside `Route_PlanLocked` (BP capped foreign job: 6 of 1,948 ms).

## 2. Hold by phase inside the job

**Method** [inferred]: the worker is not sampled. The sim thread's stack sampler (205 ms interval, 24 frames, leaf first) catches the sim's own sync plans, which run the same `Route_PlanLocked` -> `RoutingJob_Execute 0x81B2A0` -> `PathPlan_WithRetries 0x661B50` -> `PathPlanner_PlanHierarchical 0x65E0D0` code. Each sample is assigned to the innermost phase function on its stack (addresses mapped to functions with `game-copy/analysis/functions.csv`). Coverage check [measured]: 2,560 of 58,211 BP samples (4.40%) = ~44 ms/s vs `g11PlanUs` 47-55 ms/s in the same jobs. Applying the shares to the worker's ~115 ms/s assumes the job mix (`Route_Plan` requests) has the sync mix's phase profile (Replan family + refused STARTs); the per-kind means (own 5 ms vs RFP 19-31 ms) show the mixes differ in size, so the ms column is an estimate. Managed callbacks made from inside the planner are mostly invisible here (Mono frames push the planner frames out of the 24-frame window).

| Phase | Function(s) | Share of planner samples (BP, n 2,560) | Est. hold ms/s at 115 | Long plans >= 1 s (n 57, all worlds) |
|---|---|---|---|---|
| In-room cell A\* | `QuadTreeCellAStar 0x61E500` (via `InRoomPlan 0x632E40` / `InRoomPlanToPoint 0x632630` from `LotPlan_Inner 0x63F6E0`); 94% of it in `QuadCell_ExpandNeighbours 0x66BFD0` | **29.6%** | **~34** | **56%** |
| Path-node post pass | `0x64E380` (node heights `0x64C7C0` -> `Terrain_GetHeight 0xC6A540` raycast; `0x64DD40`, `0x645310`, `0x6426B0`) | **19.3%** | **~22** | 0% |
| Path node insertion | `PathNodes_Insert 0x629140` (75% of its samples inside `EA_AllocTagged 0x4E3F90`) | **12.9%** | **~15** | 3.5% |
| World A\* | `WorldAStar_Search 0x676260` (cost `RouteCost_Mode3 0x674250` 8.8% incl.) | 10.5% | ~12 | 14% |
| Lot leg loop | `LotPlan 0x6410B0` + `LotPlan_Inner 0x63F6E0` own code | 10.1% | ~12 | 0% |
| Other in-room | `InRoomPlan` / `InRoomPlanToPoint` own code | 2.2% | ~2.5 | 5.3% |
| Candidate and goal-lot loops | `0x65E0D0` own code, `LotSearch_Entry 0x640E00`, `LotEdgePortals_Choose 0x65BC20` / `_Gather 0x654CC0`, `GoalOrder_Sort 0x6542E0` | 7.3% | ~8.4 | 0% |
| Job bookkeeping | `RoutingJob_Execute` own code (path copy, sub-path split, options), `PathPlan_WithRetries` own code, `RoutingJob_ctor 0x819D50`, `Route_PlanLocked` self | 5.3% | ~6 | 0% |
| Portal A\* | `LotPortalAStar 0x63E340` | 1.4% | ~1.6 | 1.8% |
| Lazy lot builds | `LotGraph_Build 0x63CB90` | 0.8% | ~0.9 | 0% |
| Pending lot updates | `RoutingWorld_ApplyPendingUpdates 0x82C420` own code | 0.2% | ~0.2 | 0% |
| Water paths | `WaterPath_Plan 0x671930` / `0x656A70` | 0.2% | ~0.2 | 19% (IP/SV) |
| **Cross-cutting (overlaps the rows above)** | | | | |
| Allocator | `EA_AllocTagged 0x4E3F90`, `EA_Free 0x4E3F70`, `GeneralAllocator_* 0x4E5E40/0x4E5920` within 3 frames of a phase | **27.7%** | **~32** | - |
| Terrain / floor heights | `Terrain_GetHeight 0xC6A540`, `World_GetHeightAt 0xC6A250` | 9.1% | ~10.5 | - |
| Lock calls inside the plan | `Lock_Acquire` / `Lock_Release` frames | 1.2% | ~1.4 | - |
| Not visible | host-call waits, IC work outside `Route_PlanLocked`, worker-side lock waits | - | **unmeasured** | - |

Allocation by owner (samples with an allocator frame): `PathNodes_Insert` 315, post pass 125, `RoutingJob_Execute` 52, cell A\* 33, portal A\* 32, `LotPlan_Inner` 31, `LotSearch_Entry` 30. Cell A\* nodes are created on demand (`AStarNode_Get 0x664B10` 27% inclusive, `AStarNodeTable_Create 0x61C2C0` 6.1%; nodes live in a hashed cell table, found or created per visit).

Length of sim-thread plans as seen by the sampler (runs of consecutive planner samples): 4,466 single samples, 427 runs of 2-4, 4 of 5-9, 3 of 10+ (max 13 = ~2.7 s). The mean is many short plans; the tail is a few long cell-A\*-bound plans.

## 3. Static callee tree of `Route_PlanLocked` (5 hops)

`python tools/route-job-callees.py --cache <dir>` (BFS, first parent per node, direct calls plus indirect sites resolved by `tools/mono-glue-closure.py`'s resolver with the docs/102/106 facts in `docs/data/routing-indirect-sites.csv`): **466 functions** (hop 1: 7, 2: 48, 3: 76, 4: 124, 5: 210); 293 indirect sites in the 5-hop set, 219 of them unresolved (no edge; mostly managed host delegates and options vtables, docs/107). Full list: `docs/data/route-planlocked-callees.csv`. Two key phases sit deeper than 5 hops [verified, same tool at depth 8]: `LotPortalAStar 0x63E340` hop 6 and `QuadTreeCellAStar 0x61E500` hop 7.

Main spine with sampled inclusive share (BP sync plans, % of the 2,560 planner samples whose 24-frame stack contains the node; truncated stacks under-count the upper levels) [measured]:

- `Route_PlanLocked 0x82C6E0` (takes `+0x918` at `0x82C733`)
  - `Lock_Acquire 0x4E16F0` 2.4% / `Lock_Release 0x4E17B0` 1.4%
  - `RoutingWorld_ApplyPendingUpdates 0x82C420` (0.2% own) -> `RoutingWorld_ApplyLotUpdate 0x82B590` -> `0x63F450` -> `RoomGraph_FirstUse 0x63D2F0` -> `LotGraph_Build 0x63CB90` (hop 5; 0.8%, also reached lazily from the lot planner)
  - `RoutingJob_ctor 0x819D50` (`RoutingJob_CopyOptions 0x81D440` -> `RoutingOptions_Assign 0x81D090` 1.2%)
  - `RoutingJob_Execute 0x81B2A0` (5.8% own; `EA_AllocTagged` 21.3% / `EA_Free` 13.6% incl., `Terrain_GetHeight 0xC6A540` 8.4%, `World_LotLookup 0xC68990` 7.1%, `RoutingPath_CopyNodes 0x819E10`, `RoutingJob_SplitSubPaths 0x81A340`)
    - `PathPlan_WithRetries 0x661B50` (3.5% own)
      - `PathNodes_Insert 0x629140` 13.4%
      - `PathPlanner_PlanHierarchical 0x65E0D0` 31.2% (lower bound; deep stacks lose it)
        - path-node post pass `0x64E380` 23.1% -> `0x64C7C0` 9.5% (heights), `0x64DD40` 7.4%, `0x645310` 6.4%, `0x6426B0` 4.6%
        - `WorldAStar_Search 0x676260` 10.6% -> `RouteCost_Mode3 0x674250` 8.8%, `RouteCost_Mode1 0x674E40` 1.2%, `WorldAStar_OpenPop 0x673B60` 2.2%
        - `LotPlan 0x6410B0` -> `LotPlan_Inner 0x63F6E0` 26.5% -> `InRoomPlan 0x632E40` 23.2% / `InRoomPlanToPoint 0x632630` 15.9% -> `QuadTreeCellAStar 0x61E500` 30.0% -> `QuadCell_ExpandNeighbours 0x66BFD0` 29.6%, `AStarNode_Get 0x664B10` 27.0%, `AStarSearch_NodeState 0x61E030` 14.7%; `LotPortalAStar 0x63E340` 1.5% -> `PortalEdgeCost 0x634500` 1.7%
        - `LotSearch_Entry 0x640E00` 2.3%, `LotEdgePortals_Choose 0x65BC20` 1.7%, `LotEdge_WaypointPosition 0x653020` 3.1%, `ClosestWaypoints_Try 0x6595B0` 2.3%, `LotPath_AddPortalNodes 0x62FBE0` 1.7%, `WaterPath_Plan 0x671930`

## 4. Top 5 shrinkable chunks

Hold numbers use §2 shares x ~115 ms/s [inferred]; sim-wait numbers use the 0.67 slope [inferred]. Overlaps noted.

| # | Chunk | Hold now | Change | Hold cut | Sim wait cut |
|---|---|---|---|---|---|
| 1 | **In-room cell A\*** (`QuadTreeCellAStar` from `InRoomPlan`/`ToPoint` per lot leg; 56% of >= 1 s plans) | ~34 ms/s mean; the long-plan tail | (a) memo in-room legs per (room, entry point, exit point, room epoch) across one job's candidate loop and across jobs (the candidate loop re-plans the same room legs per candidate portal; epoch from docs/76/79 events); (b) reuse the cell node table per worker (node creation `AStarNode_Get` is 27% inclusive); (c) early-out when the goal cell is not connected to the start cell (a per-room connectivity label, like docs/142's flood colours for the world graph) and a node cap under a job deadline (the FbJobCapMs gap of docs/134 §11.3) | -10..-18 | -7..-12, and bounds the multi-second tail |
| 2 | **Allocation** (28% across phases; `PathNodes_Insert` growth is the largest single owner) | ~32 ms/s (overlaps 1, 3) | grow the path-node vector geometrically or pre-reserve from the request size (detour at `0x629140`'s grow path); a job-local arena for search and path nodes released at job end (the worker is the only allocator user inside the hold) | -8..-15 | -5..-10 |
| 3 | **Path-node post pass `0x64E380`** (heights per node through the terrain raycast) | ~22 ms/s | run it after the worker releases `+0x918` (it works on the job's own path; needs a read-set check that it touches no `+0x918`-guarded state, docs/93), or lend the lock during it (P5c `FreeLock` window); else memo heights per (cell, level) | -10..-20 | -7..-13 |
| 4 | **A10 ReplanFromPosition / redundant replans** (when A10 is on) | 26-45 ms/s at 19-31 ms per job | skip a replan whose request (Sim, goal, options) matches a plan of the same world epoch within N s and reuse its route; coalesce queued replans of one Sim; repeat rate unknown (counter in §6) | 30% repeats: -8..-13 | -5..-9 (A10-on configs only) |
| 5 | **World A\* + candidate loops** (failing floods per candidate, docs/142) | ~12 + ~8 ms/s mean; most of the multi-second foreign jobs | `[RouteEarlyOut]` acting Mode 2 (in progress elsewhere); a planner-level abort in the `0x65E0D0` candidate loop under the job deadline | -3..-6 mean | -2..-4 mean; tail bounded |

Chunks 1-3 combined: **hold -28..-53 ms/s, sim wait -19..-35 ms/s** (of ~70) [inferred; overlap between 2 and 1/3 is ~6% of samples, already netted in the range]. Not worth doing for the mean: prebuild `LotGraph` (0.9 ms/s), pending applies (0.2). Lending (P5b/P5c) is orthogonal: today it lends only around P5 clone runs (3.6-8.7 ms/s); a post-pass lend window is option 3.

## 5. What is measured vs inferred

| Item | Status |
|---|---|
| `asyncUs` = worker `+0x918` hold per job | verified (code) |
| Hold by kind (own, foreign, A10 x3, pending, drains) | measured (counters) |
| Phase shares of the sim's sync plans | measured (samples, coverage checked against `g11PlanUs`) |
| Same phase shares for the worker's jobs | inferred (same code, different request mix) |
| Long plans are cell A\*-bound | measured on 7 sim plans (n 57), inferred for foreign jobs |
| Host-call waits, IC outside the plan, worker lock waits | unmeasured |
| Wait = 0.67 x hold - 10.5 | measured correlation (293 slices); causal reading inferred |
| Hold and wait cuts per chunk | inferred (share x hold x slope) |

## 6. Counters for a short day verify job (spec; option B built in §7)

Reserve the next free counter version in `docs/registry.md` first (v84 is the newest on master). Two options; A is cheaper to build and needs no game-function detours.

**A. Worker-thread stack sampler** (probe agent, profile option `rtstack`): sample the route worker every 5 ms only while `g_async.state == A_RUNNING`, 48 frames, tag each sample with the job's kind and fb flag (exported by ts3native next to `g_jobFb`). Gives §2 directly for the worker, with host-call waits visible as the worker parked in the `InvokeHook` wait.

**B. Phase timers in ts3native** (worker thread only, per-thread depth so only the outermost entry counts; QPC or rdtsc via `s2TscPerUs`), arrays `[kind]` with kind = own / foreign / A10:
- `jbJobs[k]`, `jbPlanUs[k]` (summed `Route_PlanLocked`), `jbHostUs[k]` (extend `t_jobHostUs` to every job), `jbOutsideUs[k]` (IC minus plan minus host)
- `jbPhaseUs[k][10]` + `jbPhaseMaxUs[10]` for `0x82C420`, `0x63CB90`, `0x676260`, `0x6410B0`, `0x63E340`, `0x61E500`, `0x64E380`, `0x629140`, `0x640E00`, `0x671930`
- `jbAllocN`, `jbAllocUs` (`EA_AllocTagged` / `EA_Free` on the worker inside a job), `jbCellAStarN`, `jbCellNodes`, `jbLotPlanN` (candidates per job), `jbWorldAStarN`
- `jbLockWaitUs` (contended `Lock_Acquire` on the worker inside a job, other than the recursive `+0x918`)
- `jbReplanRepeat` (A10 replan whose (Sim, goal, options hash, world epoch) matches one planned < 2 s ago)
- the `long job` line prints the phase split for own jobs too.

Hook sites must pass `tools/hook-sites.ts --check` (S3SS/S3PP).

**Job** (`tools/harness/queues/route-hold-split.json`, not written): BP route-bits 5 min + BP play 5 min, day machine OK (ratios and shares, not absolute timing), release config, then once with A10 RFP on. Pass: phases + host + outside sum to 90-110% of `asyncUs`; no crash; report the §2 table per kind from the worker, the long-job phase split, and the replan repeat rate. That closes I-218-5 and decides chunk 1 vs 3 first.

## 7. Phase timers built (`[RouteJobPhases]`, 0.36.23, counters v87; offline, NOT run)

Option B of §6, built in `native/ts3native/routephases.cpp` (switch `[RouteJobPhases] Enabled=1`, default 0, observe only; ledger §NEW-A).

- **What is timed**: self time and entries per phase and job kind (0 own START, 1 own A10 kind, 2 foreign/fallback START): `plan` (`Route_PlanLocked` own code incl. RoutingJob bookkeeping), `cell A*` `0x61E500`, `post pass` `0x64E380`, `PathNodes_Insert` `0x629140`, `world A*` `0x676260`, `lot legs` `LotPlan 0x6410B0` (with `LotPlan_Inner` / `InRoomPlan` own code), `portal A*` `0x63E340`, `candidate loops` `0x65E0D0` + `LotSearch_Entry 0x640E00`, `LotGraph_Build 0x63CB90`, `pending applies 0x82C420`, `water 0x671930`, `allocator` (`EA_AllocTagged 0x4E3F90` + `EA_Free 0x4E3F70`), `Lock_Acquire 0x4E16F0` (worker-side lock calls, contended waits included), `host-call wait` (a frame in `Proxy`; plans the sim sends back are its children), `rest of job` (IC code outside every phase).
- **How**: QPC at entry and exit, loadprof's return-slot swap with a 48-deep per-thread stack; a phase nested in another is subtracted from the outer one, so all phases sum to the job (`rjpJobUs` = `asyncUs` clock). Stubs compare the TEB thread id with the worker's id (set only around `CallIc` in `ServeAsync`) before anything else: other threads pay one compare. Entries another section owns (`Route_PlanLocked`, `Lock_Acquire`, world A\* with `[RouteEarlyOut]`, `LotGraph_Build` with `[RouteGate]`/`[LoadProf]`, pending with `rtsites`) are timed by putting our stub in that owner's trampoline pointer, after the owner's stub (docs/68 rule 3 order). Prologues from the Steam exe (capstone); branch-into scan not done (I-150-2).
- **Not built from §6**: the `rtstack` sampler, `jbReplanRepeat`, the per-phase split in the `long job` line (read the report instead).
- **Tests**: selftest `TestRouteJobPhases` (layout, worker-only stubs, owner interposition, nested self time counted once, unwound frames dropped), `tools/harness/route-phases-report.ts --self-check`, hook-sites `--check` (docs/68 row).
- **Queue** `tools/harness/queues/route-phases.json` (day, 5 min, noisy OK, release defaults + the switch, `game-copy/ts3native.asi.phases`): `bp-route-phases-verify`, `ip-route-phases-verify`. Pass: rjpReady 1, phases within 10% of `asyncUs`, entries > 0 for every kind that ran. Report: `node tools/harness/route-phases-report.ts <native.json> --seconds 300` (ms/s and share per phase and kind).


# 134. Route sync fallback freezes (NoStart, M1Pending, QueueFull, Los)

Written 2026-10-21. **Offline build only:** no game run, no queue started. ts3native 0.36.7 (counters v73), ts3fixes from the same commit. Question (Rodney, top priority, noticeable in play): with `[RouteAsync]` on (release v0.1.4), some route plans fall back to a synchronous plan on the sim thread and freeze the game for seconds. Ledger rows: docs/51 §187. Tags as in AGENTS.md.

## Summary

- **Data (freeze-data 2026-10-20, 7/7 PASS, `LogFallbackMs=20`):** every long fallback is `IC Plan` with `entry nojob`. Largest: SV big crowd 7,361 + 7,350 + 1,015 ms (all `NoStart`), BP route bits 4,060 ms (`NoStart`), SV route bits 1,313 ms (`NoStart`), IP water 278 ms (`QueueFull`), BP play 153 ms (`M1Pending`), 130 ms (`Los`) [verified, `probe-out/queue/freeze-data-2026-10-20-*-ts3native.log`]. The logged native caller (`40742227`, `40AE2227`, ...) differs per run and is the same for every line of a run: it is the Mono-generated wrapper of the `Route.Plan` internal call, not the managed caller [verified: one value per log, 7 values over 7 logs].
- **NoStart is not a refusal.** It means no START reached ts3native for that route: the ts3fixes hook decided the plan was not eligible and called the original `Route.Plan` directly (§1.1). Two different groups hide behind it: plans from a yielding task that is not the route's Sim ("foreign", fixable), and plans with no yielding task at all (cannot yield, only cappable).
- **Fix, behind `[RouteAsync] FallbackAsync=1` (default 0, runtime switch `fbMode`, `--ab fallbackasync`):** (a) foreign-task plans run on the worker while the calling task sleeps; (b) `M1Pending` applies the pending lot updates on the sim thread under one `+0x918` try and then starts the job; (c) the job queue is 32 deep instead of 8. Separate key **`SyncCapMs`** (default 0) caps the world A* of every sim-thread sync plan, whatever its reason, through the existing `[RouteBudget]` stubs (an ordinary no-path failure). Separate key **`LogFallbackStack=N`** (default 0) logs the script stack of every logged fallback plan.
- **Non-task callers stay synchronous** (§3): they cannot yield, a blocking wait on another thread does not unfreeze anything (the sim thread is blocked either way), and a deferred answer would break the `Plan()` contract. For them only the cap and the log apply.
- Selftest `TestFallback` + a CallPlan cap case in `TestBudget`: pass (`selftest ok`). A/B queue `tools/harness/queues/freeze-fix-ab.json` (14 jobs, the 7 freeze-data jobs off vs on, seed 12345), not run.

## 1. When each reason fires (from the code)

Every `IC_Route_Plan` on the sim thread goes through `IcPlanHook` -> `IcCollect` (`native/ts3native/ts3native.cpp`). With no job for the route it plans synchronously (`SyncIc`, `entry nojob`) and takes the reason the last START or READY of **this route** recorded (`g_rfbHandle == handle`), else `NoStart` [verified, code].

### 1.1 NoStart (most lines, all the multi-second ones)

ts3fixes `RouteBackoffHook.PlanAsync` (`mods/ts3fixes/src/RouteBackoff.cs`) sends START only when `AsyncEligible`: the route's follower is a Sim, `Simulator.CurrentTask == sim.ObjectId`, live mode, not travelling or shutting down, `Simulator.CheckYieldingContext(false)`, switch `asyncroute` on [verified, code]. Otherwise it calls the original `Plan()` without START, and ts3native sees a plan nobody announced: `NoStart`. The same reason comes from `AsyncStart` itself when `asyncMode != 1` or the detours are not all in place (it clears `g_rfbHandle` and returns 0) [verified, code]; with the release ini that branch is not taken.

So `NoStart` = one of [inferred from the code; which one per line is what `LogFallbackStack` answers]:

| Group | Condition in `AsyncEligible` | Can the caller yield? | Examples among the 178 direct callers of `Route.Plan` (`game-copy/analysis/callgraph`, docs/78 index) [inferred from names and signatures] |
|---|---|---|---|
| **Foreign task** | `CurrentTask != sim.ObjectId` (the plan runs in another object's task) or the follower is not a Sim (`sim == null`) | yes, if `CheckYieldingContext` holds | `SocialInteraction.RouteSimsToSocial(actor, target, ...)` (the actor's task plans the target's route), `Sim+GroupChatB.RouteToGroupTalk`, `DanceFloor.RouteOntoADanceFloorWithFollower`, `ElevatorDoors.RouteToElevator(Sim, List<Sim>)`, `Terrain+GoHereWith.RouteActorToDestination`, `SimRoutingComponent.PlanRouteForPush`, `Lot.TryTeleportAndReplan`, vehicle and boat routes (`Vehicle.CreateGetInRoute`, `Boat.RouteBoatNearHouseboat`), situation and one-shot tasks |
| **No yielding task** | `CheckYieldingContext(false)` false | no | plans from event handlers, alarms run inline, callbacks inside a native->managed call |
| Not live | `IsLiveState` false, travel, shutdown | - | edit modes, travel |

Big crowds (many Sims socialising and grouping) and the forced car/UFO/subway plans of `rare-route-bits` are exactly the foreign-task shapes, which fits the data, but the share is unmeasured. The 7 s plans are long searches on the sim thread (a sync plan waits for at most the one running job first; the max job in that run was 237 ms) [inferred: `route async ... max 236642 us` line in the same log].

### 1.2 M1Pending

`AsyncStart` -> `RtM1Allows` (`rtsites.cpp`): world state 3 = the routing world's pending lot update flag `[[world+0x95C]+0x10E]` is set (set by `0x6236D0`, `PathPlanner_Init 0x62E860`, `LotGraph_Build 0x63CB90`; docs/60 §1.4 #5) [verified, docs/60]. The plan would apply them first (`Route_PlanLocked 0x82C6E0` takes `+0x918` with the call at `0x82C733`, then calls `RoutingWorld_ApplyPendingUpdates 0x82C420` at `0x82C73A`) [verified, bytes], and H6 M1 does not let the worker do that, so START is refused and the plan runs on the sim thread, which applies them and searches. Thunderstorm and lot streaming runs show it most (BP thunderstorm 6 of 9 lines).

### 1.3 QueueFull

`AsyncStart` found no free job slot among `kJobs = 8`: every slot QUEUED, RUNNING, or DONE/SKIPPED less than `kDoneKeepMs` (5 s) ago and not yet collected [verified, code]. One worker runs jobs one after another, so a burst of more than 8 plans (big crowd, IP water) fills it.

### 1.4 Los

`AsyncLosRoute`: the route has `ForcePhysicsBasedRaycast` (option bit `0x2000000`); its plan raises the lot display level from inside the search and would race the sim's level writers on the worker (docs/94 §17.9, I-105-3). Stays synchronous by design; only `SyncCapMs` touches it.

## 2. The fix

### 2.1 Foreign-task plans (FallbackAsync, part a)

- **ts3fixes:** when `AsyncEligible` fails, `ForeignEligible()` (switch `asyncroute`, live, not travelling or shutting down, `CheckYieldingContext(false)`) sends a **foreign START**: `GetOption2` with bits 58 + 59 and kind 0 (`0x0C00000000000000`), the A10 channel's unused kind-0 slot. ts3native before 0.36.7 answers 0 there (`!idx` branch), and the game answers false for an option bit it has no name for, so with an older ts3native the plan stays synchronous as before [verified, code of 0.36.6 `GetOptionHook`].
- **ts3native:** `GetOptionHook` counts it (`fbForeign`); with `fbMode 0` it refuses it with the new reason **`Foreign`** (so the log separates foreign plans from true `NoStart` even with the fix off); with `fbMode 1` it calls `AsyncStart(handle, 0, NULL, foreign=true)`: every check of a normal START (NoYield via `CanYield`, M1, Los, queue), plus **route not being followed** (`Route_IsActive 0x74CFC0`, as A10; refusal `Active`). The job carries `fb = 1`; at collect, a foreign job whose route became active meanwhile is a tripwire (`fbActiveTrip`, logged once).
- The calling task then sleeps tick by tick exactly as an own-task async plan (`AsyncWait`, READY, CANCEL in `finally`), and the original `Plan()` takes the worker's result.

### 2.2 M1Pending (part b)

With `fbMode 1`, a START refused for world state 3 calls `FbApplyPending`: one try of `+0x918` through the game's `Lock_Acquire 0x4E16F0` (deadline 0, so our `LockAcquireHook` and the gate's owner tracking see it; no pump, no wait), `RoutingWorld_ApplyPendingUpdates(world)` (thiscall, no stack args, plain `ret` at `0x82C48E`) [verified, bytes], `Lock_Release 0x4E17B0`, then `RtM1Allows` again. A busy lock (the worker holds it) counts `fbPendBusy` and refuses as before. The sim thread pays the update work it would have paid inside the sync plan, and not the search. `asyncRefusedM1[3]` still counts the first refusal.

### 2.3 QueueFull (part c)

`kJobs` is now 32; `AsyncStart` hands out the first 8 slots with `fbMode 0` (today's behaviour, the old selftest's QueueFull case still holds) and all 32 with `fbMode 1` (`fbDeepQueued` counts STARTs past slot 8). A deeper queue makes the sleeping tasks wait longer for the single worker, but they sleep; the sim thread does not. P5c's START-cut ring (`g_p5cCut`) grew from 16 to 64 entries so a 32-deep queue cannot alias two live sequence numbers (an alias would only refuse a clone answer as stale).

### 2.4 SyncCapMs (every sim-thread sync plan)

`SyncIc` (all sync plans that pass `IcCollect`, every reason and entry, kinds 0-3) sets a thread-local cap `t_fbCapUs` for the duration of the IC call while `asyncMode == 1`; `CallPlan` then runs the plan under a budget with that time cap even when `[RouteBudget]` Mode is 0 (the smaller of the two when both are on). Over the cap the world A* sees every further edge as blocked and leaves through its own "open list empty" exit: an ordinary `FailedBecauseNoPathToDestination` [verified, docs/15 phase 4 and `TestBudget`]. The cost-function stubs are patched for this even with `[RouteBudget] Enabled=0` (`budgetMode` stays 0, so no other plan is capped). Worker plans never carry the cap (the variable is per thread). Limits: lot/portal searches `0x63E340` are not capped, and time spent outside the world A* (start points, managed callbacks) is not either; the log line says `capped (SyncCapMs)` when the cap ended a plan, so the A/B shows how much of a long plan was A*. The cap changes the result of a long plan (failure instead of a path), so it is its own key, off by default. One nested sync plan inside another keeps one hit flag (shortcut, commented in code).

### 2.5 Script stack (LogFallbackStack=N)

After each `sync plan` log line (same rate limit, 20 lines/min), one more line: `route async: script stack of route X (innermost first): Ns.Class.Method < ...`, up to N (max 16) interpreter frames of the sim thread. The walk is autledger.cpp's `AsLgFrames` (TEB TLS slot `[0x11F4160]` -> context `+8` frame, `frame[0]` parent, `frame[1]` info, info `+8` `MonoMethod*`; verified 2026-10-12 in docs/04 F6a); names as `tools/probe/agent.js` (`MonoMethod` klass `+8`, name `+0x18`; `MonoClass` name `+0x34`, namespace `+0x38`). It runs while the sim thread is still inside the route IC, so the frames are the plan's caller. Every read is under SEH; an unreadable method prints `?`. Cost: only on logged plans (>= `LogFallbackMs`).

## 3. Safety for callers that are not the route's Sim

- **Foreign task callers** (a task that may yield, not the follower's): the yield happens inside `Route.Plan`, a point where EA code already yields routinely (the same plan on the own-task path since 0.5.0; every `DoRoute` after it). What changes for the caller is the same as for own-task async plans since 0.5.0: other tasks run during the plan (a few ticks), so a caller that checked a condition before `Plan()` and relies on it after may see it changed. That risk class was accepted for own-task plans after their A/Bs [community/own test history, docs/18]; foreign plans widen the set of callers, not the kind of risk [inferred].
- **The follower is not idle** (docs/18 §Async plan relied on that for own-task plans): it keeps simulating while its route is planned. Guards: a route being followed is never started (`Active`); a route that becomes followed before the collect is a tripwire (`fbActiveTrip`, expected 0); the follower's own task planning the same route meanwhile meets the existing "plain plan of a route with a job" path (waits for the job, drops it, plans itself; selftest since 0.11.3); a destroy during a running job waits for the job (docs/88, RT_DESTROY), a queued job of a vanished follower plans with a dead follower id (the plan's own `FindById` fails) [inferred, not tested in game]. The start point is the follower's position when the worker starts, a few ticks after the call; a sync plan from another task already hands the route over later than it was planned, so this staleness is of the same kind [inferred].
- **Callers with no yielding task** (event handlers, nested native->managed calls, `CheckYieldingContext` false): **no change** except the cap and the log. They cannot be suspended: a yield there aborts the game (interp.c:3595, docs/18 "Crash: yield in a nested call"); waiting on the sim thread for a worker plan blocks the sim thread exactly as long as the sync plan would (no gain, plus a thread hop); a deferred answer ("pending" result now, the real one at the next call) is not a `Plan()` result any caller expects: they would take their failure branch (route-fail behaviour, fail-path plans, backoff entries). `SyncCapMs` bounds them with a result they already handle (no path).
- **Los** routes stay on the sim thread by design (I-105-3); only the cap applies.

## 4. Selftests (native/ts3native/selftest.cpp, `selftest ok`)

| Test | Checks |
|---|---|
| `TestFallback` 1 | foreign START, `fbMode 0`: refused `Foreign`, sync plan counted under it (`rfbN[2]`, `rfbMax`); `fbMode 1`: started (`fb = 1`), READY, the plan takes the worker's result; route being followed: `Active`, sync; nested native->managed call: `NoYield`; tripwire when the route becomes active before the collect |
| `TestFallback` 2 | `M1Pending`: `fbMode 0` refuses, nothing applied; `fbMode 1` applies on this thread while holding `+0x918` (fake world, real `CRITICAL_SECTION`), releases it (the worker then takes it for the job), job collected; busy lock: one try with deadline 0, nothing applied, refused as before |
| `TestFallback` 3 | 8 fresh uncollected results: `fbMode 0` QueueFull; `fbMode 1` starts in slot >= 8 (`fbDeepQueued`), collected |
| `TestFallback` 4 | `SyncCapMs`: the sim sync plan runs with the cap set and cleared after, a capped one counts `fbCapped`; a worker plan has no cap; cap 0 = none |
| `TestFallback` 5 | stack text from a fake interpreter context: `ScriptCore.Route.Plan < Sims3.Gameplay.Actors.Sim+GroupChatB.RouteToGroupTalk < ?` (bad `MonoMethod` = `?`), frame limit, `RfbNote` writes the stack line only with `LogFallbackStack` set |
| `TestBudget` | `t_fbCapUs` caps an endless search with `budgetMode 0` (`budgetCapped`, `t_fbCapHit`), no cap = untouched |

## 5. A/B queue (not run)

`tools/harness/queues/freeze-fix-ab.json`: the 7 freeze-data jobs, each off then on, same save, seed 12345 and repro. Both arms `LogFallbackMs=20`, `LogFallbackStack=8`. ON = `FallbackAsync=1` + `SyncCapMs=1000`; OFF = both 0. Before the run: build 0.36.7 (`native/ts3native/build.cmd`), copy `native/ts3native/out/ts3native.asi` to `game-copy/ts3native.asi.0367`, build and install ts3fixes from the same commit (`node tools/setup/build-fixes.ts`, install), since the foreign START is ts3fixes code. `minCounters 73` refuses an older asi. 14 jobs, ~3.5-4 h of game time; noisy-machine rule: correctness only unless run clean.

Read per job: `sync plan` lines (count, max and sum of ms, reasons, `capped`), the script stack lines (which managed callers are `Foreign` vs `NoStart`), the `route fallback:` counter line, `fbActiveTrip` (must be 0), watchdogs (0), crashes (0). Decision rules: ON keeps the max sync plan <= ~1.1 s in every job and cuts the sum; the cap's share is the `capped` lines (if the multi-second plans are mostly `NoStart` + `capped`, the cap is what fixes them and the stack lines say which callers to look at next); `Foreign` lines in OFF that disappear in ON measure part (a).

## 6. Effort

Built in ~3 h (agent, offline). Game runs: the A/B queue (14 jobs). If it passes: a second clean run before turning `FallbackAsync` on by default (crash rule: 2 clean runs); `SyncCapMs` needs a separate decision (it changes route results).

## 9. Candidate-loop callers (docs/141 §6, built 2026-10-21, offline, not run)

The planner callers from docs/141 §4 that plan many times per call, fixed at the caller in ts3fixes `CandidateLoops.cs` (switches default off, counters 132-140, ledger docs/51 §205). They cut the number of plans; none changes the context a plan runs in.

| docs/141 # | caller | context of the plans | `FallbackAsync=1` alone | switch | change |
|---|---|---|---|---|---|
| 1 | `Sim.FindRoutablePointInsideNearFrontDoor` (resets, send-home) | c mostly (reset, event, UI, dispose, load), some a/b | no help for c (sync, only `SyncCapMs`) | `safespotcap` | at most 6 routability plans per front-door search (EA's own `IsPointSafelyRoutable` limit 5); same spot when the first safe cell is among the first 6 |
| 3 | `LotManager.GetFarthestLot(lot, actor, true)` | a/b: only `AlienSituation.SendAlienHome` and `TravelUtil` early departure plan | already async (own or foreign task) | `farthestsorted` | farthest first, same lot, plans = 1 + unroutable lots beyond the answer, cap 3, sim-day cache |
| 5 | `Lot.GetRoutableIndoorPositions` | a (fire job setup) / b (`NpcParty.BringNpcGuests` one-shot) | already async (own or foreign task) | `indoorcap` | a room given up after 4 failed plans |

- **Why no task move for #3 and #5:** their routing callers already run in yielding tasks (docs/141 §6.2, §6.3); the c chains docs/141 listed for them are the no-route overload (#3) and a class-hierarchy artefact (#5). For #1 a task move is not possible: every caller needs the spot back in the same call (reset puts the Sim there next).
- **What the A/B reads** (`tools/harness/queues/candidate-loop-ab.json`, BP and SV x off / on / on+`routablecache`, 10 min, seed 12345, repro `candidate-loops`, ts3native 0.36.7, `FallbackAsync=1`, `SyncCapMs=0`, `LogFallbackStack=16`): the probe lines (the farthest lot id must be equal across arms), counters `safespotcap_*`, `farthest_*`, `indoorcap_*`, `routablecache_*`, sync plan lines whose stack shows one of the four methods (count, max ms), stuck Sims vs OFF. 6 jobs, ~1.5-2 h of game time; noisy-machine rule applies (correctness unless run clean).

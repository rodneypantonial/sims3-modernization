# 134. Route sync fallback freezes (NoStart, M1Pending, QueueFull, Los)

Written 2026-10-21. **Offline build only:** no game run, no queue started. ts3native 0.36.7 (counters v73), ts3fixes from the same commit. Question (Rodney, top priority, noticeable in play): with `[RouteAsync]` on (release v0.1.4), some route plans fall back to a synchronous plan on the sim thread and freeze the game for seconds. Ledger rows: docs/51 §187. Tags as in AGENTS.md.

## Summary

- **Data (freeze-data 2026-10-20, 7/7 PASS, `LogFallbackMs=20`):** every long fallback is `IC Plan` with `entry nojob`. Largest: SV big crowd 7,361 + 7,350 + 1,015 ms (all `NoStart`), BP route bits 4,060 ms (`NoStart`), SV route bits 1,313 ms (`NoStart`), IP water 278 ms (`QueueFull`), BP play 153 ms (`M1Pending`), 130 ms (`Los`) [verified, `probe-out/queue/freeze-data-2026-10-20-*-ts3native.log`]. The logged native caller (`40742227`, `40AE2227`, ...) differs per run and is the same for every line of a run: it is the Mono-generated wrapper of the `Route.Plan` internal call, not the managed caller [verified: one value per log, 7 values over 7 logs].
- **NoStart is not a refusal.** It means no START reached ts3native for that route: the ts3fixes hook decided the plan was not eligible and called the original `Route.Plan` directly (§1.1). Two different groups hide behind it: plans from a yielding task that is not the route's Sim ("foreign", fixable), and plans with no yielding task at all (cannot yield, only cappable).
- **Fix, behind `[RouteAsync] FallbackAsync=1` (default 0, runtime switch `fbMode`, `--ab fallbackasync`):** (a) foreign-task plans run on the worker while the calling task sleeps; (b) `M1Pending` applies the pending lot updates on the sim thread under one `+0x918` try and then starts the job; (c) the job queue is 32 deep instead of 8. Separate key **`SyncCapMs`** (default 0) caps the world A* of every sim-thread sync plan, whatever its reason, through the existing `[RouteBudget]` stubs (an ordinary no-path failure). Separate key **`LogFallbackStack=N`** (default 0) logs the script stack of every logged fallback plan.
- **Non-task callers stay synchronous** (§3): they cannot yield, a blocking wait on another thread does not unfreeze anything (the sim thread is blocked either way), and a deferred answer would break the `Plan()` contract. For them only the cap and the log apply.
- Selftest `TestFallback` + a CallPlan cap case in `TestBudget`: pass (`selftest ok`). A/B queue `tools/harness/queues/freeze-fix-ab.json` (14 jobs, the 7 freeze-data jobs off vs on, seed 12345), not run.
- **Follow-up 2026-10-21 (§2.6, §7):** the first A/B (BP play, `FallbackAsync` on) left 4 of 6 sync plans as `M1Pending` (57-90 ms each): the single `+0x918` try failed 34 times against 24 applies (`route fallback: ... pending applied 24 busy 34`). New key **`[RouteAsync] M1Retry=1`** (default 0, counters v76, runtime switch `fbRetryMode`, `--ab m1retry`) parks such a START and retries once per READY tick (max 30), so the Sim's task sleeps instead of the sim thread planning. **Los** stays synchronous (verdict §7): about 1-3% of STARTs, one logged plan >= 20 ms per run (53-130 ms); design only. Queue `tools/harness/queues/freeze-fix-ab2.json` (4 jobs), not run.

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

`AsyncLosRoute`: the route has `ForcePhysicsBasedRaycast` (option bit `0x2000000`); its plan raises the lot display level from inside the search and would race the sim's level writers on the worker (docs/94 §17.9, I-105-3). Stays synchronous by design; only `SyncCapMs` touches it. Rate and options: §7.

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

### 2.6 M1Retry (follow-up, `[RouteAsync] M1Retry=1`, needs `FallbackAsync=1`)

**Data** [verified, `probe-out/queue/freeze-fix-ab-2026-10-20-bp-ffx-play-on-2318-ts3native.log`]: with `FallbackAsync=1` the BP play job kept 6 sync plans >= 20 ms: 4 `M1Pending` (57-90 ms, sum 269), 1 `Los` (59), 1 `NoStart` (483). The counter line says `pending applied 24 busy 34`: the one try of §2.2 failed more often than it worked, because the worker holds `+0x918` for each job and the queue is busy in play. Every `M1Pending` script stack starts with `RouteBackoffHook.PlanAsync` (own-task START), so the callers are tasks that may yield [verified, same log, `LogFallbackStack=8`].

**What it does** (`AsyncStart`, `FbRetry`, `JobQueue` in `ts3native.cpp`):
- At START, a world-state-3 refusal whose `FbApplyPending` try failed (lock busy) is **parked** instead of refused when `fbMode 1` and `fbRetryMode 1`: START answers yes, the route takes a job slot in the new state `J_PEND` (sim thread only; the worker, `AsyncBusy`, the lock pump, P4 and P4clone only look at `J_QUEUED`/`J_RUNNING`, so a parked slot is no job); `fbRetryParked` counts it. Every other refusal (`NoYield`, `Los`, other M1 reasons, `Active`, `Running`, `Shadow`, `QueueFull`) is checked before or at the same point and stays as it was.
- The task then sleeps in `AsyncWait` exactly as for a started plan (ts3fixes unchanged). Each READY of a parked route calls `FbRetry` once, after READY's own `DiscPoll`: switched off meanwhile or `Los` -> give up; `RtM1Allows` passes (someone else applied the updates) -> queue; state 3 with D records still queued, or a busy try -> wait another tick (up to `kFbRetryTicks = 30`, then give up); try succeeded -> `RtM1Allows` again -> queue; `Active` (kinds 1-3, foreign) -> give up. Queue = the old START tail, now `JobQueue` (invoke hook, slot fields, `P4OnStart` cut, `J_QUEUED`); READY answers "not yet" and the next ticks behave as for any job (`fbRetryQueued`).
- Give up: slot freed, the reason recorded with `RfbRefuse`, READY answers "done" with nothing armed, the task's `Plan()` runs synchronously and is logged with that reason (`M1Pending` for the tick cap); `fbRetryGaveUp`. A `Plan()` while still parked (C# poll cap, 1000 polls) frees the slot and plans with reason `M1Pending`, entry `pending`. CANCEL frees a parked slot (`DropJob`). A parked slot whose task vanished without CANCEL is reclaimed after `kDoneKeepMs` like an uncollected result (`doneTick` is refreshed on every retry).
- **Non-task callers:** never START (ts3fixes sends START only from a yielding task; `CanYield` is checked before M1), so they keep today's synchronous plan.

**Pending lot updates applied exactly once and in order** [verified in code and selftest; live order inferred]:
1. Only two places apply them: `FbApplyPending` (sim thread, after a successful `+0x918` try, only while `RtWorldState` says 3, i.e. the pending flag `[[world+0x95C]+0x10E]` is set) and the game's own `Route_PlanLocked`. A failed try (deadline 0, `-2`) applies nothing. The apply consumes the flag (`RoutingWorld_ApplyPendingUpdates`, docs/60 §1.4 #5); the next check sees state 0, so the same set is never applied twice (selftest: `fbPendApplied` stays at 2 through the collect and the give-up cases).
2. Whoever comes first applies: another sim-thread sync plan between the ticks (`Route_PlanLocked`), or `FbRetry`. In the first case `FbRetry` finds state 0 and queues without applying.
3. **Order with design D's queue** (deferred discourage footprints, `discourage.cpp`; design U's deferred `UpdateSimFootprint` uses the same queue): in a sync plan, START's `DiscPoll` drains D first, then `Route_PlanLocked` applies the pending updates. `FbRetry` keeps that order: it runs after READY's `DiscPoll` and **waits a tick while D still holds records** (`DiscPending()`), which closes the gap where `DiscPoll` skipped the drain because a job was running and the job ended before the try. So D's records never land after the pending updates. The original `FbApplyPending` at START (§2.2) has no such check; there the gap is a few instructions wide (job ends between `DiscPoll` and the try) [inferred, not observed]; left as is.
4. The job's own `+0x918` comes later (worker); if the flag is set again in between, the worker skips the job (`RtQuietWorld`, `J_SKIPPED`, then a sync plan with reason `Skipped`), as for every job.

**Cost:** the parked Sim waits up to 30 more ticks (in practice the running job's length) instead of the sim thread freezing 57-90 ms. Each failed retry counts in `fbPendBusy` and `asyncRefusedM1[3]` again (they count tries, not STARTs); `fbRetryParked`/`fbRetryQueued`/`fbRetryGaveUp`/`fbRetryTicksMax` count STARTs. Not done: holding the worker back (`g_rgOffSimOpen`) so the next try is sure to win; it would idle the worker for a tick per parked START; only if the A/B shows many give-ups.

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
| `TestFallback` 2b | `M1Retry`: busy try parks (`J_PEND`, START yes, no job, `AsyncBusy` false); READY with the lock busy = wait; D records queued = wait with the lock free; then applied once under `+0x918` on this thread, queued, the worker's result collected; tick cap gives up (reason `M1Pending`, sync, nothing applied); Plan while parked = sync, slot freed; CANCEL frees; `M1Retry=0` refuses at START as before |
| `TestFallback` 3 | 8 fresh uncollected results: `fbMode 0` QueueFull; `fbMode 1` starts in slot >= 8 (`fbDeepQueued`), collected |
| `TestFallback` 4 | `SyncCapMs`: the sim sync plan runs with the cap set and cleared after, a capped one counts `fbCapped`; a worker plan has no cap; cap 0 = none |
| `TestFallback` 5 | stack text from a fake interpreter context: `ScriptCore.Route.Plan < Sims3.Gameplay.Actors.Sim+GroupChatB.RouteToGroupTalk < ?` (bad `MonoMethod` = `?`), frame limit, `RfbNote` writes the stack line only with `LogFallbackStack` set |
| `TestBudget` | `t_fbCapUs` caps an endless search with `budgetMode 0` (`budgetCapped`, `t_fbCapHit`), no cap = untouched |

## 5. A/B queue (not run)

`tools/harness/queues/freeze-fix-ab.json`: the 7 freeze-data jobs, each off then on, same save, seed 12345 and repro. Both arms `LogFallbackMs=20`, `LogFallbackStack=8`. ON = `FallbackAsync=1` + `SyncCapMs=1000`; OFF = both 0. Before the run: build 0.36.7 (`native/ts3native/build.cmd`), copy `native/ts3native/out/ts3native.asi` to `game-copy/ts3native.asi.0367`, build and install ts3fixes from the same commit (`node tools/setup/build-fixes.ts`, install), since the foreign START is ts3fixes code. `minCounters 73` refuses an older asi. 14 jobs, ~3.5-4 h of game time; noisy-machine rule: correctness only unless run clean.

Read per job: `sync plan` lines (count, max and sum of ms, reasons, `capped`), the script stack lines (which managed callers are `Foreign` vs `NoStart`), the `route fallback:` counter line, `fbActiveTrip` (must be 0), watchdogs (0), crashes (0). Decision rules: ON keeps the max sync plan <= ~1.1 s in every job and cuts the sum; the cap's share is the `capped` lines (if the multi-second plans are mostly `NoStart` + `capped`, the cap is what fixes them and the stack lines say which callers to look at next); `Foreign` lines in OFF that disappear in ON measure part (a).

## 5a. A/B queue 2 (M1Retry, not run)

`tools/harness/queues/freeze-fix-ab2.json`: BP play (12 min) off then on, BP big crowd (8 min) on then off (swapped start), seed 12345. Both arms `FallbackAsync=1`, `SyncCapMs=0`, `LogFallbackMs=20`, `LogFallbackStack=8`; only `M1Retry` differs. asi: build this branch, copy `native/ts3native/out/ts3native.asi` to `game-copy/ts3native.asi.m1retry` (`minCounters 76`; `TS3NATIVE_VERSION` unchanged). ts3fixes unchanged. Read: `M1Pending` sync lines off vs on (on should drop the busy ones; give-ups show as `M1Pending` lines and in `fbRetryGaveUp`), the `route fallback retry:` line, `fbActiveTrip` 0, watchdogs 0, crashes 0. 4 jobs, ~1 h of game time.

## 6. Effort

Built in ~3 h (agent, offline). Game runs: the A/B queue (14 jobs). If it passes: a second clean run before turning `FallbackAsync` on by default (crash rule: 2 clean runs); `SyncCapMs` needs a separate decision (it changes route results).

M1Retry follow-up (§2.6): built in ~1 h (agent, offline). Game runs: queue 2 (4 jobs).

## 7. Los routes (ForcePhysicsBasedRaycast): study, design only

**Why I-105-3 keeps them on the sim thread** [verified, docs/105 §1 and §9, docs/94 §17.9]: goal building of a radial-range destination calls `World_CanSeeObject 0x789DD0` for each candidate goal when the route option `ForcePhysicsBasedRaycast` (`0x2000000`) is set. When the target is above the lot's display level it **raises** the display level (`lot+0x39C`, plain store) and rewrites bit `0x10000` of every level group word (`PhysShape_SetLevelEnableBit 0x681F20`, non-atomic `or`/`and`) before the rays, and **restores** both after, with a camera call on the restore. Floor buttons, picks, camera, scene updates and script ICs read those without `+0x918`. On the worker that is a lost-update race (a player floor change inside the job window is overwritten by the worker's quiet restore), not a crash. The value probe of 2026-10-18 saw 400 such worker calls before the refusal existed.

**How often** [verified, `probe-out/queue/freeze-data-2026-10-20-*` and `freeze-fix-ab-2026-10-20-*` logs and `-native.json`]: `arLosRefused` 228 of 16,800 STARTs in BP play (12 min), 163 / 10,253 BP big crowd, 150 / 4,357 SV big crowd, 30-81 in the 6-min repros: about 1-3% of STARTs. Only **one** Los plan per run reaches the 20 ms log line (53, 54, 59, 130 ms); the rest are short. The logged script stacks are `ViewObjects.RouteToObject < ViewObjects.CreateRouteToObject < RouteBackoffHook.Plan` (a view-object interaction: route to a spot that can see the object), own task. So Los is a small freeze source: about one 50-130 ms plan per 10 minutes of play.

| Option | What | Verdict |
|---|---|---|
| A. Refuse only when a raise will happen | START reads the destination's target (`+0x50/+0x54`), its lot and level, and the lot's `+0x39C`; plan async when target level <= display level (the test is read-only then) | **Not safe alone**: the player can lower the floor during the job, then the worker raises after all; needs B's guard. Since lots start at level 0 (docs/107 §5.2), most upper-floor targets raise anyway. |
| B. Thread-local display level on the worker | Detour `Lot_SetDisplayLevel 0xAC0570` on the worker inside `World_CanSeeObject` (record `{lot, level}` per thread, write nothing; no camera call) and the ray leaf visitor `0x680F80` (with an override, compute the level bit of the shape's group from the lot's level table instead of reading word `+0x2C`) | Correct (no shared write). Needs the group-to-level map per lot (deque `lot+0x378`, docs/105 §9.1 emulator spec) and a detour on a hot physics path. ~6-10 h build + selftests, 2 live jobs. |
| C. Snapshot the visibility answers | Sim thread builds the goals before START, the worker searches with them | Splits `Route_PlanCommon` (goal generation and search are one IC call); A10-scale change. Not worth it at this rate. |
| D. Keep sync, cap | Today; `SyncCapMs` bounds them | **Chosen.** |

**Verdict:** Los stays synchronous (I-105-3 unchanged, nothing trivially safe). The raycast part can only leave the sim thread with option B; at ~1 logged plan of <= 130 ms per 10 min it does not pay before the multi-second `NoStart`/`Foreign` plans and `M1Pending` are gone. Revisit when the freeze logs show Los as the largest remaining reason.

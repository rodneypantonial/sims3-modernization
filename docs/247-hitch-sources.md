# 247. What `EventQueue.GetNextEvent` hitch time is, and what the longest hitches are (v0.2.7)

Static triage, no game run, no build. Data: `v027-numbers-final-2026-11-05` (v0.2.7, ts3native 0.36.168, 2 runs of 10 min per world, 22:33-23:42 UTC), `hitches.jsonl`, `frames.csv`, `seconds.csv`, `freezes.jsonl`, ts3native logs. Baseline comparison: `v027-numbers-clean-2026-11-05-*-baseline-clean-*`. Run offsets (`+119 s`) count from the first `seconds.csv` row. Tags: **[verified]** code or disassembly read, **[measured]** from these runs, **[inferred]** reasoning, not proven. Ledger: docs/51 §437.

## 1. Result

- **`EventQueue.GetNextEvent` costs nothing.** It is where a Sim task goes to sleep. The time is the run before that sleep. On IP 87% of it (49.2 of 56.5 s) is one run: after `GetInBoatRouteAction` fades the Sim in, `RoutingComponent.DoRoute` calls `Route.ReplanFromPoint` **synchronously on the sim thread** [measured, verified]. It is in-game stutter from boats, not an event backlog.
- **It is EA's path and it is not new.** Baseline has the same share (IP 35-37%). The async route job already built for it (`[RouteAsync] ForeignKinds=4`, docs/176) is off in the release ini, and `Kinds=0`, so all replans stay sync.
- **The longest hitches have different causes from the largest total.** Worst case by cause (§4): world lot alarm pass 956 ms, locomotion waits 390 ms, Sim runs ending at `AsyncWait` 383 ms, Overwatch Sim reset 439 ms, boat replans 334 ms. Only the boat replan is fully named by this data.
- **The 200 ms frames are not a timer, Sleep or present wait.** They are one service call: `CAS/SimService` takes 182-185 ms on the main thread [measured]. They do not line up with sim hitches, and they are in the Baseline too. Which build state takes the time is not decided (§5).

## 2. What the `to` and `from` fields mean [verified]

`tools/frida/stutter-profile.js` (CModule, docs/166): a run is timed from entry to exit of the task resume `0xD7F000`. `from` = the saved frames at resume, read on entry. `to` = the frames the yield save `0xE53620` just wrote, read at its return. So `ms` is the whole run **between** the two. Neither frame is where the time went: `from` is where the task slept, `to` is where it slept next. The field is 3 frames deep. The prior aggregate grouped by `to`, which is why a sleep point looked like a cost.

## 3. Q1: `EventQueue.GetNextEvent`

### 3.1 What it is [verified, decompiled scripts]

`ScriptCore.EventQueue.GetNextEvent` < `StateMachineClient.GetNextEvent` < `StateMachineClient.WaitNextEvent`. This is the per-state-machine (SACS animation) event queue, not `EventTracker`. `StateMachineClient.RequestState` (yield form) loops on `WaitNextEvent`; with an empty queue `GetNextEvent(wait)` stores `mSleepingTask` and calls `Simulator.Sleep(uint.MaxValue)`, and the native callback `OnNativeEvent` wakes it. The loop only reads event ids and updates filters. It runs no listeners: opportunity and achievement listeners (`EventTracker`) are not on this path. So no event type or listener runs under it, and the candidates in the brief (EventTracker backlog, listeners) are out. ts3fixes has no hook on `EventQueue` or `GetNextEvent`; its `StateMachineClient` hooks are unrelated (`BookCarry.cs`).

### 3.2 What the time really is [measured]

Iterations >= 100 ms, both runs, whole 10 min (all ms sums of the kept top 5 runs per iteration):

| world | iterations | wall ms | `to` = GetNextEvent ms | share of wall | `from` = GetNextEvent ms |
|---|---|---|---|---|---|
| BP | 281 | 37,256 | 1,709 | 4.6% | 1,234 |
| IP | 1,081 | 165,049 | 56,537 | 34.3% | 7,110 |
| SV | 166 | 25,384 | 1,185 | 4.7% | 536 |

IP runs that end in `GetNextEvent`, by where they resumed:

| `from` -> `to` | runs | ms | max ms |
|---|---|---|---|
| `FadeIn` < `GetInBoatRouteAction.PerformAction` < `DoRoute` -> GetNextEvent | 375 | 49,163 | 334 |
| `AsyncWait` -> GetNextEvent | 34 | 1,893 | 178 |
| GetNextEvent -> GetNextEvent | 48 | 2,352 | 190 |

All runs from `GetInBoatRouteAction` to GetNextEvent over any length (503, 57.1 s, also under 100 ms iterations): `route` 52.8 s of them, correlation run ms to `route` 0.98, the rest p50 8 ms, p90 13 ms. All route time is on the sim thread, `rtPlanWait` 0 because `[HitchAttr]` was off. `byEntry`: `Route_ReplanFromPosition` 609 calls 43.7 s, `Route_PlanFromPoint` 114 calls 9.0 s. Per run p50 99 ms, p90 189 ms, max 334 ms. About 25-28 such runs per minute.

### 3.3 Why this run, and why IP [verified code, measured counts]

`GetInBoatRouteAction.PerformAction` places the boat, fades the Sim out, puts it in the boat, `FadeIn(yield: true)`, sets `Route.Follower = boat.Proxy` and `BeginAsBoat`, and always returns `ContinueAndPopPathAndReplan`. `DoRoute` then calls `ReplanFromPoint(RoutingParent.PositionOnFloor)` and pushes the new actions. The task sleeps again at the first animation wait of the new route, which is the `to` frame.

The plan is sync because ts3fixes sees follower = boat, not the task's Sim, so `AsyncEligible` is false, and ts3native has `route async A10 off (Kinds=0, ForeignKinds=0)` (log line in every run). `route kind deadlines` shows `own ReplanFromPosition 0` and `A10 foreign 0` jobs.

IP only because only IP Sims ride boats in these saves: runs from `GetInBoatRouteAction` BP 8, SV 0, IP 552. World route time `seconds.csv`: IP 83-93 ms/s, BP 38-52, SV 13-17. Community reports point the same way (water taxi and houseboat routing in Isla Paradiso, player threads only, no fix that touches this call).

### 3.4 Existing coverage

- **Ours:** docs/151 ranked this source (S1, IP 62 ms/s) and inferred get-**out** (I-151-2); §3.2 shows get-**in** is the large part in this run. D1 `legreplanskip` hooks only `BoatFollowSubPathRouteAction` and `VehicleFollowSubPathRouteAction`, and requires the follower to stay the Sim, so it does not apply here. docs/176 built the foreign async job for exactly this shape. I-176-3 said "most likely the boat case"; this data confirms that task and call site.
- **NRaas:** GoHere's `RoutingComponentEx.DoRoute` copy keeps the same `ReplanFromPoint` call; the frames here show EA's `DoRoute`. No NRaas fix.
- **Web:** one search, player threads about houseboats and water taxis only. Nothing to log in docs/24.

## 4. Q2: longest sim-iteration hitches [measured]

Times are UTC. Stage ms from the hitch line; `route` is nested inside `threaded`. `loco` = locomotion. All were visible: the publish gap in `freezes.jsonl` equals the wall time within ~10 ms.

Nothing else was seen in those seconds: `gcForced` 0, longest GC mark 17 ms, `steps` 10, no save or harness step in the queue log. The lot columns of `seconds.csv` are 0 in every row of every run of this job, so they say nothing about lot loads.

### BP (max 967)

| # | run | UTC | +s | wall | stages | task (ms) `from` -> `to` |
|---|---|---|---|---|---|---|
| 1 | 1 | 22:36:50 | 119 | 967 | threaded 957 | `WorldLot` 956 `Lot.Simulate` -> `Lot.Simulate` |
| 2 | 2 | 22:47:32 | 61 | 511 | threaded 500 | `WorldLot` 494, same |
| 3 | 2 | 22:47:09 | 38 | 491 | threaded 478 | `WorldLot` 478, same |
| 4 | 2 | 22:48:33 | 122 | 396 | threaded 387 | `WorldLot` 381, same |
| 5 | 1 | 22:41:55 | 424 | 250 | loco 187, threaded 58, route 32 | `UpdateTrafficTask` 34 |
| 6 | 1 | 22:44:19 | 568 | 229 | loco 176, threaded 44 | Sim `DoInteraction` -> `AsyncWait` 30 |
| 7 | 1 | 22:40:03 | 312 | 197 | threaded 179, route 13 | `ScriptProxy` no frames 91, 52; one-shot -> `AgingState.Pre` 28 |
| 8 | 1 | 22:44:37 | 586 | 191 | threaded 117, loco 67 | Sim `DoInteraction` -> `AsyncWait` 48, 23 |
| 9 | 2 | 22:55:21 | 530 | 189 | loco 117, threaded 66 | Sim `WaitForExitReason` (`AcquireLane`) 46 |
| 10 | 2 | 22:53:12 | 401 | 186 | loco 157, threaded 19 | none over 4 |

### IP (max 427)

| # | run | UTC | +s | wall | stages | task (ms) `from` -> `to` |
|---|---|---|---|---|---|---|
| 1 | 1 | 23:06:57 | 528 | 427 | threaded 226, loco 196 | Sim `AsyncWait` -> `OnAboutToStartFollowingRoute` 222 |
| 2 | 1 | 23:00:33 | 144 | 418 | threaded 390, loco 24 | Sim `DoInteraction` -> `AsyncWait` 383 |
| 3 | 2 | 23:15:01 | 314 | 413 | loco 390, threaded 17 | none over 5 |
| 4 | 1 | 23:00:32 | 143 | 409 | threaded 295, loco 109 | Sim `DoInteraction` -> `AsyncWait` 209, 70 |
| 5 | 2 | 23:10:09 | 22 | 396 | loco 217, threaded 172 | Sim GetNextEvent -> `AsyncWait` 170 |
| 6 | 1 | 23:02:35 | 266 | 385 | threaded 273, loco 107, route 142 | Sim `AsyncWait` -> `OnAboutToStartFollowingRoute` 265 |
| 7 | 2 | 23:12:05 | 137 | 382 | threaded 355, loco 20 | Sim `DoInteraction` -> `AsyncWait` 292, 60 |
| 8 | 2 | 23:10:07 | 20 | 380 | threaded 349, loco 25 | Sim `DoInteraction` -> `AsyncWait` 258, 82 |
| 9 | 1 | 23:00:32 | 143 | 377 | threaded 355, loco 14 | Sim `DoInteraction` -> `AsyncWait` 303, 42 |
| 10 | 2 | 23:12:27 | 159 | 364 | threaded 358 | `ScriptProxy` no frames 346 |

### SV (max 557)

| # | run | UTC | +s | wall | stages | task (ms) `from` -> `to` |
|---|---|---|---|---|---|---|
| 1 | 1 | 23:26:16 | 285 | 557 | threaded 285, loco 267 | `SimUpdate.Simulate` 280 |
| 2 | 1 | 23:27:36 | 366 | 468 | taskObjects 440 | `OwResetHook.OnPerform` 439, resumed in NRaas `ResetSimTask`, ended |
| 3 | 2 | 23:33:24 | 16 | 454 | taskObjects 430 | same 427 |
| 4 | 1 | 23:24:00 | 150 | 336 | loco 323 | none over 3 |
| 5 | 2 | 23:38:14 | 305 | 315 | threaded 307 | one-shot (fresh) -> `AsyncWait` 303 |
| 6 | 1 | 23:26:07 | 277 | 312 | threaded 304 | `WorldLot` 298 |
| 7 | 2 | 23:36:47 | 218 | 288 | threaded 281 | Sim `FollowRouteAction.PerformRoute` -> `AsyncWait` 279 |
| 8 | 1 | 23:25:34 | 244 | 286 | threaded 160, loco 117 | Sim `AsyncWait` -> `OnAboutToStartFollowingRoute` 152 |
| 9 | 2 | 23:38:56 | 347 | 271 | threaded 139, loco 126 | same 133 |
| 10 | 2 | 23:37:38 | 270 | 264 | loco 245, threaded 13 | none over 3 |

**Same site between runs:** BP `WorldLot` at +119 and +122 (956, 381), and Baseline at +126 (895): a scheduled event at the same sim time [measured time, inferred alarm]. IP `DoInteraction` -> `AsyncWait` in both runs, in bursts of 2-3 back-to-back iterations (23:00:32-33, 23:10:07-09). SV `OwResetHook` once per run at different times.

### Ranked by worst-case ms

| rank | cause | worst | where | how many | status |
|---|---|---|---|---|---|
| 1 | **World lot task pass** (`Lot.Simulate`: world `AlarmManager.Simulate`, then door, detail and display updates) in one run, no route | 956 run | BP 967; IP 316, SV 298; IP +5..+12 s after load | >= 100 ms: BP 7, IP 23, SV 6 | site verified, **which alarm unknown**. Baseline BP 895. Not ours |
| 2 | **Locomotion stage** with no route call | 390 | IP 413, SV 336 and half of 557 | >= 200 ms: IP 13, SV 5; >= 100 ms: BP 9, IP 120, SV 37 | wait mechanism inferred from docs/96 §4.4, see below |
| 3 | **Overwatch stuck-Sim reset** resuming in `ResetSimTask` | 439 | SV 468, 454 | 2 of 2 runs | site measured, body unknown. Baseline max 44 ms in 5 runs |
| 4 | **Sim run ending at `AsyncWait`** with `route` ~0 (`DoInteraction`, `FollowRoute`, one-shot) | 383 | IP 418, SV 315 | `DoInteraction` >= 100 ms: IP 24, SV 6, BP 4 | **unnamed**, see below |
| 5 | **`ScriptProxy` run, no frames** (script invoke, not a resumed task) | 346 | IP 364; `: Dispose` form 279 | IP 5 | unnamed |
| 6 | **Boat get-in sync replan** | 334 | IP 341 | >= 100 ms: 245 runs, 37.4 s | named, §3 |
| 7 | **Run after a plan** (`AsyncWait` -> `OnAboutToStartFollowingRoute`) with `route` ~0 | 280 | IP 427 | IP 71 runs, 10.2 s | unnamed |
| 8 | **`SimUpdate.Simulate`** | 280 | SV 557 | 1 | see below |

**Locomotion.** The native stage rose with async routing: maximum per run Baseline BP 6, SV 5-30, IP 52-112; v0.2.7 BP 157-187, SV 245-323, IP 235-390 [measured]. That fits the steering wait for `+0x918` while a job holds it (docs/96 §4.4, measured there with stacks). Here it is **inferred**: `[HitchAttr]` was off, so every `rt*` field is 0. Longest own job per run 173-344 ms, 5-14 own jobs >= 200 ms in IP and SV. So this is the tail v0.2.7 trades for removing 1.5-2.3 s plans (Baseline max 781-2,321 ms against 427-967).

**`SimUpdate` 280 + loco 267 in one iteration (SV top).** The run's `route jobs sim waits` maximum is 278 ms, close to the 280 ms run, so a job wait is possible [inferred, one match]. The two parts add to one hitch, so it could be the same long job seen twice.

**Runs ending at `AsyncWait` with no route time.** The async plan's job is not in `route`, so the time is before START: script work, a lock wait, or both. IP sim waits max 182-198 ms, below the 383 ms run, so a job wait alone does not explain it [measured]. PLAN's open "1.1-1.3 s Sim stall ending at `AsyncWait`" looks like the same family [inferred]. Three frames are not enough to name it.

**Share by largest part,** iterations >= 200 ms: BP 6 (world lot 4, loco 2); IP 186 (route 62, loco 33, world lot 10, mixed 81); SV 27 (loco 9, world lot 2, mixed 16).

## 5. Longest frames [measured unless tagged]

| world | frames >= 200 ms per run | run p99.9 frame ms |
|---|---|---|
| BP | 1, 0 | 75, 70 |
| IP | 24, 31 | 56, 200 |
| SV | 73, 65 | 206, 204 |

- **Where the time is.** In every >= 150 ms frame on IP and SV, `svcMs` is the whole excess (median 189): the `svc1` slot is `CAS/SimService`, median 184 ms. Idle ~10.7, draw ~2.3, present 0.12, begin 0.5 ms are normal. BP's five long frames are mixed (`World/Service` 85-140, one `CAS/SimService` 202).
- **Very narrow.** In SV 182-185 ms holds most samples (run 1: 62 of 76 stalls in 181-185 ms). Nothing sits between ~90 and ~165 ms. Frame total = 184 + the normal frame = the observed 200-205 ms. A few sit at 195-214 ms.
- **Not sim hitches.** Overlap with a sim iteration >= 50 ms: stalls 7-29%, random frames 8-26%. Same for a `SimBuilderTask`/`SetOutfit` run in the 3 s before: stalls 7-21%, random 18-25%. Never two in a row. Gap median 4-17 s; steady per minute. `freezes.jsonl` overlaps them because the main thread's stall delays publishes.
- **Not new, not ours.** Baseline: SV 79-103, IP 10-26, BP 0-4 per run. `baseline-true` SV 86. Seen back to 2026-10-22 profiles. ts3native has no hook in SimService update (the only near code is the crash guard at `0x5EE1E0`). The D3D9On12 runs were BP only (0-3 per run), so they say nothing on DXVK.
- **No fixed wait found.** `SimService_Update 0x5F0E50` [verified]: no Sleep and no timed wait in the body; a QPC deadline that only ends the loop between steps, and `[+0x139]` 0 means no deadline. In the direct-call closure (depth 6, 1,057 functions) the only blocking primitive is `SimOutfit_LoadParts 0x5E84D0` -> `JobManager_Wait` -> `EASemaphore_Wait 0x4E2760`. Vtable calls are **not** in that closure, so D3D calls are not excluded. ts3native's only `Sleep(200)` outside tests is `saveslim.cpp` save retries, not in play.
- **Which state (weak).** Old main-thread stacks (5 Hz, 2026-10-15/16/22, BP and IP, not aligned to these stalls, 643 samples inside the update): 77% below state 4 `0x5EC6D0` (loader step: `0x5D9DC0`, `0x5DA0C0`, in the model builder range), 8% state 7 `0x5F06B0`; 71% game code, 24% OS wait leaf, 5% driver [measured, but not of the 184 ms stall itself].

**Verdict:** a fixed-size step of one outfit or model build on the main thread, or a wait inside it [inferred]. The tightness argues for fixed work or a fixed wait, and this data cannot tell which. It is EA code path, present without our build, and a separate problem from the sim hitches: a 200 ms camera and render stall roughly every 5-15 s on SV.

## 6. Fix design (not built): boat replan

1. **Turn on what exists:** `[RouteAsync] ForeignKinds=4`. The Sim's task sleeps in `AsyncWait` while the worker plans; the Sim is in the boat and faded in, the action is between route actions, so nothing moves it [inferred, I-247-4]. ts3native refuses if the route is followed (`afActive`) and falls back to sync.
2. **Gain if the wait is not replaced:** subtracting `ReplanFromPosition` time from each hitch, IP iterations >= 100 ms 1,081 -> 666, >= 200 ms 186 -> 125, about 36 ms/s off the sim thread [measured subtraction, gain inferred]. No effect on BP or SV.
3. **Risk:** the bundle with ForeignKinds was worse in `ip-locktaker-defer-ab` (10 -> 16 freezes, max 929 -> 3,549, docs/release-notes/v0.1.5-dev.md), but ForeignKinds alone was never measured there. A 100-330 ms job holds `+0x918`, so §4 rank 2 would grow: this is the moved-waits case. Read `locomotion` and `rtLock` with it.
4. **Not valid:** extending `legreplanskip` to get-in. The follower changes to the boat here, so D1's equivalence does not hold.
5. **Order:** verify first with `ip-foreign-replan-verify` (`tools/harness/queues/foreign-replan.json`, exists), then a natural IP pair with the job off and on. Judge by hitch counts, p99.9 and max.

## 7. Logging to decide the rest

Built: §9. The `alarmtime` threshold is 20 ms, not 50.

No build is needed for the first three.

| open question | what to run | reads |
|---|---|---|
| Locomotion, `AsyncWait` runs: job wait or work | `[HitchAttr] Enabled=1` (off in the numbers job; `rt*`, `rtMaxKey`), 1 run per world | `hitch-attr-report.ts` |
| World lot, `AsyncWait` start, `ScriptProxy` runs: which script | `profile-world.ts` without `--no-samplers` (the numbers job logged `managed sampler 0 s`, `simstack` empty): correctness run only, samplers pause the sim thread. BP is enough for world lot: the event is at ~+120 s and the managed window starts ~57 s after the first row (`worst-hitches.ts`) | `worst-hitches.ts` |
| 184 ms stall | SV, `--no-samplers --mainstack` (main-thread stacks for the whole window; the main thread is suspended per sample, so frame cause only) | stacks in frames >= 180 ms |
| World lot, exact alarm | new ts3fixes switch `alarmtime` (off, observe): one line for each alarm callback >= 50 ms, method name, ms, sim time, in `AlarmManager.Simulate`. Only if samplers do not catch it | ts3fixes log |
| 184 ms stall, exact state | new `frame-times.js` option `svcsplit`: time `0x5EEFB0`, `0x5EC550`, `0x5EBAE0`, `0x5EC6D0`, `0x5DE400`, `0x5D2750`, `0x5F06B0`, `0x5DC800`, `0x5EBC50`, `0x5FE1A0` and `EASemaphore_Wait 0x4E2760` inside `SimService_Update`, write the top one per frame. Only if main stacks do not decide | frames.csv |
| Longer task stacks | `stutter-profile.js` keeps 3 frames for `from`/`to`; `frames()` could keep 6 at the cost of more names per hitch line | hitches.jsonl |

## 8. Not verified

- Why `ReplanFromPoint` from a boat costs ~100-300 ms here (water or world A\*, distance): not split in this data.
- Whether `afActive` refuses the boat replan (I-176-5). The static read says the route is not followed at that point; no run has shown it.
- All ms sums are the kept top 5 runs per iteration (`taskDropped` not added back), so shares are lower bounds.
- `overwatchstucknotice` wraps the reset, but what took 430 ms inside it was not seen. Stuck Sims stay log-only (no research).

## 9. Cause logging (built, not run)

Branch `feature/hitch-cause-logging`, pair `*.hitchlog` (ts3native 0.36.174), queue `tools/harness/queues/hitch-cause.json`. All off by default: the hooks need the tuning `kHitchCauseHooks` (False in every release package; True only in `ts3fixes.package.hitchlog`), then the switches `alarmtime`, `boatreplanlog`, `owresettime`. Read a run with `node tools/harness/hitch-cause-report.ts <ts3native.log> [--frames <frames.csv>]`. Lines go through `DiagLine` to `ts3native.log`, 120 per minute (`hitchcause_capped` counts the rest). Counters 826-835, `patches` names `alarmtime_*`, `boatreplan_*`, `owreset_*`, `hitchcause_capped`.

| target | switch or option | line or column | how |
|---|---|---|---|
| World lot pass | `alarmtime` | `alarmtime:` per alarm >= 20 ms: method, target, task, ms, sim time, `ended=run\|yield`. `lotpass:` per pass: alarms, top alarm, door, detail, `rest<=` | no swap of `AlarmManager.Simulate`. `AlarmManager` removes each due alarm from its `PriorityQueue` before the callback, so `PriorityQueue.RemoveAt` is the stamp: the next stamp closes the alarm before. `Lot.UpdateDoorPrivacy` and `Lot.UpdateDetailPriority` stamp the rest of the pass |
| Boat replan | `boatreplanlog` | `boatreplan:` ms, sync or async, result, caller, previous route action, Sim + `UfWhy`, boat seen, class seen or unseen, job could or no, why, route length, paths, distance, lot, goal lot. The sync plan line before it holds phases, planlocked retries, loops and water grid | leaves `RouteSrcBegin` and `RflPlan` of the existing plan hooks; `GetOption2` query `kWouldHi` asks ts3native what a foreign job would do, with no side effect |
| Overwatch reset | `owresettime` | `owreset:` which `ResetSimTask.Perform` body, ms with sleeps, tail, `InstantiateAtHome` ms, and the `OwNoticeSort` time | hooks with stubs, both can sleep |
| Locomotion with no route | none new | `[HitchAttr] Enabled=1 Holders=1`, `rt*` | existing switches cover `+0x918` |
| `AsyncWait`, `ScriptProxy` runs | none new | hitches.jsonl: 8 tasks per iteration, `fromMore`, `toMore` frames 4-6, `entry` for runs with no frames | `stutter-profile.js` |
| 184 ms frames | `--svcsplit`, job `profile.svcSplit` | frames.csv `svcTop,svcTopMs` | 11 calls of `SimService_Update`, §7 list |

Swap audit: `PriorityQueue.RemoveAt`, `Lot.UpdateDoorPrivacy`, `Lot.UpdateDetailPriority` do not yield [verified: `swap-stack-audit.ts --recompute`]. `AlarmManager.Simulate` is not swapped. `ResetSimTask.Perform` and `InstantiateAtHome` are mod targets with stubs. `Lot.UpdateNumZombiesOnLot` was dropped as a stamp: it reaches `Simulator.Sleep`. So nothing stamps the display level and `UpdateReactions` (which yields): `rest<=` runs to the next stamp of any lot, an upper bound that can hold other tasks' runs.

An alarm that sleeps is closed by the next stamp of another task (`ended=yield`): its ms run to that stamp and work after the sleep is not in it. Delegates are not followed by the audit, so "does not yield" means no direct path.

**Which path sees the boat replan [verified: code, `managed-callgraph.ts`]:** `DoRoute` itself is not hooked. After `ContinueAndPopPathAndReplan` it calls `Route.ReplanFromPoint`, so the plan reaches `RouteBackoffHook.ReplanFromPointHook`, `RouteSrcBegin`, then `UfPlan(3, p)`. `UfPlanBody` takes kind 0 in `unseenfbpre`, and `proxy.Target as Sim` is null because `Route.Follower` is the boat by then, so `[UnseenFallback]` returns false before `UfWhy`. `UfCarOrBoat` and `UfTeleport` (kind 0, own task) refuse it as well. Next comes `ReplanFromPointAsync`: `AsyncEligible` is false, the foreign path runs only with `ForeignKinds=4`.

**Where a teleport could be gated [inferred, not built]:** `GetInBoatRouteAction.PerformAction`, `Sim.GetBoatForGetInBoatRouteAction`, `RoutingComponent.PushActionsForRoute` and `GetRouteActionForSubPath` all reach a yield: no swap there. `GetInBoatRouteAction..ctor` does not yield, but it can only mark the route. No new swap is needed: the plan hook path already holds the Sim, the route and the classifier, so a branch for kind 3 with a boat follower at the top of `UfPlanBody`, or in the leaf `RouteSrcBegin`, sees exactly this replan after the Sim is in the boat. Changing the IL of a hook that can sit on a saved stack refuses that frame once on the first load after the update (docs/242), so a leaf is the safer place. The boat ride itself still has to be skipped; that is a design question for the teleport work.

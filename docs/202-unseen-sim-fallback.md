# Live-mode fallback for unseen Sims ("hitch guard")

2026-10-26. Rodney approved: in **live mode only**, no freeze >= 300 ms may come from routing work for a Sim the player cannot see; target cap ~100-150 ms per event. Remaining hitches should come only from Sims the player can see ("then it is understandable the PC slows down"). Build/Buy, CAS, Edit Town, loading, saving and travel transitions are out of scope.

Design + build of phases B and A (ts3native 0.36.89, ts3fixes switches `unseenfbstuck` / `unseenfbplan` / `unseenfbteleport`, all **off**), selftests only, **no game run**. Ledger §366. Counters: ts3fixes 303-312, ts3native v138 `uf*`. Queue `tools/harness/queues/unseen-fallback.json` (dry-run only). **Phases C1-C4 built 2026-10-26** (§3.4.1: ts3native 0.36.90 `[UnseenFallback] Sites`, counters v139 `ufc*`, ts3fixes `unseenfbsites` 323-325, all off, selftest only, no game run; ledger §367; queue `tools/harness/queues/unseen-fallback-c.json`).

Tags: [measured] = log or tool output; [verified] = disassembly, decompiled script code or an earlier verified run; [inferred] = joined from design docs, to confirm in game.

## 1. What the hitches are (inputs)

From docs/196 (after P6, release defaults) [measured there]:

| World | Cause | >= 300 ms per 10 min | >= 1 s | Unseen share known? |
|---|---|---|---|---|
| SV | stuck-check probe plans, sync on the sim (`StuckCheckDrain`, Foreign, `nojob`) | 4.2 | 2.4 (all SV >= 1 s) | no; the 3 AM check runs for every actor that did not move (townies asleep across town) [inferred: mostly unseen] |
| IP + SV | sim waits behind the running route job (`+0x918`, gates, destroy) | IP 6.0, SV 3.1 | 0 | no; the wait lasts as long as the rest of the job (SV 464 ms wait behind a 486 ms job) [measured] |
| IP | sync `ReplanFromPosition` / `Replan` / `Route_Plan` on the sim | 3.4 | 1 | no |
| IP, SV | locomotion stage, no wait key | IP 1.7, SV 1.4 | 0 | no |

None of these runs split the cause by "seen / unseen" Sim. `[UnseenProbe]` (docs/143 §5, built, queue `unseen-split.json` not run) can: §5 below.

**Key point for the design [inferred from docs/196 §3 #2 and docs/197 §1]:** a wait behind a route job is caused by that job's **follower**, not by the Sim that waits. So "routing work for an unseen Sim" = (a) a sync plan whose route follower is unseen, (b) a route job whose follower is unseen (every sim-thread `+0x918` taker waits for it), (c) the stuck check's throwaway plans for an unseen Sim. One per-route deadline on (a) and (b) caps every wait site (steering, avoidance, slots, placement, gates) behind an unseen Sim's job at once, without touching the sites. The site-level fallbacks (§3.3) are then only for the rest: a visible waiter blocked by... nothing unseen (allowed by the rule), or an unseen waiter blocked by a visible Sim's job (allowed: the cause is visible).

## 2. Scope gate: who counts as "unseen"

Decided in ts3fixes (C#), where every input exists; ts3native only acts on a mark for one route (§3.1). One rule (`UnseenFallback.cs` `UfWhy`, reasons counted):

| # | Test | Source | Why |
|---|---|---|---|
| 0 | live mode: `GameStates.IsLiveState` (in-world substate id 0 = `LiveModeState`) and not `IsTravelling`, not `IsWorldShuttingDown` | [verified, decompiled `GameStates.IsLiveState`: `GetInWorldSubState().StateId == 0`; Build, Buy, CAS and Edit Town are other substates] | out-of-scope modes never act; loading has no in-world substate (false); saving runs from live mode but the sim does not tick while it runs [inferred] |
| 1 | the Sim exists, not destroyed, `SimDescription` set | - | |
| 2 | not selectable, not in the active household | `IsSelectable`, `Household == Household.ActiveHousehold` | never the player's Sims (selected Sim included) |
| 3 | not on a seen lot: not the **camera's lot** (the lot under the camera target: `LotManager.GetLotAtPoint(CameraController.GetTarget())`, the script's own point -> lot lookup via `World.GetLotLocation` [verified, decompiled]), not the active household's lot, and the lot's bounding circle (centre `GetCenterPosition`, radius to its farthest `Corners` point) not in view by the §2.1 query | ts3fixes `UfLotSeen` (cached per sim tick) | replaces the first build's `LotManager.ActiveLot` (inferred, dropped) |
| 4 | not on screen: `World.IsObjectOnScreen(sim)` false | EA's own test (`IC_World_IsObjectOnScreenImpl 0x78AAB0`); EA's per-agent on-screen byte `+0xC8` is the same frustum source for walking Sims [inferred, docs/143 §3] | the brief's "EA `+0xC8` off": read through the script call, which also covers Sims with no steering agent |
| 5 | far from viewers: the §2.1 camera query says unseen for a 3 m sphere at the Sim (outside the frustum and outside the reach `max(80 m, 2 |cam y - target y|)` of camera position and target), no map view, and 80 m from every active-household Sim | ts3native `UfCamMsg` + `FarFromViewers` | matches ts3native's `[UnseenThrottle]` classifier + the viewer table |
| 6 | posture: not riding or ridden, not in a vehicle, not carried, not carrying a child / pet / object | `IsInRidingPosture`, `IsInBeingRiddenPosture`, `Parent is Vehicle`, `Parent is Sim`, posture `Satisfies(CarryingChild / CarryingPet / CarryingObject)` | their routes drive another object too |
| 7 | not interacting with a visible Sim: the current interaction's target (when a Sim) passes 2, 4 and 5 | `CurrentInteraction.Target` | a social with a visible Sim is seen through that Sim |

### 2.1 Camera checks (built, ts3native `UfCamMsg`)

The camera is read where `[UnseenProbe]` reads it (docs/143 §5, verified there): `Camera_GetPosition 0x73D410`, `Camera_GetTarget 0x73D480`, the frustum of `0x96B850` and its sphere test `0x68D130` (`UnRefreshCamera`), on the sim thread (ts3fixes asks from script calls, which run there), cached 30 ms. EA's per-agent on-screen byte (`agent+0xC8`, `0x954240` -> `0x980E00`, 3x the model bounds) uses the same frustum; a query passes a radius instead (3 m for a Sim or a teleport goal, the bounding circle for a lot). Query over the 0x83 channel: codes 3/4/5 = centre x/y/z, 6 = radius, answer 1 = unseen for sure. "Seen" is the default for every unknown (no camera, incomplete query, older ts3native: nothing acts).

| Case | Answer |
|---|---|
| sphere in the frustum | seen |
| sphere's nearest point inside `max(80 m, 2 |cam y - target y|)` of the camera position or target | seen |
| wide / zoomed-out camera: reach >= 240 m (camera 120 m+ above its target) | everything seen |
| map view (`CameraController.IsMapViewModeEnabled`, checked in ts3fixes) | everything seen |
| camera lot, active household lot, or a lot whose bounding circle is in view | Sims on it seen (rule 3) |

Teleport goal (§3.2): the goal point (3 m) and its lot (`GetLotAtPoint(goal)`: not the camera's lot, circle not in view) must both be unseen, checked again right before the move together with the Sim's own rule (same tick). D / D-arrive / D-leave re-run both checks at every hold wake-up and right before their move (§3.5-§3.6), and test hand-off points the same way.

Rate limit per Sim (§3.2): after a cut plan that was not recovered by a teleport, the same Sim's plans to the same 1 m destination cell fail at once for 1.5 s real time (no search); a Sim already cut 4 times in 10 s is left alone for the rest of that window (its plans run uncut, as without the switch) so a route the Sim must take is never failed forever.

Shortcut [inferred]: rule 7 reads only the current interaction's target, not linked or queued interactions; a crowd social with a visible Sim through a third Sim is not seen.

## 3. Sites

### 3.1 A: sync route plans and route jobs of unseen Sims (built, phase A)

**Owner Sim:** the route's follower (`Route.Follower`, the same object ts3native reads at route `+0x40/+0x44` [verified, docs/143 §5]). Every script plan funnels through ts3fixes' four `RouteBackoffHook` hooks (`Route.Plan`, `Replan`, `PlanFromPoint`, `ReplanFromPoint`; `ReplanFromPoint` is the script side of `IC_Route_ReplanFromPosition`) [verified, RouteBackoff.cs + decompiled ScriptCore.Route].

**Mark.** Before the plan, when `unseenfbplan` is on and the follower passes §2, ts3fixes sends `GetOption2` with `optHi` top byte `0x83` (bits 63 + 57 + 56, no RouteOption2 name), `optLo` 1 = MARK this route. ts3native (`unseenfb.cpp` `UfMsg`) remembers the handle (sim thread only) and answers 1 when `[UnseenFallback] Enabled=1`, `ufMode` 1 and the deadline exits are installed; else 0 (older ts3native and the game answer 0: the unnamed bit is false). The mark is used by the next of:

- **an async START** of that route (own, owner-task, foreign or A10 kind 1-3): the job gets `ufUs` from its start (the smaller of `ufUs` and any deadline it already had: KindDeadlines, FbJobCapMs, probe), through the exits PlanDeadlineMs already uses on the worker (world A* cost stubs, cell A* and water entry stubs; `g_pdWkTid`) [verified exits, docs/164 §7, docs/178 T1]. The sim thread therefore waits at most ~`ufUs` + the overrun behind an unseen Sim's job, at every `+0x918` site.
- **a sync IC** of that route on the sim (`SyncIc`: NoStart, Foreign, QueueFull, M1*, NoYield...): a deadline session with `ufUs` (or the smaller existing one), also for own-task plans that `PlanDeadlineOwnMs` 0 exempts. A stuck-check last round (`t_pdScH`) stays exempt (phase B keeps unseen stuck checks from planning at all).

Every exit answers "no path" the way the game's own no-path exit does, so the plan ends as an ordinary failed plan and the script caller runs its own failure branch [verified for these exits: docs/164 §7.2, `bp-plandeadline-ab` PASS, `stuckcheck-cap-verify` PASS]. Nothing new is written in game state; crash-safety is the existing exits'.

**Cut answer.** After the plan returns, ts3fixes asks `optLo` 2 = CUT?: ts3native answers 1 once when that route's last marked plan or job hit its deadline (set at session close on the sim, or at collect from the job's `capped` flag), and clears the mark either way, so a mark never outlives its plan.

**Not marked:** plans inside a stuck check (`sStuckIn`), our own route checks (`sInOwnCheck`: SafeSpot verdicts), `Sim.IsPointInLotSafelyRoutable` (its "false" would send the game to its safe-location logic), non-Sim followers (cars, boats: their driver Sim's rule applies to the driver's plans only), pets and horses.

Default `DeadlineMs` **300** (Rodney 2026-10-26, replacing the first build's 120), a player setting clamped to [175, 300] ms (175 = the lowest a player may set) at load and on every use (also when a test writes `unseenfbus` at runtime; a clamped ini value logs `unseenfb: DeadlineMs=<v> (clamped from <raw>)` once; docs/PLAYERS.md): with the measured overrun of the cut exits (docs/197: probe jobs cut at 300 ended at 303-395 ms, so up to ~100 ms late) a cut event at the default lasts ~300-400 ms [inferred]: it ends the multi-second waits but does not by itself meet the < 300 ms target; at 175 a cut event stays under ~275 ms [inferred]. The queue tests both (300 = release default, one job at 175), and the player picks the trade-off.

### 3.2 Recovery (built, phase A)

On a cut answer for an unseen Sim:

1. **Teleport (switch `unseenfbteleport`, off even when `unseenfbplan` is on):** only a `Route.Plan` (kind 0) from the Sim's **own** task (its interaction will follow the route), the Sim still passes §2 plus the trip shortcuts' `TownieUnseen` (standing posture, no tomb room), not a pet, the destination (`GetApproximateOriginalDestination`) valid, >= 5 m away, unseen with its lot by §2.1 (point and lot frustum + reach, not the camera's lot), and `route.IsPointRoutable(dest)` true (the game's own point test: an object position inside a footprint answers false, so object destinations are skipped) [inferred: `Route_IsPointRoutable` answers for the route's own profile]. Then `PlaceSim` (as the trip shortcuts: dynamic footprint off, position, forward, `MovedSims` entry, one `ShortcutLog` line) and the plan runs once more, marked again, from the destination: a short plan the interaction follows. Counters `unseenfbteleport_shortcuts` / `_no_spot` (names `verify-shortcut.ts` reads).
2. **Else no-retry window:** the cut result is recorded per (Sim, destination 1 m cell); the same plan inside 1.5 s returns that failure at once (`FailFast`, all result fields, as `failrepeat`) [verified pattern, RouteBackoff.cs]. The game's own failure handling ends or retries the interaction later; no interaction is cancelled by us (the game's route-fail branch does that; a forced cancel was dropped: it would add a second path that can fire mid-animation).
3. **Held objects:** a Sim carrying anything is excluded by rule 6 and by `TownieUnseen`'s standing test, so no recovery ever moves a held object.
4. **Logging:** one `ShortcutLog` line per teleport; per cut the counters (no per-cut line: SV's 3 AM can cut dozens a minute; ts3native logs the first 20 cut lines a minute as `route deadline: ...` / long-job lines, as today). Possible stuck Sims stay log-only (`docs/data/stuck-log.md`).

### 3.3 B: stuck-check probe plans (built, phase B)

**Owner Sim:** the `RunStuckCheckHelper` argument (the Sim being checked) [verified, decompiled]. Switch `unseenfbstuck` (off): in `StuckCheckRun` (alarm or our drain task), when the Sim passes §2 and the helper's fields are readable, the check plans nothing and **re-arms itself at the same round** through the game's private `CreateAlarm(sim, mAttempt)` (new helper with the current position, 20-60 sim-minutes later) [verified, decompiled `CreateAlarm`]. A Sim that moves meanwhile ends the check through the game's own position test; a Sim that becomes seen gets the game's normal check (and its reset) at the next alarm. An unseen Sim is never reset by the stuck check while unseen: the player cannot see it standing; Overwatch and our watchdog (if installed / on) still cover a Sim frozen a sim-day. Counters 303 checks deferred, 304 checks run because the Sim was seen.

Crash-safety: the hook returns before the game's body, the same way `stuckcheckbusy` does; re-arm uses the game's own method and alarm.

### 3.4 C1-C4: site-level fallbacks for unseen **waiters** (built 2026-10-26: §3.4.1; the table is the design)

**Static verdict on the lock [verified, docs/18 §246 + our `LockAcquireHook` signature]:** `Lock_Acquire 0x4E16F0` is `fastcall(lock; const DWORD* deadline)` with an absolute `GetTickCount` deadline (`0xFFFFFFFF` = infinite) and returns `-2` on timeout; `FbApplyPending` already uses deadline 0 as a try-lock. So a **timed acquire exists natively**; the game's `+0x918` call sites all pass infinite and have no failure branch, so a timeout must be turned into an answer **at the caller**, skipping the whole locked block. With §3.1 in place these sites wait behind unseen Sims' jobs for at most ~`ufUs`; C1-C4 matter only for waits behind visible Sims' jobs, which the rule allows. So they stay designs until §5 shows an unseen-waiter share worth it.

| Site | Owner Sim (waiter) | Timed wait, then | Fake answer, why safe | Existing design |
|---|---|---|---|---|
| C1 steering obstacle query `0x85FE10` (obstacle list call `0x9573B7`, inside `Locomotion_UpdateAgent 0x957210`) | `t_unAgent` owner (unseen.cpp, set for every agent update) | try `+0x918` with deadline now+100 ms at the caller `0x85FD10` | "nothing new": return without appending (empty vector = no notice) [verified docs/81 §4: no caller caches a result, empty = no lot / no obstacles] | docs/81 design (a), docs/143 phase 1 thunk (already skips this call 3 of 4 ticks for unseen Sims) |
| C2 avoidance `0x846D21` (`RouteFollow_A 0x846B70` from `ObstacleAvoidance 0x847390`) | same agent | same | `0x846B70` returns 0 = no avoidance this tick [verified docs/81 §4 table] | docs/137 `[AvoidRO]` |
| C3 `IsSlotUnobstructed` (`0x755AB0` -> `0x76F0A0` + `0x831530`) / `IsRouteToObjectUnobstructed` | the IC's Sim argument (script call from the Sim's own task) | timed acquire at `0x831568` | answer "obstructed" (the conservative answer: the script picks another slot or fails the interaction; never "free" for a slot that may be taken) [inferred] | docs/140 `[RouteToObjRO]`, docs/90 `[SlotEnabledRO]` |
| C4 placement for Sim interactions (gate-12 F-G `0x634F10` -> `0x631F10`, `ObjectFootprintFromTool`) | the interaction's Sim when the caller is a Sim task (`Simulator.CurrentTask`); else not a Sim site (out of scope) | timed wait in the gate at the call site `0x635013` | "spot not free" (the placement search tries the next spot or fails) [inferred]; never in Build/Buy (out of scope: live mode only) | docs/174 `[PlacementRO]` |

Out of scope by the brief: `UpdateSimFootprint` and destroy (they write).

#### 3.4.1 As built (ts3native 0.36.90, `unseenfbc.cpp`; ts3fixes `UnseenFallbackSites.cs`; built ahead of the §5 gate on Rodney's request, all off)

**Mechanism.** At each site, when a route job is busy (`AsyncBusy`), the thread is the job owner (sim), it does not hold `+0x918` (recursive or lent), serves no job managed call and has no gate frame open, and the owner Sim is unseen (below), ts3native calls the game's `Lock_Acquire 0x4E16F0` itself with a deadline `GetTickCount() + SiteWaitMs` (default 100 ms, 0-150; through `[RouteGate]`'s `LockAcquireHook`, which pumps the job's managed calls while it waits and returns -2 at the deadline [verified: the finite-deadline case in selftest]). **Taken:** the whole locked block runs as the game's under that hold (its own `+0x918` acquires inside are recursive and never wait) and the hold is released once after it. **Timed out:** the whole block is skipped with its harmless answer; nothing of it runs. **One wait per job:** after a timeout every later ask during that same job (route handle) is a try (deadline 0), and a C3 / C4 Sim answered with a fake < 1.5 s ago gets a try too (`ufcRecover`), so the sim never waits `SiteWaitMs` per agent or per retry. The waits keep their probe-P0 keys (`0x85FE10`, `0x846D21`, `0x83156D`, `0x631F40`) through `t_waitKey`.

**Who is unseen.** ts3fixes (`unseenfbsites`) pushes the ids of every Sim that passes §2 (`UfWhy == 0`; pets and horses never) every 5 sim ticks over the `0x83` channel (codes 7 BEGIN, 8 / 9 id halves, 10 END with the count); out of live mode the list is empty; ts3native treats a list older than 1.5 s as none (nothing acts), so leaving live mode or a stopped push turns the sites off within 1.5 s [inferred: no sim ticks in Build/Buy; job `sv-ufc-buildbuy` checks it]. At the wait ts3native re-checks the camera itself (unseen.cpp class 1: frustum + reach rule), so a Sim that came into view since the last push acts as seen. Owner per site:

- C1 / C2: the agent whose update runs (`t_unAgent`, from `[UnseenProbe]`'s agent call site `0x83CF52`, installed by Sites when neither the probe nor the throttle did): its own part (not a linked agent), class unseen, EA's on-screen byte `+0xC8` off, a walking Sim (state 1, Sim kind), not a rider, no group link (the `[UnseenThrottle]` holds), and its owner object's id on the list.
- C3 / C4: **the running script task**, read from MonoScriptHost `+0xBD0` (docs/119 §11.2): a Sim's own task id is its ObjectId (ts3fixes tests `Simulator.CurrentTask == sim.ObjectId` for "own task") [verified]. **Correction of the design table above:** neither IC carries the Sim. `IsRouteToObjectUnobstructed(scriptHandle, point, options, ignore, agsFlags)` has no Sim parameter, and `0x831530`'s second argument is a stand-in the IC builds from the age/gender flags (`0x74E075`), not a Sim object [verified disassembly `0x74E000..0x74E0E2` + decompiled ScriptCore `RouteManager`]; `0x831530`'s NULL test is on its third argument (the target object, `ebx`), not a Sim (docs/140 §2 says "sim"). Alarm tasks, one-shot function tasks and other objects' tasks are never on the list, so they never act.

| Site | Hook | Skipped on timeout (crash safety: what the skipped block would have written) | Answer | Taken |
|---|---|---|---|---|
| C1 steering obstacle list | rel32 of `call Locomotion_ObstacleList 0x85FFE0` at `0x9573B7`; chained behind `UtListThunk` when `[UnseenThrottle] List=1` owns the site (the throttle decides first) | the whole `0x85FFE0`: both steering queries `0x82EDB0` / `0x82F0B0` (their `+0x918`, the quadtree pin `Q+0x48` +1/-1 pairs, an outermost deferred flush that the next query does instead, footprint refcount +1/-1 pairs, net 0), the polygon-cache reads, `RouteFollow_EditPath` for this tick; all results go into the caller's stack vector [verified docs/81 §3-§4] | empty vector = the game's "no obstacles": no `+0x60` notice this tick, re-checked next tick; the same skip `[UnseenThrottle]` makes 3 ticks in 4 (docs/143 §6) | the game's call under our hold; the hold covers only its unlocked consumer part extra (polygon tests: no lock, allocator or managed call within 2 hops [verified docs/81 §3]) |
| C2 avoidance | rel32 of `call RouteFollow_A 0x846B70` at `0x847697` in `ObstacleAvoidance 0x847390` (not `0x846D1C`: that is `[AvoidRO]`'s A-site; ours wraps the whole call, so `[AvoidRO]`'s entry detour and A-site run inside it) | the whole `RouteFollow_A`: its `0x82EDB0` query (same pairs as C1), the consumer and the Sim scan (stack and out-parameters only [verified docs/137 §2 store scan]) | 0 = "nothing obstructs the goal" (also the no-hit result of its Sim scan): no `+0x64` notice this tick | the game's call under our hold; the `+0x64` notice runs after the return, outside the hold [verified docs/137 §2] |
| C3 `IsSlotUnobstructed` / `IsRouteToObjectUnobstructed` | `[RouteToObjRO]`'s three call sites `0x831568` / `0x831633` / `0x8316FF` (installed by Sites when `[RouteToObjRO]` is off); R-acq takes with the deadline when the RO path leaves the take to the game; a given-up RO clone's late take uses it too | the route part `0x830340` (footprint refcounts, pins, the `0x6649C0` map count write-back, polygon rebuilds) and the lock; `0x831530`'s own option reads and physics checks run unlocked, as in `[RouteToObjRO]`'s no-route path [verified docs/140 §3 and §5.1: physics store scan, no exit between `0x831568` and `0x8316FF`] | code 4 "obstructed", id 0 (the early blocking-footprint answer of `0x830340`, docs/140 §12.1); the script picks another slot or fails the interaction; never "free" | R-call / R-rel run as the game's (one release) |
| C4 placement (gate-12 F-G) | `[PlacementRO]`'s `0x635013` (installed by Sites when `[PlacementRO]` is off); `[PlacementRO]`'s read-only answer comes first when it is on, only its fallbacks reach the timed take | `0x631F10`: `LotTable_Contains` / `GetOrInsert` (a lot-table insert on a miss), the pin / flush, the walk; the caller's set stays empty and is freed by `0x634F10` [verified docs/174 §2, fgro.cpp] | 1 = "footprints here": `0x634F10` answers "not free", the search tries its next spot or fails (FindGoodLocation false: the script's own failure branch) | the game's call under our hold |

**Held objects (C4).** Rule 6 keeps every carrying Sim off the list, so putting down a held object is never answered "not free" by us; if the game's own search fails, its own branch (inventory or keep in hand) runs as today. No recovery of ours moves an object.

**Stuck-detector compatibility (§3.7).** No site plans, fails a plan or resets: C1 / C2 change one tick of steering of a walking Sim (it keeps walking its path and its position changes), so Overwatch V1 / EA's stuck check (unchanged position) and `watchdogidle` / `backoff` / `failrepeat` (failed `Route.Plan`s) never see them; C3 / C4 answers are not route failures (no `PostPlanCallback`: Overwatch V2 and our route-fail counts never see them); the 1.5 s recovery window keeps a retry loop from waiting again. A Sim that keeps getting "obstructed" only loses interaction attempts while unseen [inferred]; possible stuck Sims stay log-only.

**Counters v139** (`ufc*`, per-site arrays C1..C4): `ufcMode` (`--ab unseenfbc`), `ufcWaitMs` (value `unseenfbcms`), `ufcReady` (bits 0-3 sites, 4 task owner, 5 agent context), `ufcList`, `ufcPushes`, `ufcPushBad`, `ufcTry`, `ufcGot`, `ufcTimeout`, `ufcFake`, `ufcRecover`, `ufcSeen`, `ufcWaitUs`, `ufcMaxWaitUs`, `ufcNoRoute` (C3 timeouts with no route part), `ufcStale`; minute line `unseen fallback sites: ...`. ts3fixes 323 lists pushed, 324 ids pushed, 325 pushes refused (agent `unseenfbsites_lists`, `_ids`, `_refused`).

**Offline proof.** selftest `TestUnseenFallbackSites` (fakes): the list channel (BEGIN refused with no site, a good push, count mismatch, overflow, stale list); C1 owner rules (listed or not, linked part, EA byte, state, rider, class, mode off, no job, `+0x918` owner, managed call served) and the timed take (taken = one call under the hold and one release; timeout = skipped, nothing released; same job = a try counted as recovery; next job = a full wait); C2 answers; C3 through the naked R-acq stub with the host stand-in's task id (timeout = code 4 and no release, the no-route path counted, the recovery window; taken = one release; a task Sim on screen, an unlisted task or no task = the game's infinite take); C4 through `FgGame` (timeout = "not free", taken = one release, seen or no job = plain). `build.cmd` (`/W4 /WX`, all targets, selftest ok); ts3fixes compiled with csc; `node tools/hook-sites.ts --check` (new site `0x847697` in docs/68).

**Repros and queue.** `unseenfbc-far-walkers-loop` (SV: 30 Sims at the farthest community lot; each loop the active Sim plans cross-town, a visible job, while the unseen crowd walks; ABBA on `unseenfbc`), `unseenfbc-seen-crowd-loop` (negative: long no-path jobs of seen Sims on the home lot; `ufcFake` must stay 0). Queue `unseen-fallback-c.json`: smoke, `sv-ufc-farwalkers-loop`, `sv-ufc-farwalkers-with-a` (phase A on too), `sv-ufc-seen-crowd`, `sv-ufc-buildbuy` (nothing acts out of live mode). C3 / C4 have no forced trigger yet: they fire from the far crowd's own interactions at the venue [inferred]; if `ufcTry_2` / `ufcTry_3` stay 0 there, add an agent action that runs an unseen Sim's slot check or placement in its own task.

**Open risks.** (1) The hold over C1's consumer part and C2's Sim scan is free of waits on the worker only as far as docs/81 / docs/137 followed it (2-3 hops; vtable footprint tests not followed, docs/81 §8 item 4) [inferred beyond that]. (2) Per job the sim waits at most one `SiteWaitMs` for unseen owners plus tries; a visible Sim's site in the same tick still waits as today (allowed by the rule). (3) The list is up to 1.5 s old: the native camera re-check covers a Sim that came into view; a Sim that joined the household or a visible Sim's interaction within that window acts as unseen for at most that long [inferred low]. (4) C3 / C4 act only inside a Sim's own task (alarm-driven slot checks and placements never act).

### 3.5 D: pre-emptive teleport (Rodney's idea, design only)

When an unseen Sim (§2) in live mode starts a route whose goal is on a lot and also unseen, plan nothing: wait the time the walk would take, then place the Sim at the route's goal and let the interaction go on. Unlike §3.2 (recovery after a cut plan) this removes the plan itself, so it removes route jobs too.

**(1) Reachability without a search.** The game has no exact O(1) "can this Sim walk there" answer [verified, docs/142 §3.2-§3.4]:

| Data | What it proves | Exact? |
|---|---|---|
| Car components of R (our union-find, docs/142 §3.1) | car-only (mode 2) reachability | exact for mode 2 only; pedestrians use modes 1/3 |
| The game's flood colours (`RTData_BuildComponents 0x66CE10`, modes 1-3, no water/boat flags) | **different colours = no path** | one-sided: the flood follows every record reference regardless of edge byte, blocked flag or mode, and **portals and doors are lot-side, not in R** [verified, docs/142 §3.2 + §3.4 table, docs/99 §1.8]. Same colour does not prove a path: walls, blocked lot edges, doors, locks and room interiors are invisible to it |

So D needs a second, lot-side proof for "same colour": **the SafeSpot verdict cache** (`SpotVerdicts`, Fixes.cs: the game's own `IsPointInLotSafelyRoutable`, a full plan from the 0.5 m goal cell to the lot's corners and edge midpoints, cached one sim-day per lot and exact route profile) [verified, Fixes.cs]. A cached "routable" verdict for the goal cell = the goal is reachable from the lot edge for that route profile; the colour test covers start-to-lot-edge (the world part). The first ask of a cell costs one plan (paid once a sim-day, budgeted as SafeSpot already is); later asks are a dictionary lookup.

Door and lot rules the verdict may not cover, so D refuses them outright [inferred until read in the decompile]:
- **locked doors**: door lock settings are per household / per Sim (`Door` lock type) [inferred], and the verdict's route profile key holds no household; D refuses any goal lot that has a door with a lock set (per-lot scan cached per load + build/buy epoch, docs/76 events), and any goal in a room behind a door (goal cell indoors: `World.GetRoomId` != 0) unless the lot is a community lot with no locked door.
- **privacy / visitor rules**: other households' homes (residential lot, not the Sim's `LotHome`) are refused (the game's visitor rules: greeted / not greeted, privacy situations); only community lots and the Sim's own home lot qualify. Apartments, shells, houseboats, resorts, diving lots and tombs refused (as the trip shortcuts already do).
- **per-Sim portal permissions** (elevators, stairs a toddler or pet cannot use, spa / private rooms of venues): refused by restricting D to adult/teen/YA/elder human Sims (`SimDescription` age, not pet) and outdoor or ground-level goals [inferred].

Unreachable (different colours, a cached "not routable" verdict) = **fail fast**: the route fails at once the way a no-path plan does (`FailFast`), the interaction's own failure branch runs; never a teleport. Unknown (no verdict and the budget spent) = plan normally.

**(2) Timing realism.** Before the move the Sim is held where it stands for the estimated walk time: straight-line distance x a detour factor (1.3) / walk speed (the Sim's walk style speed; [inferred] ~1.5-2 m/s for Walk/FastWalk, read from the route's walk style), converted to sim ticks and slept in the Sim's own task (`Simulator.Sleep` in the interaction's task: a yielding context by construction, as the async plan's `AsyncWait`). The Sim stays standing, visible to the game as "routing" (its interaction is running, so autonomy, schedules and lateness see the time pass as for a walk). Hidden (`SetHiddenFlags`) is not used: unhidden Sims keep their footprint and nobody else's plan routes through a hidden one [inferred]. A hold longer than 2 sim-hours (cross-town on foot) is capped: such trips already go through the trip shortcuts (car / lot trips).

**(3) Camera checks.** At the start (Sim and goal both pass §2 / `FarFromViewers(goal)` / not on screen) and at every wake-up of the hold (each sim-minute) and right before the move. The camera or a household Sim coming near either end cancels the shortcut: the Sim plans normally from where it stands (it lost only the hold time, which a walk would also have used) [inferred: equal or earlier arrival].

**(4) Where to hook.** Not `Route.Plan` (too low: the route object has no interaction, and Plan's caller follows the path right after) but the shared follow funnel `SimRoutingComponent.DoRoute(Route)` [verified as the shared helper, docs/141 §2: 27 direct callers reach it, every interaction `Run` route helper (`RouteToSlot`, `RouteToObjectRadialRange`, `RouteToPoint`, `PlanToLotEx`) goes through it]. There the route has its destinations set and is not planned yet. D: if eligible, hold, place at the goal (the route's destination point and, for a slot destination, the slot's routing position and facing), then return `true` from `DoRoute` with `PlanResult` set to succeeded and no path, as a zero-length route; callers test `DoRoute`'s bool and then animate into the slot [inferred: verify per helper that no caller reads the path, e.g. `GetDistanceRemaining`, after a successful `DoRoute`]. NRaas GoHere replaces `DoRoute` (`SimRoutingComponentEx`, docs/184): D must stand down when GoHere's `DoRoute` is in the chain (MVID / type check), as Overwatch markers already do.

**(5) Side effects and exclusions.**
- Walk-by socials and encounters (greetings, "walk by" situations, paparazzi, ghosts, pet chases) do not happen off-screen; accepted for unseen pairs only (both ends unseen = nobody to see them) [inferred low impact]; they still happen for Sims on screen.
- Sidewalk density: fewer townies walking far from the camera; the camera sees the same (they are off-screen). Arrivals at a seen lot are excluded (goal must be unseen), so a party or venue the player watches fills as today.
- Cars, strollers, bikes, boats: excluded (route options `BeginAsCar` / `EnablePlanningAsCar`, `Parent is Vehicle`, stroller/carried rule 6). Pets and horses as followers or riders: excluded (rule 6, `IsPet`).
- Multi-Sim group routes (`DoRouteWithFollowers`, social jigs, slaved routes, `SimFollowers` non-empty): excluded.
- Interactions whose point is the walk: deny list by interaction definition type: jogging, walk the dog / pet, `GoHere` / `GoHereWith`, strolls, sightseeing and "walk to" interactions, sneaking, ghost haunts, parades and NRaas walk interactions. Allow list first (eat, sit, use object, visit rabbit hole slot, open / close shops, work slots), grow it from the counters.

**(6) Expected gain [inferred].** Removes the plan and the route job of every eligible unseen route, not just the long ones: fewer async jobs means fewer `+0x918` holds, so **visible** Sims' steering / avoidance / placement waits shrink as well (docs/196: those waits equal the remaining job length; a job that never runs causes none). Size unknown until `unseen-split.json` gives the unseen follower share of route jobs (docs/150: ~22-25 own jobs/s on BP, ~115 ms/s hold; if half are unseen and eligible, ~50 ms/s of `+0x918` hold goes away). Cost: one colour read + one dictionary lookup per eligible route, and the SafeSpot plans for new cells (budgeted).

**(7) Rank and verify plan.** After B and A: A already caps the hitch; D is the bigger steady-state gain (fewer jobs, also for visible Sims) but has the widest behaviour surface (arrival without a walk, lost encounters, door rules). Order: B -> A -> measure (§5) -> D -> C. Verify: a `verify-shortcut.ts --name unseenfbpre` run per world (BP, IP, SV; another world if it does not fire), counters `unseenfbpre_shortcuts` / `_no_spot` / `_failfast` / `_cancelled` (camera came near), stuck teleported Sims 0, `watchdog`/stuck-log entries for moved Sims 0; then the §6 never-acts-on-seen and not-outside-live checks with D on; then a natural IP + SV pair with `hitch-ab.ts` plus route counts (jobs/s should fall). Effort ~10-16 h + 4-6 game runs; the door-lock and visitor-rule reads in the decompile (~1-2 h) come first.

### 3.6 D-arrive / D-leave: split a route at the view edge (design only)

D (§3.5) needs both ends unseen. Most long routes have one end in view (townies walking to the lot the player watches, household guests leaving). Split them so only the hidden part is skipped and the player still sees the Sim walk in or out.

| Case | Start | Goal | What happens |
|---|---|---|---|
| D-arrive | unseen (§2) | in view (on the active lot or near the camera) | hold for the hidden leg's walk time (§3.5 (2), distance start -> hand-off), teleport to a hand-off point H just outside the view near the goal lot, then the game plans only the short last leg H -> goal normally (the Sim walks in on screen) |
| D-leave | in view | far and unseen | plan and walk a short first leg to a hand-off point H just outside the view in the goal's direction (normal plan, short), then once the Sim passes §2 at H: hold for the remaining walk time (H -> goal) and place it at the goal (§3.5 rules), or plan normally if the goal does not qualify |

**Picking H without a long search.** Candidates, cheapest first, none needs an A\*:
1. **The goal lot's own arrival points** for D-arrive: `Lot.EntryPoint()` (what the trip shortcuts already use), then the cached SafeSpot spots near it (`SpotVerdicts`, verified routable from the lot edge for the Sim's route profile) [verified, Fixes.cs `ShortcutToLot` / `SafeSpot`]. The game's visitor and car arrivals use the lot's entry / street spots (`Lot.EntryPoint`, `StreetParking` spots) [inferred: read the arrival code (`Sim.CreateAndPlaceSim...`, car arrival `GoToLot` with car) in the decompile before relying on it]. Pick the first candidate that is outside the view (not in the camera frustum by `World.IsPointOnScreen`-style test or the 1 m-sphere frustum test natively, and outside the reach rule `max(80 m, 2 |cam y - target y|)` of §2 rule 5 — the same 80 m rule the trip shortcuts use) and on the goal's side.
2. **Points along the straight line** from the goal towards the start, stepped out in 10 m steps until outside the view; snapped to a world-graph R node (docs/99: R waypoints are the world graph's nodes; reading the nearest R node is a grid lookup, no search [inferred]) and accepted only if `Route.IsPointRoutable` and the **same flood colour** as the goal (docs/142 §3.2: different colour = no path; same colour still allows a wall between, so H must also be a lot entry or open-ground R node, never a point inside a lot).
3. D-leave mirrors it: candidates from the start towards the goal; the first one outside the view whose colour equals both the start's and the goal's.

No candidate passes = no shortcut, plan normally.

**Re-check at the hand-off.** D-arrive: camera and household checks at the start, during the hold (each sim-minute) and right before the move: the start or H coming into view cancels the shortcut and the Sim plans normally from where it stands. D-leave: when the Sim reaches H, H must be unseen and the goal still qualify, else the Sim plans the rest normally from H (it already walked the visible leg, so nothing visible is lost).

**Wide or zoomed-out camera.** The reach rule grows with camera height (`2 |cam y - target y|`); when the view covers the start and the goal, or no candidate H lies outside it, nothing is shortcut. A zoomed-out map view (map mode) counts as everything visible [inferred: the camera height reach covers it; verify the map-mode camera height in the test].

**Exclusions** as §3.5 (5): multi-Sim groups and followers, cars, bikes, boats, strollers, carried children / pets, horses, walk-the-point interactions; D-leave also excludes a Sim the player selected or directed (Go Here).

**Expected share [inferred until `unseen-split.json` + the docs/151 route-source buckets give it].** The long world A\* plans (the ones that cost 200 ms - seconds: docs/142 §2, docs/197 §2 own Plan p90 460 ms) are the cross-town trips; their hidden middle leg is removed and replaced by one short local plan (H -> goal or start -> H, typically < 50 m, lot-level search). Local plans on the lot the player watches (sit, eat, use object) stay exactly as today. If, as docs/04 F18/§4 suggest, most of the long-plan time is in world A\* between lots, D-arrive/D-leave remove most of that time for routes with one end in view, while D covers routes with both ends unseen.

**Order.** After D: D-arrive and D-leave reuse D's hold, place, exclusion and door rules and only add the hand-off pick and the second visibility check. Order B -> A -> measure -> D -> D-arrive -> D-leave -> C. D-leave last: it changes the plan of a Sim that starts on screen (a route the player may be watching), so it needs the most visual checking. Effort ~6-10 h on top of D + 3-4 game runs (verify-shortcut per world with `unseenfbarrive` / `unseenfbleave` counters, plus a camera-sweep test: pan the camera along the hand-off area during holds and check the cancel counter).

### 3.7 Stuck-detector compatibility (required)

Rule (Rodney): a Sim our fallback touches (cut, no-retry answer, deferred stuck check, teleport, and in D the walk-time hold) must never be marked stuck or unroutable, nor reset, by any detector because of what we did. What each detector checks, read from NRaas source (`game-copy/nraas-src` @2f57186, cited, not copied) and the decompiled scripts:

| Detector | What it checks [verified, source / decompile] | Can A / B as built trigger it? | Guard (built unless marked) |
|---|---|---|---|
| NRaas Overwatch Stuck Check **V2** (`StuckCheck.OnPostPlan` on `Route.PostPlanCallback`) | per Sim: position unchanged since the last plan and the plan failed -> count; > `mMinimumRouteFail` (10) failures spanning > `mRouteFailTestMinutesV2` sim-minutes -> `ResetTask` "Unroutable" (`ResetSimTask`) | **yes (A)**: each cut plan of a standing unseen Sim is a failed plan at the same spot; the far-crowd loop gives 60 per arm | the marked plan runs inside the same (Sim, task) hide that `owprobeplans` uses for EA's stuck-check probes (`OverwatchProbeCore`, `OwPostPlanHook` returns before Overwatch counts): Overwatch never sees a marked plan, cut or not. No-retry answers never call the original `Plan`, so no `PostPlanCallback` fires. Needs `owprobeplans` on (default on) and Overwatch's `OnPostPlan` patched (applied log). Counted in [293] |
| NRaas Overwatch Stuck Check **V1** (nightly alarm) | per non-selectable Sim not in a bed: hidden room -> reset; same position as the last pass and (no interaction or the same one) -> `SimEx.IsPointInLotSafelyRoutable`, false -> reset "Unroutable"; same position a sim-day (same interaction) -> reset "Stationary" | **no**: A never holds a Sim in place (a cut ends the interaction through the game's failure branch, the next one starts); B changes no position or interaction (the Sim stood there anyway); a teleport moves the Sim | D's hold (§3.5) is capped at 2 sim-hours, shorter than V1's pass spacing, so one hold never spans two passes with the same position and interaction [inferred]; the D repro checks it |
| NRaas ErrorTrap | resets on broken state (no `SocialComponent`, orphan route actions, script exceptions -> `ResetSimTask`), not on route failures [verified, docs/184 §2] | no: a cut leaves no orphan state (the route IC returns as a failed plan) | - |
| NRaas GoHere | replaces `DoRoute`; its post-plan reroute plans again after a failure (docs/185) | a reroute of a cut plan is marked again (same Sim, unseen) and capped / no-retried | - |
| EA `RunStuckCheckHelper` (3 AM) | position unchanged 20-60 sim-minutes -> up to 10 probe plans; all fail 3 rounds -> `SetObjectToReset` | B defers it for unseen Sims (no plans, no reset while unseen); A never marks plans inside a check (`sStuckIn`), so probes are never cut into a false "stuck" | built |
| EA per-interaction route-failure counts (e.g. `Sim.FollowSim` `kMaxRouteFailures` 3; `ForeignVisitorsSituation.mNumRouteFailures`; route-fail balloon `PlayRouteFailure`) | failed routes end the interaction or, for hosted foreign visitors, use up their chances to reach the lot | yes, by design: a cut is a failed route for the interaction; no reset follows; the balloon plays off screen | accepted (§7); the no-retry window keeps one cut from counting many times |
| ts3fixes `watchdogidle` route-fail count (`NotePlanResult`: 10 failures at one spot in 30 sim-minutes -> reset) | failed `Route.Plan`s at an unchanged spot | **yes (A)** before this guard | a cut plan and a no-retry answer skip `NotePlanResult` (`UfTakeNotFail`) |
| ts3fixes `backoff` (30 sim-minutes of instant failures to that goal) and `failrepeat` (500 ms) | a `FailedBecauseNoPathToDestination` result of an unseen townie | **yes (A)**: a cut answers like no-path, `backoff` would then fail that goal for 30 sim-minutes | the entry for (Sim, goal cell) is dropped after a cut (`UfNotAFailure`); our own 1.5 s window replaces it |
| ts3fixes `stuckchecknear` / `stuckcheckown` / `stuckcheckcap` | run inside `StuckCheckRun` | no: B returns before them; A never marks inside a check | - |
| Harness stuck-Sim log (`stuck-rule.ts`, `watchdog.ts`, `verify-shortcut.ts`) | not moving + not in a known activity; teleported Sims via `MovedSims` | teleports are in `MovedSims` ("unseenfb route goal"); D holds will publish an AppDomain set `ts3fixes.unseenfb.holding` (Sim id -> until) that `stuck-rule.ts` treats as in transit [design, with D] | teleports built; hold set with D |

**D / D-arrive / D-leave hold design (with D):** the hold runs inside the Sim's own interaction (the `DoRoute` call sleeps), so `CurrentInteraction` is the real one and its time passes as for a walk; the Sim is in `ts3fixes.unseenfb.holding` for the hold. Every detector above that reads "same position + same interaction" either runs less often than the 2 sim-hour cap (Overwatch V1), is ours and reads the set (`watchdogidle`, harness), or plans (Overwatch V2 / EA stuck check: no plan happens during a hold). A plan by another task for the held Sim (Overwatch V1's `IsPointInLotSafelyRoutable`) is answered by the game as usual: the Sim stands on a routable spot. No own "in transit" interaction is pushed (it would change the queue head the game and mods read).

**Checks (§6):** zero NRaas / EA / ts3fixes stuck resets or unroutable marks on Sims our fallback touched, per detector: Overwatch notices "StuckCheck:Unroutable" / "Stationary" (held and named by `overwatchstucknotice`, counters 290-292, log), `stuck_check_reset` (301), `watchdog_*` resets (31, 46-51), ErrorTrap reset lines, our `MovedSims` list joined to the stuck-Sim log. Repro `unseenfb-overwatch-cuts` (built): the far crowd's plans cut repeatedly (> 10 per Sim at the same spot) while Overwatch's nightly check runs twice (`reflect_call NRaas.Overwatch.OnTimer`); the D-hold variant (`unseenfb-hold-overwatch`: a Sim held for a long walk time across an Overwatch pass) comes with D.

## 4. Built (phase B + A)

| Part | Where | Default | Counters |
|---|---|---|---|
| `unseenfbstuck` | `mods/ts3fixes/src/UnseenFallback.cs` + `FewerPlans.cs` `StuckCheckRun` | off (`kUnseenFallbackStuck`) | 303 deferred, 304 run (seen) |
| `unseenfbplan` | `UnseenFallback.cs` + `RouteBackoff.cs` 4 hooks | off (`kUnseenFallbackPlan`) | 305 marked, 306 cut, 309 no-retry answers, 310 plans checked but seen, 311 marks refused (no ts3native / off), 312 longest marked plan (ms, wall) |
| `unseenfbteleport` | `UnseenFallback.cs` | off (`kUnseenFallbackTeleport`) | 307 teleports, 308 no spot |
| `[UnseenFallback] Enabled=0, DeadlineMs=300` + camera queries (§2.1; selftest `TestUfCam`) | `native/ts3native/unseenfb.cpp`, hooks in `ts3native.cpp` (`SyncIc`, `AsyncStart`, `ServeAsync`, `IcCollect`, `GetOptionHook`), `plandeadline.cpp` (`PdSkip`, `InstallPlanDeadline`) | off; `--ab unseenfb` flips `ufMode` (`+0x5360`) | v138 `ufMode, ufUs, ufReady, ufMarks, ufMarkRefused, ufSync, ufSyncCut, ufJobs, ufJobCut, ufMaxUs, ufLong, ufCutAsks`; one minute line `unseen fallback: ...` |
| Pure logic | `UnseenFallbackCore.cs` (window, rate limit, posture decisions) | - | selftest `tools/selftest/unseenfb` |
| `[UnseenFallback] Sites=0, SiteWaitMs=100, C1..C4=1` (§3.4.1) | `native/ts3native/unseenfbc.cpp`, hooks shared with `rtoro.cpp` (`g_ufcC3`) and `fgro.cpp` (`g_ufcFg`); selftest `TestUnseenFallbackSites` | off; `--ab unseenfbc` flips `ufcMode` (`+0x5390`), value `unseenfbcms` (`+0x5394`) | v139 `ufc*` (§3.4.1) |
| `unseenfbsites` | `UnseenFallbackSites.cs` (push loop from world load) | off (`kUnseenFallbackSites`) | 323 lists, 324 ids, 325 refused |

Agent names (`patches`): `unseenfb_stuck_deferred`, `unseenfb_stuck_seen`, `unseenfb_marked`, `unseenfb_cut`, `unseenfbteleport_shortcuts`, `unseenfbteleport_no_spot`, `unseenfb_noretry`, `unseenfb_seen`, `unseenfb_refused`, `unseenfb_max_ms`.

## 5. Measurement gate (`[UnseenProbe]`, queue `unseen-split.json`, built, not run)

Before any timing claim, the probe must show per site:

| Site | What `unseen-report.ts` must show | Why |
|---|---|---|
| A sync plans | `unPlan` / `unPlanUs` by follower class: the unseen share of sync plan ms and of plans >= 300 ms | the plans phase A can cut |
| A jobs (all `+0x918` sites) | `unWaitUs[class][steering, avoidance, footprint, other]` + the T4 `sim waited N ms behind an own job` lines joined to the job's follower class (needs `OwnJobWait=1`) | the waits phase A caps; class here is the waiter's, so the job follower class must come from the long-job lines |
| B stuck check | ts3fixes 298-301 and the sync-plan lines with `RunStuckCheckHelper` stacks, split by our rule (counter 303 vs 304 in an on arm) | the share of stuck checks phase B removes |
| C1-C4 | `unWaitUs` by waiter class for steering, avoidance, other; `HitchAttr` keys `0x85FE10`, `0x846D21`, `0x83156D`, `0x631F40` | the only share C1-C4 could add on top of A |

Gate to build C1-C4: unseen-waiter waits behind **visible** jobs >= 1 per 10 min at >= 300 ms on IP or SV after phase A is on. Gate to ship A/B: §6 tests pass.

## 6. Tests

| Test | Job (queue `unseen-fallback.json`) | Pass |
|---|---|---|
| Smoke | 10 min SV with `[UnseenFallback] Enabled=1`, all three switches on | `ufReady` 3, `fixes on: ... (verified)`, no crash |
| B on the 3 AM check | `stuck-check-3am` repro on SV (`unseenfb-stuck-3am`) with `stuckcheckasync` + `unseenfbstuck` | `unseenfb_stuck_deferred` >= 1, no `RunStuckCheckHelper` sync plan >= 300 ms for an unseen Sim, `stuck_check_reset` 0 for unseen Sims |
| A on route jobs | `sv-ufb-farcrowd-loop` at DeadlineMs 300 (release default) and `sv-ufb-farcrowd-loop-175` at 175; `route-ownjob-yield-loop` (SV) and `ip-steer-pass-loop` / `ip-placement-crowd-loop` (IP) with `--ab unseenfb` + `unseenfbplan` | on arms: `ufJobCut` >= 1, no `sim waited >= 300 ms behind an own job` whose follower is unseen; off arms unchanged |
| Teleport | `unseenfbteleport` on SV natural (verify-shortcut rule: `fixesRequire unseenfbteleport_shortcuts>=5`, stuck teleported Sims 0); manual: `node tools/harness/verify-shortcut.ts --name unseenfbteleport --tries 10 --minutes 15` | fires >= 5, no stuck teleported Sim; other world if it does not fire |
| Never acts on seen | the agent's `unseenfb_*` counters while the camera follows the household (IP natural, household lot) | marked plans only for Sims off the active lot; `unseenfb_seen` > 0; teleports 0 near the household |
| Not outside live | the same load into Build mode and Edit Town for 2 min each (manual or `cc-build-stress.json`-style step) | counters 303-312 unchanged while out of live mode |
| Natural | IP and SV natural on/off pair, judged with `hitch-ab.ts --causes` | no >= 300 ms iteration led by an unseen Sim's plan, job wait or stuck check; visible-led ones may stay |
| Stuck detectors (§3.7) | `unseenfb-overwatch-cuts` repro (`sv-ufb-overwatch` job) + every job above | 0 Overwatch "Unroutable" / "Stationary" resets (`owstucknotice_held` unchanged), `stuck_check_reset` and `watchdog_*` resets 0 for touched Sims, `owprobeplans_hidden` grows with the cuts |

## 7. Risks

- **Cut a route the Sim needed** (an unseen townie's plan that would have succeeded at 200 ms): its interaction fails; the rate limit (4 cuts in 10 s, then uncut) keeps it from failing forever; `kdAfterOk`-style reading: `unseenfb_cut` vs later success is not counted yet (open).
- **Teleport** puts a Sim at its route's destination without the walk: a door, a portal or a lot entry may be skipped. Only point-routable destinations, only own-task `Route.Plan`, off by default, verify-shortcut gate.
- **Mark crossing plans:** a nested plan of another route inside the marked plan's callbacks takes the mark slot; the outer plan then runs uncut (counted as marked, not cut) [shortcut].
- **Several unseen plans in one tick** each get their own deadline; three cut plans in one sim tick still sum to > 300 ms (rare; counter 312 and ts3native `ufLong` show it). Upgrade: a per-tick budget in `UfMsg` (answer 0 once a tick spent `ufUs`) if natural runs show it.
- **Seen test cost:** `IsObjectOnScreen` + `FarFromViewers` per plan (cached viewers per tick): cheap next to a plan [inferred].

## 8. Remaining work (wall-clock, Claude with agents)

| Item | Effort | Game runs |
|---|---|---|
| Run `unseen-split.json` (measurement gate) | ~10 min setup | 3 jobs, ~35 min |
| Run `unseen-fallback.json` (smoke + 4 correctness jobs) + triage | ~1 h | ~1.5 h |
| Natural IP + SV on/off pair, `hitch-ab.ts` verdict | ~30 min | 2 x 2 x 12-30 min |
| C1-C4 (built 2026-10-26, §3.4.1): run `unseen-fallback-c.json` + triage | ~1 h | ~1.5 h (5 jobs) |
| Per-tick budget (§7) if needed | ~1 h | 1 run |
| D pre-emptive teleport (§3.5): decompile reads (door locks, visitor rules, `DoRoute` callers), build, verify-shortcut per world | ~10-16 h | 4-6 runs |
| D-arrive + D-leave (§3.6) after D | ~6-10 h | 3-4 runs |

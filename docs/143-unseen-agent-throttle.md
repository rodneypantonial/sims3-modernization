# 143. Unseen agents: per-tick locomotion work, existing LOD, probe and throttle sketch

Written 2026-10-21. Rodney's idea: spread routing and locomotion work over several ticks for Sims (and traffic cars) the player cannot see. Static study on `game-copy/bin/TS3W.exe` (Steam 1.67: capstone 5 over the exe, a direct-call walk, string and vtable reads) and the decompiled script library; an offline-built probe (`[UnseenProbe]`, ts3native counters v79 since the 0.36.13 merge, v78 on its first branch, selftest only); a queue that is written but **not run**; a throttle design sketch, and since 0.36.13 its phase 1 built offline (§6.5). No game run. Tags as in AGENTS.md; ledger rows in docs/51 §206.

## Summary

- **The per-agent work [verified].** `MonoScriptHost_Simulate` calls `Locomotion_Update 0x83CED0` once per tick (docs/86); it walks the agent list and calls `Locomotion_UpdateAgent 0x957210` for each enabled agent (call site `0x83CF52`). Per agent: EA's own on-screen test, the behaviour update `0x839F70` (avoidance `0x847390` -> `RouteFollow_A` -> `+0x918` key `0x846D21`, docs/137), then for a walking Sim (state 1) or paddleboat (state 4) the steering obstacle list `0x85FFE0` -> `Locomotion_ObstacleCheck 0x85FD10` -> `+0x918` key `0x85FE10` (the S2 site, docs/84). Footprint updates (`0x833560`, key `0x833593`) are **not** in this pass: they run from the animation passes (docs/89). Cars are agents too (state 2, `CarBody` + `CarBrain`); they get neither avoidance nor the steering obstacle list.
- **EA already has an off-screen LOD for walking Sims [verified selection, behaviour inferred].** Every agent update recomputes an on-screen byte `agent+0xC8` (frustum test of 3x the model bounds, false beyond 100x that radius, `0x954240` -> `0x980E00` -> `0x980D50` -> `0x68D130`). When it flips, the agent's behaviour set is rebuilt: an off-screen walking Sim gets **`Locomotion/OffScreenSimBrain` + `Locomotion/SimpleBody`** instead of `SimBrain` + `AnimatedSimBody`. Both brains keep the avoidance behaviour, and the steering obstacle list does not look at the byte. So the two `+0x918` takers (steering and avoidance, 11-21 and 10-17 ms/s of keyed waits on BP, docs/136) run every tick for every walking Sim, seen or not. That is the gap a new throttle can use without stacking on EA's.
- **Other throttles that exist** (§3): script autonomy LOD (60 ticks), `SimUpdate` 2 high-LOD Sims per tick, lot LOD and imposters, Evaluate skipped for idle actors, every 10th pass a world-bounds sweep, a per-agent timer at `+0xE0`, and ts3fixes' unseen-townie shortcuts plus a 1-in-4 broadcaster pulse. None of them throttles the locomotion `+0x918` takers.
- **Probe built (`[UnseenProbe]`, off by default, counters v79, `unseen.cpp`):** classifies every agent update visible / unseen with the ts3fixes rule (on screen, or within `max(80 m, 2 x camera height over target)` of the camera or its target; no household test natively) and splits per class: agent update time (Sim / other), first `+0x918` acquires and keyed waits (steering, avoidance, footprint, other), `UpdateSimFootprint` calls, route plans (car-only routes apart), class flips, and how often EA's own byte says off screen. Selftest ok. Report: `tools/harness/unseen-report.ts`.
- **Queue `tools/harness/queues/unseen-split.json`** (not run): BP play 10 min, BP `rare-big-crowd` 8 min, IP play 10 min, release ini + `UnseenProbe.Enabled=1`. Correctness/data job, daytime OK.
- **Throttle point [design]:** the steering obstacle list call at `0x9573B7` is a clean place: the result vector is zeroed before the call and an empty result means "no notice this tick", so skipping the call for an unseen walking Sim on N-1 of N ticks is a call-site patch with no game state written. Avoidance needs a wrapper on its behaviour slot (phase 2, its return use not yet read). Expected gain is bounded by how much of the two keys' waits the probe puts in the unseen class, and by how much of a removed wait just moves to the next acquirer in the same pass (S2 moved ~75% of its steering gain to avoidance, docs/137 §1): **~1-21 ms/s** over the plausible range (§6.3), real number only after the queue.
- **Phase 1 built (0.36.13, §6.5, offline, not run):** `[UnseenThrottle]` (default off, `--ab unseenthrottle`) skips the obstacle-list call for unseen walking Sims on 3 ticks of 4, staggered by owner id, with every §4 snap-back rule; household positions come from ts3fixes (`UnseenViewers.cs`) over a new GetOption2 channel. Selftest `TestUnseenThrottle` ok. Queue `tools/harness/queues/unseen-throttle-ab.json` (not run).

## 1. Method

Disassembly of `0x83CED0`, `0x957210`, `0x954240`, `0x980D50`-`0x981070`, `0x956850`, `0x953810`, `0x953860`, the brain builders `0x953310`-`0x953530` and the behaviour ctors, with a direct-call walk 4 levels deep from `0x957210` (203 functions, virtual calls not followed) looking for camera, frustum and LOD reads. Strings and vtables read from the exe. Script side: `CarNpcWithNoDriver.LiteDriver`, `CarRoutingComponent`, `RoutingComponent.DoRoute`, `Route.RouteOption` in the decompiled library; ts3fixes `Fixes.cs` (`FarFromViewers`, `TownieUnseen`). Earlier docs for the keyed waits (docs/84, 86, 89, 136, 137) are taken as verified there.

## 2. Per-tick locomotion work on the sim thread

### 2.1 The pass [verified]

| Step | Address | What |
|---|---|---|
| caller | `0xD81C5C` in `MonoScriptHost_Simulate` | one `thiscall` per tick, ecx = locomotion system `[0x11D9140]`, one float dt (docs/86, `locowin.cpp`) |
| list walk | `0x83CF27`..`0x83CF5A` | intrusive list at system `+0x40` (node at agent `+0x40`); for each agent whose `[agent+0x10]` is non-zero: `call 0x957210` at `0x83CF52` (agent, dt) |
| every 10th pass | `0x83CF6D`..`0x83D0B3` | counter at system `+0x104` mod 10: a second walk tests each agent's position against the world manager bounds (`WM+0xB4..+0xC4`) and handles agents whose `+8` part reports 2 or 3 (its vtable `+0x18`) and that are outside [verified branch; purpose inferred: agents leaving the map] |

There is no distance, LOD or "every N ticks" test in the per-agent walk itself: every enabled agent is updated every tick.

### 2.2 `Locomotion_UpdateAgent 0x957210` (`thiscall(agent; dt)`, `ret 4`) [verified]

1. **On-screen byte.** Owner object `[agent+4]`; position from the transform component (`0x935770` with bit global `0x11E9158`, then `0x959000`), adjusted for a parent when component `0x11ECF08` says so; `0x954240` then tests a sphere of 3 x the model bounds radius (`[0x1074010]` = 3.0) against the camera frustum(s) (`0x980E00`, which calls `0x980D50` for the camera(s) it keeps at `0x11E94C8` [list meaning inferred]; `0x980D50` returns false when the radius is under 0.01 or the distance is over 100 radii, `[0x117E058]` = 100, else `0x68D130`). The result is compared with `agent+0xC8`; on a change it is stored, a listener is told, and `0x956850` rebuilds the brain and body (§2.3).
2. **Behaviour update** `0x839F70(agent+8, dt)`: runs the brain's behaviours and the body. The avoidance behaviour (vtable `0x1026E04`, slot `+0xC` = `ObstacleAvoidance 0x847390`) queries `RouteFollow_A 0x846B70` only near the goal, taking `+0x918` (key `0x846D21`, docs/137 §2).
3. **Agent timer.** When `agent+0xE0` > 0 and `agent+0xC0` is 0, `agent+0xE4` accumulates dt and calls the agent's vtable `+0x68` each time it passes `+0xE0` [verified; what `+0x68` does was not read].
4. **Steering obstacle list**, only when `[agent+0x10C]` is set and the state `agent+0x94` is 1 (walking Sim) or 4 (paddleboat): a local id vector is zeroed (`0x957388..0x957396`), `Locomotion_ObstacleList 0x85FFE0` is called at `0x9573B7` (cdecl, 5 arguments, caller pops), which calls `Locomotion_ObstacleCheck 0x85FD10` -> `0x82EDB0` (`+0x918`, key `0x85FE10`, the S2 site). A non-empty result goes to the agent's vtable `+0x60` (obstacle notice, docs/82); a debug draw follows when the system's `+0x100` byte is set; the vector is freed.

### 2.3 Brain and body by state and on-screen byte [verified]

`0x956850` picks a body hash with `0x953810(state, onScreen)` and a brain hash with `0x953860(state, onScreen)`, then builds by hash (string = the class's memory tag, read at the push before each allocation):

| State `+0x94` | On screen `+0xC8` | Body | Brain | Brain's behaviours |
|---|---|---|---|---|
| 1 (Sim) | 1 | `AnimatedSimBody` (ctor `0x84EFF0`) | `SimBrain` (`0x953410`) | avoidance (`0x846820`) + behaviour A (vtable `0x1026EE8`) |
| 1 (Sim) | 0 | `SimpleBody` (`0x858510`, the default) | `OffScreenSimBrain` (`0x9534A0`) | avoidance + behaviour B (vtable `0x1026E98`) |
| 2 | any | `CarBody` (`0x8565D0`) | `CarBrain` (`0x953390`) | behaviour A only |
| 3 | any | tag `0x1044724` (`0x8557A0`) | `CarBrain` | behaviour A only |
| 4 | any | `PaddleBoatBody` (`0x856AC0`) | `PaddleboatBrain` (`0x953530`) | avoidance only |
| 5 | any | tag `0x10446F4` (`0x857220`) | `BasicBrain` (`0x953310`) | behaviour B only |

The hashes are 32-bit FNV-1 of the lower-case names (checked for `paddleboatbrain` 0xBF7F3A69 and `paddleboatbody` 0x7BBC9F2F). What behaviours A and B do, and how much cheaper `SimpleBody` is than `AnimatedSimBody`, was not read [inferred: B is the plain path follower EA uses for anything it does not animate; A adds the animated / vehicle follow].

### 2.4 Where the keyed waits sit

| Key | Taker | In the locomotion pass? | Seen / unseen today |
|---|---|---|---|
| `0x85FE10` steering | `0x85FD10` from the obstacle list (§2.2 step 4) | yes, per walking Sim per tick | both: the byte is not read there |
| `0x846D21` avoidance | `ObstacleAvoidance` in both Sim brains; also two route ICs | yes for the behaviour, no for the ICs | both |
| `0x833593` footprint | `UpdateSimFootprint 0x833560` from `Locomotion_Notify` in the animation passes, event `0x21`, ICs | no (docs/89 §1) | both |
| `0x62EF7A` gate 0 and others | transform wrapper inside the queries (docs/86) | partly | both |

docs/136 (BP, noisy night): steering 11-21 ms/s, avoidance 10-17 ms/s; with S2 on, steering's waits moved to avoidance (21.5 -> 11.3 vs 9.9 -> 17.4).

### 2.5 Driving cars and `LiteDriver` [verified script, native inferred]

- `CarNpcWithNoDriver.LiteDriver` is a script task per driverless traffic car: once it lists the commercial lots; then, until told to drive off, picks a random lot's street parking spot, and if it is more than 10 m away builds a car route (`CarRoutingComponent.CreateRoute`: `EnablePlanningAsCar`, `DisablePlanningAsPedestrian` `0x20`, `BeginAsCar`, `EndAsCar`, `CreateSubPaths`), plans it with `PlanToPoint` (-> `Route.Plan` -> `IC_Route_Plan`), follows it with `DoRoute`, then sleeps `TrafficManager.kCarWaitingTimeRange` sim-minutes. The plans are the `Foreign` 50-64 ms sync plans of docs/141.
- While following, the car is a steering agent in state 2 (`CarBody` + `CarBrain`): no avoidance query, no steering obstacle list (step 4 needs state 1 or 4). Its per-tick cost is the body/behaviour update only.
- An earlier shortcut that skipped ambient car routes was **dropped** (docs/04 F-table: more stuck Sims in Bridgeport, ~1% gain). So cars are a measurement item here, not a throttle target until the probe shows their share.

## 3. Existing LOD and visibility throttles

| Throttle | Where | What it saves | Overlap with a new unseen throttle |
|---|---|---|---|
| Off-screen brain/body swap | native, `agent+0xC8`, §2.3 [verified] | animated locomotion for walking Sims outside the (3x enlarged) frustum or far away | do not touch the body or brain choice; throttle only what both brains still run (avoidance, obstacle list) |
| Every-10th-pass bounds sweep | `0x83CF6D` [verified] | runs a sweep 1 pass in 10 | none |
| Agent timer `+0xE0` / vtable `+0x68` | `0x9572A5` [verified, role unknown] | periodic per-agent work | none known |
| Autonomy LOD | script `IsSufficientlyOnScreenForHighLODSimulation`, 60-tick recompute, `mbHighLOD` (docs/59 B8, docs/126 H10) | local autonomy only for high-LOD Sims | none: autonomy, not locomotion |
| `SimUpdate` limit | script, 2 high-LOD Sims per tick (docs/04a) | motives and buffs | none |
| Lot LOD and imposters | native lot scoring, `Max Active Lots` (docs/28 §5, docs/65) | lot activation and drawing | none |
| Animation Evaluate | skipped for idle actors (docs/22 §5.1a) | pose evaluation | none |
| ts3fixes shortcuts | go home, rabbit holes, lot visits, route-fail backoff for unseen townies (`TownieUnseen`); broadcaster pulse 1 call in 4 for unseen Sims (`Fixes.cs`) | whole walks and script reactions | same classifier wanted, so a throttled Sim and a shortcut agree on "unseen" |

## 4. What a throttle would change, and where it must snap back

| Option | Mechanism | Behavioural effect [inferred unless marked] |
|---|---|---|
| (a) skip whole agent updates, run every Nth tick with N x dt | patch `0x83CF52` | bigger steps: corner cutting and goal overshoot if the body/behaviours do not clamp; door and portal events, route events to script (`+0x60`, `+0x64` notices) up to N ticks late; footprints of moving Sims refreshed less often (other plans with `BlockedByPeople` see older positions); EA's on-screen byte also updated less often, so the brain swap reacts later. Too broad. |
| (b) steering obstacle list every Nth tick for unseen walking Sims | skip the call at `0x9573B7` | a skipped tick reports no obstacles (vector stays empty [verified]); a blocking object along the path is noticed up to N-1 ticks later, so the replan/stop it triggers is later. No step-size change, no state written. **Clean point.** |
| (c) avoidance every Nth tick | wrapper on behaviour slot `0x1026E10` | the near-goal "goal obstructed" notice (`+0x64`) comes later; whether a skipped behaviour update leaves the agent's steering unchanged or zero depends on how `0x839F70` uses the slot's result (not read) |

**Snap back (run the full work this tick, every tick, while any holds):**

1. The agent is visible by the probe's rule (on screen or within reach), or EA's byte `+0xC8` is 1.
2. The Sim is in the active household or selectable (ts3fixes knows; native does not) or within 80 m of one (the ts3fixes `FarFromViewers` part).
3. The route is near its goal (the avoidance threshold of `0x8469F0`), or crossing a portal / door / stairs segment, or the agent is linked to another agent (the `0x83A280` lookup at `0x957333` that makes the obstacle list run on the linked agent's behalf, e.g. riding or carrying [inferred]).
4. The first tick after any of the above clears (no skip on the tick a Sim leaves view), so the class flip itself never hides a notice.

## 5. Probe as built (`[UnseenProbe]`, `unseen.cpp`, counters v79)

**Sites [verified bytes]:** the rel32 of `call 0x957210` at `0x83CF52` (PatchCalls, refused unless it is that call); `UpdateSimFootprint 0x833560` entry detour (8 bytes `83 EC 10 80 7C 24 1C 00`; `Footprint=0` skips it; with design U (`[Discourage] DeferFootprint=1`, the same entry, installed first) the probe takes no site there: design U's way to the game's body (`g_usfOrig`) is pointed at the probe's hook, so it counts the bodies that run, deferred records at their drain; docs/68); `IcPlanHook` (ts3native's own detour of `IC_Route_Plan`, needs `[RouteAsync]`) calls `UnPlan`; `WaitNote` and `LockAcquireHook` (ts3native) call `UnWait` / `UnAcq`.

**Classifier.** Per locomotion pass (the list head's update, or 250 ms without one) it reads `Camera_GetPosition 0x73D410` and `Camera_GetTarget 0x73D480` once and sets reach = `max(80, 2 |camY - targetY|)`, the ts3fixes formula. Per agent: owner position (`0x935770` + `0x959000`), a 1 m sphere 1 m above it tested with the game's `0x68D130` on the frustum of `0x96B850` (as `IC_World_IsObjectOnScreenImpl 0x78AAB0`, but without model bounds), then the reach test against camera and target. No camera = visible. **Gap:** no active-household test natively; a household Sim walking far off screen counts as unseen (rare: household Sims are usually near the camera or in rabbit holes). Kind: Sim when the owner has the Sim component (bit global `0x11E90FC`), else other (cars, boats) [inferred mapping].

**Counters** (v79, 69 int32 at `+0x32B4`, after v78 early-out since the 0.36.13 merge; registry row): `unReady` (bits: agent site, footprint, plans, keyed lock), `unPasses`, `unCamFail`, `unSkipped`, `unFlips`, `unAgents[class][kind]`, `unAgentUs`, `unAgentMaxUs[class]`, `unAcq[class 0-2][steering, avoidance, other]` (first `+0x918` acquires on the sim), `unWaitN` / `unWaitUs[class 0-2][steering, avoidance, footprint, other]` (keyed waits for the route job), `unFp` / `unFpUs[class 0-2]`, `unPlan` / `unPlanUs[other route, car-only route][follower class 0-2]` (follower = route `+0x40/+0x44`, written by `0x74B1B0` [verified]; car-only = option bit `0x20` at route `+0x158+0x28`), `unReachX10`, `unEaOff[class]` (EA's byte 0 after the update). Class 2 = outside an agent update (route ICs, plans, other sim code) or not classified.

**Overhead.** Per agent per tick: 2 QPC reads, 4-5 game calls (component lookups, position, frustum), one SEH frame. All agent time counters include it; read shares and ratios, not absolute ms/s, and never compare a probe run's it/s with a run without it.

**Checks.** `build.cmd`: `TestUnseen` (rule: reach, camera vs target, on screen, zoom; a visible Sim and an unseen car through the thunk with their acquires and waits; pass detection by list head; a flip; an unowned agent not split; no camera = visible; footprint by object with its own wait; plan kind and follower class) -> `selftest ok`. `node tools/harness/unseen-report.ts --self-check` ok. `node tools/hook-sites.ts --check`: the new addresses are in docs/68.

**Queue** `tools/harness/queues/unseen-split.json`: `bp-unseen-play` (10 min), `bp-unseen-big-crowd` (`rare-big-crowd`, 8 min), `ip-unseen-play` (10 min); asi `game-copy/ts3native.asi.0313` (0.36.13 merge build), `minCounters` 79; ini = release defaults + `UnseenProbe.Enabled=1`. Pass: no crash, 0 watchdog lines, `unReady` 15, report ok. After: `node tools/harness/unseen-report.ts probe-out/queue/unseen-split-<date>-<job>-native.json`.

**What the queue answers:** (1) the unseen share of agent updates and of their time, Sim vs car; (2) how much of the steering and avoidance keys' waits happen inside unseen agents' updates (the only waits a throttle can remove); (3) how often EA's byte already says off screen for our "unseen" (expected ~100%) and for our "visible" (Sims in reach but off screen); (4) car-only plans per minute and their sim ms/s, and how many come from unseen cars; (5) class flips per second (how often snap-back would fire).

## 6. `[UnseenThrottle]` sketch (design only)

### 6.1 Rule

`[UnseenThrottle] Enabled=0, Every=4, Avoid=0`; runtime switch for `--ab unseenthrottle`. For an agent in state 1 whose class is unseen and none of the §4 snap-back conditions holds, run the steering obstacle list only when `(pass + agent hash) % Every == 0`, so unseen Sims spread over the ticks instead of all skipping together. Household and selectable Sims come from ts3fixes: it already reads the active household once per tick (`RefreshViewers`); it would hand their object ids to ts3native through the existing internal-call route (docs/122's registration) or a small shared array, and the classifier reads them. Phase 2 (`Avoid=1`): the same rule for the avoidance behaviour's slot, after reading how `0x839F70` uses the slot result.

### 6.2 Where

Phase 1: rewrite the rel32 at `0x9573B7` (`call 0x85FFE0`, cdecl, the caller pops 0x14) to a thunk that returns at once on a skipped tick; the zeroed vector then means "no notice" [verified]. No game state is written on a skipped tick. The probe's classifier and counters are reused (`unseen.cpp`); counters for skipped calls and snap-backs by reason.

### 6.3 Expected effect

Let W = keyed waits of the two takers (BP: steering 11-21 + avoidance 10-17 = ~21-38 ms/s, docs/136), u = the probe's unseen share of those waits (`unWaitUs[1][0..1]` / all classes), N = `Every`, and m = the part of a removed wait that is not just taken by the next acquirer in the same pass (S2 kept only ~0.26 of its steering gain net, docs/137 §1, so m = 0.25-1).

Saved ≈ W · u · (N-1)/N · m. With N = 4:

| u (from the probe) | m = 0.25 | m = 1 |
|---|---|---|
| 0.25 | 1.0-1.8 ms/s | 3.9-7.1 ms/s |
| 0.5 | 2.0-3.6 ms/s | 7.9-14.3 ms/s |
| 0.75 | 3.0-5.3 ms/s | 11.8-21.4 ms/s |

Phase 1 alone touches only the steering key, so W there is 11-21 ms/s and the table scales by ~0.55; phase 2 brings avoidance in and raises m (both takers skipped on the same ticks, so the wait is not handed from one to the other). Sim-thread CPU outside the waits: at most `unAgentUs[1][0]` x (N-1)/N x the query share of an update (not measured). Cars: nothing in phase 1 or 2 (no steering list, no avoidance); their plans are a separate topic (docs/141, the dropped shortcut).

### 6.4 Gates and effort

G-U0 the queue above (data). G-U1 build phase 1 (~1-2 h, selftest with a fake agent and the real call-site bytes). G-U2 one BP `--ab unseenthrottle` 10 min plus the stuck-Sim check (docs/TESTING.md) and a door-heavy repro (`rare-big-crowd`), 2 game runs; pass = steering key lower on than off beyond the docs/136 per-key null (-1.5..+9.4 ms/s), all keyed waits not higher, no new stuck Sims, it/s not down more than 2%. Phase 2 after reading the avoidance slot use (~1-2 h static, ~1-2 h build), same gates. Clean-night timing only after G-U2 passes.

### 6.5 Phase 1 as built (ts3native 0.36.13, counters v79 `ut*`, offline, not run)

**Site [verified bytes].** `PatchCalls` rewrites the rel32 at `0x9573B7` (refused unless it is `E8` to `0x85FFE0`) to `UtListThunk`, a cdecl function with the same five arguments (`part`, `path`, `&vec`, 0, 0). A skipped call returns at once: the caller's vector stays as zeroed at `0x957388..0x957396`, the `begin == end` test at `0x9573C7` skips the obstacle notice, the debug draw and the free see an empty vector, as the game's own "no obstacles" path. `[UnseenThrottle] Enabled=1` also installs the probe's `0x83CF52` site (the agent and its class come from there through thread-locals); `[UnseenProbe] Enabled=0` then leaves the probe's footprint, plan and lock splits off.

**Rule, in order** (`UtWhy`; a reason that holds is kept per agent, and the next call of that agent runs too):

| # | Runs because | Source |
|---|---|---|
| 0 | `utMode` 0 (`--ab unseenthrottle` off half) | runtime switch |
| 1 | no agent context (update not classified, fault) | probe thunk |
| 2 | visible by the probe's rule | probe class |
| 3 | EA's on-screen byte `agent+0xC8` is 1 | [verified] byte |
| 4 | state `agent+0x94` is not 1 (paddleboats run every tick) | [verified] |
| 5 | linked agent: `part != agent+8` (the `0x83A280` lookup at `0x957333` put another agent in `ebx`) | [verified] |
| 6 | within 80 m of an active-household Sim | ts3fixes table |
| 7 | no fresh household table (older than 2 s) while `NeedViewers=1` | channel |
| 8 | first call after any held reason, or an agent not seen before | per-agent slot |
| 9 | stagger turn: `(unPasses + owner id) % Every == 0` | owner `+8` |
| 10 | remaining route distance `0x8469F0(path, cur)` <= `NearM` (15 m = `[0xF9A62C]`, the avoidance near-goal default) | [inferred] |
| 11 | current sub-path rest (`path` vtable `+0x12C` minus `+0xA4(cur)`) or progress <= `PortalM` (3 m) | [inferred] |
| 12 | no path, or a fault in the path tests | SEH |

`cur` = the agent part's vtable `+0x10` (`edx:eax`), the same value `ObstacleAvoidance 0x847390` passes to `0x8469F0` every tick. Rows 10-12 run only on would-skip ticks (cost in `utPathUs`). Sub-paths ending at portals (doors, stairs) is an inference from how the route is split (docs/92); the A/B's door-heavy job reads `utWhy_11` and the stuck check guards it. Ledger §207.

**Household positions.** ts3fixes `UnseenViewers.cs` (started at every world load) pushes the active household's `Sim.Position`s every 5 script ticks over `Route.GetOption2`, RouteOption2 top byte `0x82` (bits 63 + 57; the door channel is `0x84`, A10 `0x0C`): code 1 BEGIN, 2/3/4 x/y/z float bits (z adds a viewer), 5 END with the count; at most 32. ts3native (`UtViewerMsg`, from `GetOptionHook`, so it needs `[RouteAsync]`) answers BEGIN with 0 when the throttle is not installed, and ts3fixes stops for that load. A table older than 2 s counts as missing: with `NeedViewers=1` (default) nothing is skipped then (old ts3fixes, paused game, no `[RouteAsync]`).

**Counters** (v79, after the probe's fields): `utMode` (+0x33C8, switch), `utReady` (bit 0 site, 1 a table arrived), `utEvery`, `utCalls`, `utRun`, `utSkipped`, `utWhy[13]` (the table above), `utPathUs`, `utViewerPushes`, `utViewers`, `utViewerBad`. `unseen-report.ts` prints a throttle line when `utReady` bit 0 is set.

**Selftest** `TestUnseenThrottle`: viewer channel (refused while not installed, count mismatch and out-of-order refused, good table live), no fresh table = run, stagger (two agents with ids 1 and 2 run at passes 3, 7 and 2, 6 of 1-8: one call in four each, at different passes), every snap-back row above with its "first tick after" rerun, NaN distance runs, `NeedViewers=0`, mode off; a skipped call leaves the vector exactly as zeroed, a run call reaches the original with the same arguments.

**Not built:** phase 2 (avoidance slot, I-143-6); per-agent `NearM` (the game's own threshold is `max(1.5, 2 x radius)` with a per-agent record, 15 m without: 15 m everywhere is the conservative side).

**Queue** `tools/harness/queues/unseen-throttle-ab.json` (not run; ts3fixes from the same commit): `bp-ut-play` / `-onfirst` (10 min, `--ab unseenthrottle`), `bp-ut-crowd` / `-onfirst` (`rare-big-crowd`, 8 min), `bp-ut-stuck-off` / `bp-ut-stuck-on` (15 min, throttle off / on for the whole run, stuck Sims compared). Pass as §6.4 G-U2.

### 6.6 Crash: 0.36.13 hang in the first seconds of play (fixed in 0.36.14)

**What happened.** `bp-ut-play` and `bp-ut-play-onfirst` (`unseen-first`, 2026-10-21, BP seed 12345, `--ab unseenthrottle`) both froze 9 s after the profile unpaused the game (heartbeat last seen 01:51:34 and 01:54:37 UTC; "2.8 min" counts from the job start, load included). Both runs started with the throttle on: `utMode` is 1 from install and the `--ab` warm-up slice is on in both orders (`unseenthrottle on` logged by both), so the arm order played no part. Not a crash: no new first-chance exception after the 5 startup ones (`[Crash] Log` keeps 16), no EA xcpt file; the process kept one core busy (`ts3w` 6.4-6.7% of 16 threads in the machine log) with flat memory until the harness killed it (`detached: application-requested`). Counters read while hung: `unPasses` 3 / 4 (0 before: the game was paused until the profile), `utCalls` 48 / 49 = `utRun` + `utSkipped` (no call in flight), path tests reached `0x8469F0` 9 / 7 times (`utWhy_10` + `utWhy_11` + `utSkipped`). The jobs without `[UnseenThrottle]` (`bp-unseen-play`, `bp-unseen-big-crowd`, `ip-unseen-play`) passed on the same build.

**Cause [verified disassembly].** `0x8469F0` takes the path as a by-value intrusive reference (count at `+4`) and releases it before returning (`0x846A7E` when it steps to the next sub-path, `0x846AB2` at the end): the caller adds the reference, as `ObstacleAvoidance` does at `0x847532` (`lock xadd [path+4], 1` right before the call). `UtPathWhy` passed the raw pointer, so every path test dropped one reference the agent's route still owned. After a few ticks the path's count reached 0 and its deleting destructor ran (vtable `+0`, `push 1`) while the agent kept the pointer; the next uses read and wrote freed memory, which surfaced as a spin on the sim thread instead of an access violation. Nothing else in the throttle touches a refcount (vtable `+0x12C`, `+0xA4` and the part's `+0x10` are plain thiscalls, `0x9573B7` passes the same raw `path` the game passes there). Ledger §209.

**Fix (ts3native 0.36.14).** `UtPathWhy` adds the reference (`InterlockedIncrement(path + 4)`) before calling `0x8469F0`. A fault inside the call leaks that reference instead of risking a double release. Selftest: the fake `0x8469F0` releases the reference as the game does, every call checks that the path's count is unchanged, and the fault case checks the leak. Without the fix the selftest fails at the first path test (negative control run). Next: rerun `unseen-throttle-ab.json` on 0.36.14.

## 7. Open items

- What `OffScreenSimBrain`'s behaviour B and `SimpleBody` do per tick, and whether `SimpleBody` already integrates big steps (I-143-3).
- The avoidance slot's result use in `0x839F70` (I-143-6).
- The agent timer `+0xE0` / vtable `+0x68` (I-143-4).
- Household positions from ts3fixes: built (§6.5); selectable Sims outside the active household (none in normal play) are not covered.

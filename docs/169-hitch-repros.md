# 169. Hitch repros

Repros that fire one hitch cause many times per run, so a fix can be measured without waiting for play to cause it. Other agents add the script and routing sections; this file was created with the main-thread section only.

## Main thread

**Built 2026-10-22, static only: agent compiled, queue dry-run ok, never run in game.** Ledger §268.

Camera stutter in a BP camera pan is led by the services stage (docs/167 §7: 85% of the time in frames >= 100 ms). Inside it, three main-slot services hold most of it: CAS/SimService 29%, World/Service 20% (lot streaming), SwarmSystem 16% (particles) [measured, `freeze-measure-2026-10-22-bp-freeze-pan`]. Each repro below sets the triggering state directly and re-creates it in a loop for the whole window. Nothing waits for a natural event.

**Owner:** these are engine services, **Apex Radiance's area** (engine, visuals, lookups, allocator, memory; issue #32). We own routing, script and Mono. The repros, agent commands and pass rule serve both projects: Apex can measure an engine fix with them, and we use them to confirm our offload work leaves the main thread alone.

### Agent commands (`mods/ts3agent/src/plugin/Handlers/MainThreadReproHandlers.cs`)

| Command | What it does | Counters (`{status:true}`) |
|---|---|---|
| `camera_jumps {order: far\|populated, lots, dwellS, height, loops, outfits, spawn}` | Game task. Jumps the camera (no pan) to one lot after another and holds it still `dwellS` wall-clock seconds at street zoom. Lot activation needs a slow camera (docs/28 §5.2), so it waits while holding. `far` = farthest-next order, so every jump crosses the town. `populated` = lots with the most Sims, re-ranked every loop. Per jump, `outfits` Sims on the lot switch outfit (athletic or everyday, by loop parity), and `spawn` new Sims stand within 6 m of the lot centre. Each loop first removes the Sims the previous loop spawned, through `remove_sims`. Shares `camera_pan`'s generation, so either one stops the other. | `jumps`, `loops`, `outfitChanges`, `spawned` |
| `vfx_burst {names, count, radius, seconds, restartS}` | Game task. Every `restartS` it creates `count` effects on a ring around the camera target, starts them, then stops and disposes them and creates them again. Default names come from the game's own scripts: fire (`fireSystemFx`, `fireSystemMidFx`), Supernatural spells and fairies, lightning and sparkles. These are effects only, with no `Fire` object: nothing burns, spreads, kills a Sim or saves. A real fire is left out on purpose (firefighters, deaths, spread). | `rounds`, `started`, `missing` (unknown names) |

Only the in-game camera moves. The game window is never moved or focused.

### Repros (`tools/harness/repros.json`) and jobs (`tools/harness/queues/repro-check-main.json`)

| Job | Repro | Loop | Expected events [inferred] | Pass rule (`profile.frameLead`) |
|---|---|---|---|---|
| `bp-main-cas` | `main-cas-builds` | `camera_jumps populated`, 8 lots, 6 s dwell, spawn 3 and outfits 6 per jump | ~45 jumps, ~135 new Sims built + up to ~270 outfit builds | CAS/SimService leads >= 20 frames > 50 ms |
| `bp-main-lots` | `main-lot-stream` | `camera_jumps far`, 12 lots, 8 s dwell | ~35 jumps, each streaming the lots around it in and the previous ones out | World/Service leads >= 20 frames > 50 ms, and `lotAdds` >= 20 |
| `bp-main-swarm` | `main-swarm-fx` | `test_env` heavy rain (thunderstorm), camera held on the busiest lot, `vfx_burst` with 24 effects re-created every 3 s (`profile.noEnv`) | ~93 rounds, ~2,200 effects | SwarmSystem leads >= 10 frames > 50 ms |

All three jobs run 5 min on Bridgeport `Baseline-BP-Spring` with the measurement-tool settings of `tool-check.json`: `asi.0330`, frames.csv with the services split (docs/167 §7), no samplers and seed 12345. They also turn on `[LotStream] Enabled=1`, which adds lot adds per second to the seconds csv. Each job takes ~8 min, ~25 min for the queue. They are correctness checks, not timing runs (noisy-machine rule). The N values are first guesses and should be set from the first run.

### Counting the events

- **Lot loads:** the `[LotStream]` counters (docs/28 §5.5, counters v19) are already in every build. With `Enabled=1`, `stutter-profile.js` writes `lotAdds`, `lotAddMaxMs`, `lotSetActive` and related columns per second. This is the cheap native counter, and `frame-lead.ts` sums `lotAdds` after the first minute.
- **Sim builds:** there is no cheap counter. `SimService_Update 0x5F0E50` swaps a request list, and `[Verify]` counts only that list's lock (docs/42). The repro counts the builds it asks for (`spawned`, `outfitChanges` in the status step). The services table of `freeze-report.ts` shows the cost: "Services by service" lists CAS/SimService's lead count in frames > 50/100/300 ms and its ms share. Note that `freeze-report.ts` drops frames in repro step windows (+10 s). Here the whole window is one long step, so read `frame-lead.ts` instead.
- **Effects:** `vfx_burst` status gives `started` and `missing`. There is no native swarm counter.

### Pass rule: `tools/harness/frame-lead.ts`

`node tools/harness/frame-lead.ts <tag> '{"service":"World/Service","ms":50,"min":20,"lotAdds":20}'` counts presented frames longer than `ms` whose longest service (`svc1` in frames.csv) is the target. Only the first minute and the profiler edge are dropped (`worst-hitches.ts baseWins`). Repro windows count, because the repro is the cause being measured. `profile-world.ts --frame-lead` (queue `profile.frameLead`) runs it once the window ends and prints `PASS: frame lead ...` or `FAIL: frame lead ...` as the job verdict. If the services split was refused (`na`), the rule fails with that reason. Self-check: `node tools/harness/frame-lead.ts --self-check`.

### Open

- First run: `node tools/harness/queue.ts tools/harness/queues/repro-check-main.json`, then `freeze-report.ts <tag>` per job for the stage and service tables.
- I-169-1..4 (ledger §268): whether a camera jump makes lots activate within 8 s of dwell, whether spawned Sims and forced outfit changes cause SimService work led on the main thread, whether the swarm effects cost > 50 ms frames at all, and whether every default effect name exists (`missing` = 0).

## Routing

**Built 2026-10-22, static only: agent compiled, queue self-check and dry-run ok, never run in game.** Ledger §267.

docs/163 found that the multi-second `rare-route-bits` plans were our own `SimRouteTo`, not play. These repros make **the game's own callers** plan, many times per run, in a loop: the agent only places Sims, picks goals and arms the game's own alarms. The state is re-created each loop and the switches flip per loop (ABBA, off-on-on-off), so one load gives both arms.

### Agent commands (`mods/ts3agent/src/plugin/Handlers/RouteFreezeHandlers.cs`)

| Command | What it does |
|---|---|
| `strand_crowd {lot \| x,z, tries, max}` | Stands every `spawn_sims` Sim on a spot of the lot that fails the game's `Sim.IsPointInLotSafelyRoutable` (enclosed room, fenced corner; no pool tiles), interactions cancelled. Spots are sampled once per lot (one plan per sample, agent task) and reused every loop. Refuses the active household's lot (the stuck check skips it). |
| `stuck_check_fire {attempt, delay_min, lot \| x,z}` | Arms the game's own `LotManager.RunStuckCheckHelper` (internal, by reflection) for every spawned Sim off the active lot: the game's alarm on `AlarmManager.Global`, `delay_min` sim-minutes (default 1) instead of 20-60, attempt given. The game's body then plans its 10 random lot points (WorldSea included); at attempt 3 with all failed it calls `SetObjectToReset` (the reset's safe-location search, docs/141 §4 #1). |
| `crowd_unreachable {lot \| x,z, household, max}` | The game's Go Here (as `crowd_go`) for every spawned Sim (and the household) to one unroutable spot of the lot: every plan floods the start's reachable area, then fails (docs/142). |
| `crowd_sea_lot {max}` | Go Here to the community lot with the most sea inside its area (16 `GetRandomPosition(WorldSea)` draws per lot, no plans). |

`profile-world.ts` adds the repro step **`native_set {switch: value}`** (handled by profile-world, not the agent): ts3native runtime switches by the `--ab` names (`fallbackasync`, `earlyout`, `fbjobcap`, ...) plus the per-plan values `synccapus` (`[RouteAsync] SyncCapMs` in us, +0x3164) and `fbjobcapus` (`FbJobCapMs` in us, +0x3550), which the game reads per plan/job. `repro.ts` (standalone runner) does not know it.

### Repros and the SV 7 s trigger

| Repro (world) | Loop (re-created each time) | Callers that plan | Events per loop [inferred] | Switches per loop |
|---|---|---|---|---|
| `route-stuckcheck-reset-loop` (BP) | 20 Sims stranded on Hogan's diner lot (`x 312.4, z 1496.7`, the `bp-idle-unroutable` lot), stuck check attempt 3 in 1 sim-minute; 8 loops x ~31 s | stuck-check alarm body (or ts3fixes' `stuckcheckasync` drain, which the job turns on), then the game's reset -> `AttemptToFindSafeLocation` -> `IsPointInLotSafelyRoutable` (`PlanFromPoint`, sync on the sim thread: `NoStart`) | 200 failed stuck-check plans, 20 resets with >= 3 failed safe-spot plans each | `stuckchecknear`, `failrepeat`, `safespotcap` |
| `route-queuefull-replan-loop` (BP) | 30 spawned Sims + household: Go Here to the far lot, build mode in/out while they route, Go Here home through the doors, build mode in/out; 6 loops x ~40 s | Go Here (own task, 30+ STARTs in one tick), `ExitBuildBuyMode -> OnBuildBuyExit -> ForceRouteReplan` per routing Sim, door actions' sync `ReplanFromPoint` | refused STARTs past the 8 / 32 job slots (`QueueFull`), `IC ReplanFromPosition, reason NoStart` after each exit | native `fallbackasync` (0 = 8 slots, foreign sync) |
| `route-nopath-crowd-loop` (BP) | 30 + household Go Here to one enclosed spot of Hogan's diner lot, then home again; 7 loops x ~32 s | Go Here (own task; plans past the slots run sync as `QueueFull`) | 30+ failed plans, each a full flood | native `earlyout` (eoMode) and `failrepeat` |
| `route-sv-seacheck-freeze` (SV) | clock to 2 AM (the game's 3 AM cleanup also arms its checks), 30 Sims Go Here to the sea lot and stand, stuck check attempt 1 in 1 sim-minute for those on it; 4 loops x ~72 s | stuck-check alarm body: 10 points per standing Sim, sea points fail after flooding the reachable world | sea-goal failures back to back (the 7 s shape) | `synccapus` 0 / 1,000,000, `fbjobcapus` 0 / 300,000, `stuckchecknear`, `failrepeat` |

**The SV 7 s freeze** (docs/161: SV crowd 2.6 plans >= 1 s per 10 min, max 7.4 s; docs/163 §1: 7,361 + 7,350 ms failed `Route_Plan`s, `NoStart`, ThreadedObjects stage, ~0.3 s apart, 30-45 s after the third crowd wave with the clock at ultra across several 3 AMs, no script stack). Reading [inferred]: two equal multi-second failures back to back in a Sim/lot task fit one caller's candidate loop failing twice on the same kind of goal; the stuck check is the only caller in the docs/163 ranking that runs at 3 AM, plans up to 10 points per Sim back to back inside one alarm, and draws sea points (`WorldTerrain | WorldSea | LotTerrain`), each of which floods the whole reachable world before "no path" (docs/142 §2). Crowd Sims left standing on a lot with sea after wave 2 match the precondition. `route-sv-seacheck-freeze` reproduces exactly that, with `LogFallbackStack=16` so a hit names its frames. If its failed plans >= 1 s carry no `RunStuckCheckHelper` frame, or there are none, the hypothesis is wrong (I-169-R3) and the stacks of the next SV crowd run decide.

`failrepeat` (docs/163 §4) answers a Sim's repeat of its own failed plan within 500 ms; whether any repro here makes the game repeat that fast is open (the stuck check's 10 points are different goals): read `failrepeat_answered` per arm.

### Jobs: `tools/harness/queues/repro-check-route.json`

Four 5-min jobs (SV 6 min) with the `tool-check.json` settings (`asi.0330`, release ini + `LogFallbackStack=16`, `RouteJobPhases SyncPlans=1`, seed 12345, no samplers, camera pan, the same `fixesOn`). Pass = no crash **and the events fired**, by two new queue fields (queue.ts, self-checked):

- `nativeRequire: "name>=n,..."` over the job's `/native` after - before (arrays as `name.i`, e.g. `sypPlans.1` = failed sim-thread sync plans), with the `fixes-require.ts` rule syntax (now also camelCase names);
- `logRequire: {"<regex>": n}` = at least n lines in the job's `ts3native.log` copy (sync plan lines are capped at 20 per minute, so keep n low).

| Job | nativeRequire | logRequire | fixesRequire |
|---|---|---|---|
| `bp-route-stuckcheck-reset` | `sypPlans.1>=20` | `route phases SyncPlans` 1 | `stuckcheckasync_run>=20` |
| `bp-route-queuefull-replan` | `asyncQueueFull>=20` | `reason QueueFull` 5, `reason NoStart` 5 | - |
| `bp-route-nopath-crowd` | `eoAsFail>=20` (on arms only count) | `route phases SyncPlans` 1 | - |
| `sv-route-seacheck-freeze` | `eoAsFail>=20` | `route phases SyncPlans` 1 | `stuckcheckasync_run>=20` |

~35 min for the queue, 4 game runs, daytime OK (correctness only). Then: `nostart-report.ts --filter repro-check-route --jobs` (callers by stack), `route-phases-report.ts --sync <log> --min 300` (phase split), `hitch-ab.ts --scenario` for the per-loop windows. For a timing A/B, the same repros at 10 min on a clean night, arms read from the step notes (`arm on #i` / `off #i`).

### Open

- I-169-R1..R5 (ledger §267). The N values are first guesses; set them from the first run.
- Hogan's diner spot: `strand_crowd` / `crowd_unreachable` fail the step (and the job) when no unroutable spot is found in 60 samples; then pick another lot by `x,z`.

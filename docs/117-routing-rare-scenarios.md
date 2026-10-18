# 117. Routing rare scenarios: repros for probe coverage

Status 2026-10-18: built and statically checked only. **None of these repros has run in the game; every one is UNVERIFIED.** The goal is coverage, not a fix: drive routing through situations a plain profile run on our saves never reaches (weather, moon, occults, vehicles, water, deaths, crowds, other worlds), with the probes logging what they hit, so the unfired sites of docs/109 §6 and the writer counters of docs/94 §15 get data for later study.

## 1. How to run

```
node tools/harness/queue.ts tools/harness/queues/rare-scenarios.json --dry-run
node tools/harness/queue.ts tools/harness/queues/rare-scenarios.json
```

Before the run: install the agent built from this branch (`node tools/harness/build-agent.ts`, then the usual install; the commands below are new), and have both probe builds in `game-copy/`: `ts3native.asi.snapprobe2` ([ProbeSnap] pass 2, indirect-call sampler, 2,110 sites, docs/109 §5) and `ts3native.asi.snapp1b` ([RouteSnap] Count=1 writer counters, counters v48, docs/94 §15). Night run (memory rule: clean night testing), but these are coverage runs, not timing runs, so external load only matters for crashes.

After each job: `node tools/harness/snap-report.ts <row.nativeLog>` and `node tools/indirect-live-vs-static.ts <log> --unfired --sites native/ts3native/vcallsites2.h` (snapprobe2), or `node tools/harness/snap-counters-report.ts <row.nativeDump>` (snapp1b). Compare the site list with `bp-snap-probe2` (plain 10-min profile) to find what each scenario adds.

## 2. Scenarios

Each scenario is a `tools/harness/repros.json` entry (id below) run by `profile-world.ts --repro` at the window start. Sources are the script DLLs (decompiled locally, not quoted here) [verified in the scripts, not live].

| § | Scenario | Repro | How it is driven | What to look for |
|---|---|---|---|---|
| 2.1 | Snow on the ground, frozen pond walk | `rare-winter-pond` | `test_env {mode: fixed, season: winter, weather: snow, intensity: Heavy, temperature: -15, snow_level: Deep, freeze_ponds: true}`, then `go_here {to: pond}`, `sim_route_to {to: pond}` with and without `options: [EnablePondPlanning]`, `@route.Replan`, 6 spawned Sims `crowd_go {to: pond}` | FrozenPondPath subpaths (docs/99 §11 node flag `0x200`, docs/100 §1 item 6); `pond_state` FrozenSolid in the test_env read; the docs/94 E26 gap (no writer of the frozen state found) |
| 2.2 | Thunderstorm | `rare-thunderstorm` | `test_env {weather: rain, intensity: Heavy}` (lightning strikes need Heavy), 8 spawned Sims and the active Sim walk across town (`crowd_go`, `go_here {to: far}`) | Sims running in rain, shelter reroutes, lightning reactions during walks |
| 2.3 | Full moon night, werewolf, zombies | `rare-fullmoon-werewolf` | `test_env {season: fall, weather: fog, moon_phase: 0, hour: 22}`, active Sim made a werewolf (`reflect_call_async @sim.OccultManager.AddOccultType ["Werewolf", true, false, false]`), crowd walks | Night routing, werewolf run; zombies only if the game spawns them on its own (not driven) |
| 2.4 | Planner bits no save exercises | `rare-route-bits` | `sim_route_to {to: far \| target: @upstairs \| home, options: [...]}` plans for: ghost (`RouteAsGhost`, `PassThroughWalls`, `PassThroughObjects`), flier, Sim leading a horse, mounted large animal, walking a dog, stroller, car (mode 3), car only (mode 2), UFO, subway, direct path / no avoidance; each plan replanned once; then a real long walk | Follower agent classes `0x800/0x900/0xb00/0x4400` (docs/11 table), car-only edges (docs/51 I-99-9), stroller planning |
| 2.5 | Playable ghost walking | `rare-ghost-walk` | `reflect_call_async Sims3.Gameplay.Objects.Urnstone.SimToPlayableGhost ["@sim"]`, then walks upstairs, across town and home | `RouteAsGhost` from the ghost buff (the game's own option, not ours) |
| 2.6 | Vampire, fairy, witch | `rare-occult-walks` | `AddOccultType` Vampire, Fairy, Witch in turn on the active Sim, a far walk after each, a `RouteAsFlier` plan | Vampire running; fairy/witch walking (flight and broom not driven) |
| 2.7 | Mermaid, boat, shark, lifeguard (IP) | `rare-ip-water` | Mermaid occult, `go_here {to: ocean}`; plans to the sea with `options2` `RouteAsMermaid`, `EnablePlanningAsBoat` (+ `EnableWaterPlanning`), boat to deep water, shark, lifeguard; `sim_portal_trip {via: houseboat}` | Water grid and boat legs (docs/100), mermaid follower, houseboat portal |
| 2.8 | Death during a walk | `rare-death-walk` | 8 spawned Sims walk (`crowd_go`); `kill_sim {pick: routing}` four times (Electrocution, last Drown) | Route cancel and object destroy while jobs run (docs/88 destroy waits, `Job_Cancel` 0x59A603 in docs/109 §6 group C) |
| 2.9 | Big crowd to one spot | `rare-big-crowd` | 30 spawned Sims + household, three `crowd_go` waves (home lot, farthest community lot, home) | Steering among many agents (extends `steer-crowd`), footprint churn; watch commitMB |
| 2.10 | University | queue job `bp-rare-travel-university` | save-matrix travel case to University with snapprobe2 armed (as `bp-snap2-travel`) | Campus load, lot-table misses; walking round campus is not driven (§4) |

## 3. Agent changes (ts3agent, built, not run)

| Command | Change |
|---|---|
| `test_env` (mode fixed) | New `weather` (Weather enum name, default sunny as before), `intensity` (Light/Moderate/Heavy for rain or snow: `ForceRequestRainWithIntensity` / `ForceRequestSnowWithIntensity`), `temperature` (debug temperature override flag + value; without it the flag is cleared), `snow_level` (`Debug_SetSnowLevel`), `freeze_ponds` (`Debug_SetPondFreezeLevel(100)` plus the FrozenSolid pond state by reflection: the end state of the game's own freezing steps, which fire no event either). Any mode but read: `hour` jumps the clock with `SimClock.AddOneHour` (at most 24 steps; alarms in between fire at once). Read-back adds `pond_state` and `hour` |
| `sim_route_to` | `options` / `options2`: `Route.RouteOption` / `RouteOption2` names set on top of the Sim's own options before the plan; `to: pond \| ocean \| far` as the goal. Result lists the options set |
| `go_here` | `to: pond \| ocean \| far` |
| `crowd_go` (new) | Every `spawn_sims` Sim (and the household with `household: true`) gets a user-directed Go Here to one point (`target`, `to`, or `x, z`); `max` caps the count |
| `kill_sim` (new) | `Sim.Kill(DeathType)` (the game queues `Urnstone.KillSim` at MaxDeath priority) on a named Sim or a spawned one; `pick: routing` (default) prefers one that is routing now; the result says whether it was |
| queue `profile.noEnv` | Passes `--no-env` to profile-world.ts: no test_env guard, which would otherwise turn winter into spring and move a full moon away mid-run |

Point search for `to`: `pond` = representative point of the nearest world pond (lot ponds not searched); `ocean` = 10 m into the sea found on rings of 10..400 m round the Sim (the `sim_portal_trip` search, now shared); `far` = centre of the community lot farthest from the Sim.

## 4. Not driven, and why

| Scenario | Why not |
|---|---|
| Zombies | No spawn call used; the game spawns them on full-moon nights depending on its lunar settings [inferred]. `rare-fullmoon-werewolf` logs `list_sims` to see if any appeared |
| Fairy flight, witch broom | Interactions with their own objects/animations; not wrapped. Only the `RouteAsFlier` plan bit is driven, and the game scripts never set that bit themselves (no caller found) |
| Driving a car or bike, sailing a boat, a real stroller | Need owned vehicle / boat / stroller objects and a child; only the planner bits are driven (`rare-route-bits`, `rare-ip-water`). A long `go_here` may use the household car if it has one |
| Horse riding | Appaloosa Plains save not in the set (BP, IP, SV only); the horse planner bits are in `rare-route-bits` |
| Walking round the University campus | The travel case of save-matrix runs its own steps only; there is no job type for "travel, then a repro". The job covers the load and the first minutes |
| Other worlds | Only BP, IP and SV saves exist. SV jobs run the world-neutral repros (route bits, winter pond, death walk, big crowd) |

Risks to read in the logs: `SimToPlayableGhost` on a living Sim (the CAS-ghost path) and several occult types on one Sim were not tried before; `@upstairs` and `to: pond` fail in a world without them (those steps are optional); a plan with a follower type the Sim is not may fail, which is logged, not an error.

## 5. Queue `tools/harness/queues/rare-scenarios.json`

Ini for the profile jobs: env-on (`RouteAsync`, `RouteGate` Sites+Enforce, `Discourage`), seed 12345, `-disablestoryprogression`; snapprobe2 jobs add `ProbeSnap.Enabled=1, DelaySec=60` (min counters v43), snapp1b jobs add `RouteSnap.Count=1` (v48).

| Job | Save | Probe | Min |
|---|---|---|---|
| `bp-rare-winter-pond` | BP Spring | snapprobe2 | 6 (noEnv) |
| `bp-rare-thunderstorm` | BP Spring | snapprobe2 | 6 (noEnv) |
| `bp-rare-fullmoon-werewolf` | BP Spring | snapprobe2 | 8 (noEnv) |
| `bp-rare-route-bits` | BP Spring | snapprobe2 | 6 |
| `bp-rare-ghost-walk` | BP Spring | snapprobe2 | 6 |
| `bp-rare-occult-walks` | BP Spring | snapprobe2 | 8 |
| `bp-rare-death-walk` | BP Spring | snapprobe2 | 6 |
| `bp-rare-big-crowd` | BP Spring | snapprobe2 | 8 |
| `ip-rare-ip-water` | IP Spring | snapprobe2 | 6 |
| `sv-rare-route-bits` | SV Spring | snapprobe2 | 6 |
| `sv-rare-winter-pond` | SV Spring | snapprobe2 | 6 (noEnv) |
| `sv-rare-death-walk` | SV Spring | snapprobe2 | 6 |
| `sv-rare-big-crowd` | SV Spring | snapprobe2 | 8 |
| `bp-rare-winter-pond-p1b` | BP Spring | snapp1b | 6 (noEnv) |
| `bp-rare-death-walk-p1b` | BP Spring | snapp1b | 6 |
| `bp-rare-big-crowd-p1b` | BP Spring | snapp1b | 8 |
| `bp-rare-travel-university` | BP | snapprobe2 | travel case (~30) |

Profile time 108 min plus the travel case; with restarts and loads (~4 min a job) about 3.5 hours.

## 6. Results

| Job | Date (UTC) | Build | Ran | Steps failed | New sites vs bp-snap-probe2 | Writer counters (p1b) | Notes |
|---|---|---|---|---|---|---|---|
| | | | | | | | |

## 7. Effort

| Task | Hours |
|---|---|
| Agent steps, repros, queue, this doc (done) | 3 |
| Night run of the queue (unattended) | 3.5 |
| Reports per job and the new-site list into docs/109 / docs/51 | 2 |
| Fix failed steps after the first run, rerun those jobs | 2 |

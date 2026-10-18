# 117. Routing rare scenarios: repros for probe coverage

Status 2026-10-19: built and statically checked only (§2.11-2.16 and queue 2 added 2026-10-19). **None of these repros has run in the game; every one is UNVERIFIED.** The goal is coverage, not a fix: drive routing through situations a plain profile run on our saves never reaches (weather, moon, occults, vehicles, water, deaths, crowds, other worlds), with the probes logging what they hit, so the unfired sites of docs/109 §6 and the writer counters of docs/94 §15 get data for later study.

## 1. How to run

```
node tools/harness/queue.ts tools/harness/queues/rare-scenarios.json --dry-run
node tools/harness/queue.ts tools/harness/queues/rare-scenarios.json
node tools/harness/queue.ts tools/harness/queues/rare-scenarios-2.json --dry-run
node tools/harness/queue.ts tools/harness/queues/rare-scenarios-2.json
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
| 2.6 | Vampire, fairy, witch | `rare-occult-walks` | `AddOccultType` Vampire, Fairy, Witch in turn on the active Sim, a far walk after each, a `RouteAsFlier` plan | Vampire running; fairy/witch walking (broom and fairy run: §2.16) |
| 2.7 | Mermaid, boat, shark, lifeguard (IP) | `rare-ip-water` | Mermaid occult, `go_here {to: ocean}`; plans to the sea with `options2` `RouteAsMermaid`, `EnablePlanningAsBoat` (+ `EnableWaterPlanning`), boat to deep water, shark, lifeguard; `sim_portal_trip {via: houseboat}` | Water grid and boat legs (docs/100), mermaid follower, houseboat portal |
| 2.8 | Death during a walk | `rare-death-walk` | 8 spawned Sims walk (`crowd_go`); `kill_sim {pick: routing}` four times (Electrocution, last Drown) | Route cancel and object destroy while jobs run (docs/88 destroy waits, `Job_Cancel` 0x59A603 in docs/109 §6 group C) |
| 2.9 | Big crowd to one spot | `rare-big-crowd` | 30 spawned Sims + household, three `crowd_go` waves (home lot, farthest community lot, home) | Steering among many agents (extends `steer-crowd`), footprint churn; watch commitMB |
| 2.10 | University | queue job `bp-rare-travel-university` | save-matrix travel case to University with snapprobe2 armed (as `bp-snap2-travel`) | Campus load, lot-table misses; for walking round campus see §2.11 |
| 2.11 | Walking in another world | `rare-world-walk`, run by `profile.travel` (queue 2) | `profile-world.ts --travel university\|france` runs the save-matrix travel case with `--stay` (its trip code and fail-fast checks, the Matrix-* save-as first; no save away, no trip back, save fixes left as the ini sets them), then the profile window and the repro in the destination world: two `go_here {to: far}` (the second crosses back), `sim_visit_lot {lot: far}`, a plan + replan, 6 spawned Sims `crowd_go` (optional: needs a non-active household with a home in that world) | Campus / vacation-world lot tables, terrain and routing in a world no save of ours starts in |
| 2.12 | Owned car and bike | `rare-owned-vehicles` | `own_vehicle {kind: car}` (cheapest entry of the parking-space purchase list `ParkingSpace.sPurchasableVehicleInfo`, owner lot home, into the Sim's own inventory, else placed; preferred vehicle), `sim_visit_lot {lot: far, vehicle: true}` (reserves it, as `CarOwnable.VisitCommunityLot` does, then the game's visit), home the same way; then `own_vehicle {kind: bike}` and the same two trips | Vehicle path legs (`GetInVehicleRouteAction`), parking, car-only edges (docs/51 I-99-9) with a real car |
| 2.13 | Stroller with a toddler | `rare-stroller` | `make_sim {age: Toddler}` (`Sim.MakeRandomSim` at the active Sim: joins the household of that lot), `own_vehicle {kind: stroller}` (first catalog product named *stroller*), `stroll` (`Stroller.GoOnStrollSocial` with that stroller: a walk to a lot 0..360 m away, ~2 Sim hours); a baby and a second stroll optional | Stroller path type and follower (docs/11 `0xb00` class) on a real walk |
| 2.14 | Horse riding outside Appaloosa Plains | `rare-horse-ride` (BP and SV) | `make_sim {species: Horse, age: Adult}` (`Sim.MakePet`, liking 50 with the active Sim), `ride` (queues `Sim.Mount`), `ride {to: far}` and `ride {target: home}` (`Terrain.RideHere`, the tests-skipping definition; plain Go Here is refused while mounted) | Mounted routing (car planning off), large-animal follower `0x4400` with a real horse |
| 2.15 | Full-moon zombies | `rare-zombies` (noEnv) | full moon at 22:00 (`test_env`), the game's own wave `LunarCycleManager.TriggerLunarEvents` (`reflect_call_async`, private static), then `zombies {spawn: 4, target: home}` (townies passing the game's `IsZombifiable`, instantiated on the active lot, `Sim.BeReanimatedSolo`, then Go Here) and `zombies {spawned: true, to: far}` (Zombie buff, `Origin.FromFullMoon`, on 6 spawned Sims) | Zombie walk style, grave-rise placement near the active Sim, slow crowd |
| 2.16 | Fairy flight, witch broom | `rare-flight-broom` | Fairy occult, FairyMagic 4, `do_interaction {interaction: fly}` (ICanFly, optional), far walk (FairyRun); Witch occult, `own_vehicle {kind: broom}` (`Sim.GrantWitchTraitBroom(true)`, the hidden inventory broom; reserved), `sim_visit_lot {lot: far \| home, vehicle: true}` | Broom vehicle legs (brooms count as bikes in `Sim.GetVehicle`), fairy run style |

## 3. Agent changes (ts3agent, built, not run)

| Command | Change |
|---|---|
| `test_env` (mode fixed) | New `weather` (Weather enum name, default sunny as before), `intensity` (Light/Moderate/Heavy for rain or snow: `ForceRequestRainWithIntensity` / `ForceRequestSnowWithIntensity`), `temperature` (debug temperature override flag + value; without it the flag is cleared), `snow_level` (`Debug_SetSnowLevel`), `freeze_ponds` (`Debug_SetPondFreezeLevel(100)` plus the FrozenSolid pond state by reflection: the end state of the game's own freezing steps, which fire no event either). Any mode but read: `hour` jumps the clock with `SimClock.AddOneHour` (at most 24 steps; alarms in between fire at once). Read-back adds `pond_state` and `hour` |
| `sim_route_to` | `options` / `options2`: `Route.RouteOption` / `RouteOption2` names set on top of the Sim's own options before the plan; `to: pond \| ocean \| far` as the goal. Result lists the options set |
| `go_here` | `to: pond \| ocean \| far` |
| `crowd_go` (new) | Every `spawn_sims` Sim (and the household with `household: true`) gets a user-directed Go Here to one point (`target`, `to`, or `x, z`); `max` caps the count |
| `kill_sim` (new) | `Sim.Kill(DeathType)` (the game queues `Urnstone.KillSim` at MaxDeath priority) on a named Sim or a spawned one; `pick: routing` (default) prefers one that is routing now; the result says whether it was |
| queue `profile.noEnv` | Passes `--no-env` to profile-world.ts: no test_env guard, which would otherwise turn winter into spring and move a full moon away mid-run |
| queue `profile.travel` (2026-10-19) | `university \| future \| france \| china \| egypt`: passes `--travel` to profile-world.ts, which first runs `save-matrix.ts --cases travel --to <world> --stay` and fails the run when the trip fails; `timeoutMin` must cover the trip (60 in queue 2) |
| `save-matrix.ts --stay` (2026-10-19) | Travel case ends on arrival: no save away, no trip back, the save fixes not switched (the job's ini decides); the trip-out travel save checks still count |
| `sim_visit_lot` (2026-10-19) | `lot: far` (farthest community lot from the active Sim); `vehicle: true` reserves the `own_vehicle` object (`Sim.SetReservedVehicle`) before the visit |
| `own_vehicle` (new) | `{kind: car \| bike \| stroller \| broom, sim?, name?}`: car / bike from the purchase list sorted by cost (bike: an `AdultBicycle` that is not a motorcycle or scooter, else `BicycleAdultStreet`), stroller from the catalog, broom by `GrantWitchTraitBroom(true)`; owner lot = home (`Sim.CanUseVehicleRightNow` needs it), the Sim's own inventory (the family inventory does not count) else placed, preferred vehicle; root `@vehicle`. Result: type, where, can_drive |
| `make_sim` (new) | `{age?: Toddler, species?: Human, gender?: Female}`: `Sim.MakeRandomSim` / `Sim.MakePet` at the active Sim's position (joins that lot's household); a horse gets liking 50 with the active Sim; root `@made` |
| `stroll` (new) | `{child?: @made, sim?}`: `Stroller.GoOnStrollSocial` with the `@vehicle` stroller |
| `ride` (new) | `{horse?: @made, target \| to \| x,z}`: not mounted -> queues `Sim.Mount`; mounted -> `Terrain.RideHere` to the goal |
| `zombies` (new) | `{spawn?: n, spawned?: bool, target \| to \| x,z?}`: risen townies (`IsZombifiable`, `BeReanimatedSolo` at CriticalNPCBehavior, as `PossiblySpawnZombie` without its 20% roll) and / or the Zombie buff on the spawn_sims Sims, then a Go Here for each. Ours are not in the game's sunrise list: they stay zombies until the game closes |

Point search for `to`: `pond` = representative point of the nearest world pond (lot ponds not searched); `ocean` = 10 m into the sea found on rings of 10..400 m round the Sim (the `sim_portal_trip` search, now shared); `far` = centre of the community lot farthest from the Sim.

## 4. Not driven, and why

Status 2026-10-19, after §2.11-2.16. Script sources read, nothing run [verified in the scripts, not live].

| Scenario | Now | Why / limit |
|---|---|---|
| Zombies | Driven (§2.15) | Spawn path found: `LunarCycleManager` sunset alarm `TriggerLunarEvents` (full moon only: 2 townies get the Zombie buff, then an hourly 20% `PossiblySpawnZombie`). No "zombies on" option is read in that code; the lunar options only set cycle and phase |
| Fairy flight | Driven as far as it exists (§2.16) | There is no fairy flight route mode: a fairy's run uses the `FairyRun` walk style (SimWalkStyleRules); `ICanFly` is an animation in place. `RouteAsFlier` stays plan-only (`rare-route-bits`): no game caller sets it |
| Witch broom | Driven (§2.16) | Brooms are owned vehicles (`MagicBroom`); the joy and stunt rides are private pie-menu interactions with no destination and are not driven |
| Car, bike | Driven (§2.12) | Whether a leg is driven is still the planner's choice (vehicle path type); teens need a licence (Generations); bikes are off in worlds with special car rules |
| Stroller | Driven (§2.13) | Toddler, not a newborn: a baby made by `MakeRandomSim` lies on the floor (the game's own birth has the mother hold it); the private `GoOnStroll` needs a Sim picker, so the social variant is used |
| Horse riding | Driven in BP and SV (§2.14) | No world check for horses in the scripts (EP5 installed is enough; apartments refuse pet adoption). Not checked: rider age limits of `Mount`, an untrained horse refusing (the made horse is random) |
| Boat sailing | Not driven | Plan bits only (`rare-ip-water`); an owned boat needs a dock or water spawn, not looked at |
| Walking round the University campus, vacation worlds | Driven (§2.11) | One trip per job (~30 min of the 60 min timeout). The future (Oasis Landing) works with `travel: future` but has no job: its portal needs Into the Future set up in the save (docs/77) |
| Other home worlds | Not driven | Only BP, IP and SV saves exist; queue 2 adds SV for the horse. Appaloosa Plains itself needs a save |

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

Queue 2 `tools/harness/queues/rare-scenarios-2.json` (2026-10-19), same ini and probe (snapprobe2, v43):

| Job | Save | Repro | Min |
|---|---|---|---|
| `uni-rare-world-walk` | BP, then a trip to University (`profile.travel`) | `rare-world-walk` | 6 (+ trip, timeout 60) |
| `fr-rare-world-walk` | BP, then a vacation trip to France | `rare-world-walk` | 6 (+ trip, timeout 60) |
| `bp-rare-owned-vehicles` | BP Spring | `rare-owned-vehicles` | 7 |
| `bp-rare-stroller` | BP Spring | `rare-stroller` | 6 |
| `bp-rare-horse-ride` | BP Spring | `rare-horse-ride` | 6 |
| `bp-rare-zombies` | BP Spring | `rare-zombies` | 7 (noEnv) |
| `bp-rare-flight-broom` | BP Spring | `rare-flight-broom` | 7 |
| `sv-rare-horse-ride` | SV Spring | `rare-horse-ride` | 6 |

Profile time 51 min plus two trips (~30 min each); with loads about 2.5 hours.

## 6. Results

| Job | Date (UTC) | Build | Ran | Steps failed | New sites vs bp-snap-probe2 | Writer counters (p1b) | Notes |
|---|---|---|---|---|---|---|---|
| bp-rare-winter-pond | 2026-10-18 17:00 | tested | PASS 7.9 min | 2/15 (@route.Replan TargetException) | not analysed yet | - |  |
| bp-rare-thunderstorm | 17:07 | tested | PASS 7.8 min | 0/11 | not analysed yet | - |  |
| bp-rare-fullmoon-werewolf | 17:15 | tested | PASS 9.8 min | 0/13 | not analysed yet | - |  |
| bp-rare-route-bits | 17:25 | tested | PASS 7.7 min | 12/29 (all Replan calls) | not analysed yet | - | **void**: every replan failed, the option bits were never exercised |
| bp-rare-ghost-walk | 17:33 | tested | PASS 7.7 min | 1/9 (Replan) | not analysed yet | - |  |
| bp-rare-occult-walks | 17:41 | tested | PASS 9.7 min | 1/14 (Replan) | not analysed yet | - |  |
| bp-rare-death-walk | 17:51 | tested | PASS 7.8 min | 0/10 | not analysed yet | - |  |
| bp-rare-big-crowd | 17:59 | tested | PASS 9.9 min | 0/9 | not analysed yet | - |  |
| ip-rare-ip-water | 18:09 | tested | PASS 7.7 min | 5/17 (Replan) | not analysed yet | - |  |
| sv-rare-route-bits | 18:16 | tested | PASS 7.8 min | 12/29 (all Replan calls) | not analysed yet | - | **void**, as bp |
| sv-rare-winter-pond | 18:24 | tested | PASS 7.7 min | 6/15 | not analysed yet | - | **void**: no pond point near the Sim in SV (go_here, sim_route_to, crowd_go) |
| sv-rare-death-walk | 18:32 | tested | PASS 7.8 min | 0/10 | not analysed yet | - |  |
| sv-rare-big-crowd | 18:40 | tested | PASS 9.7 min | 0/9 | not analysed yet | - |  |
| bp-rare-winter-pond-p1b | 18:50 | snapp1b | PASS 7.8 min | 2/15 (Replan) | not analysed yet | not read yet |  |
| bp-rare-death-walk-p1b | 18:58 | snapp1b | PASS 7.8 min | 0/10 | not analysed yet | not read yet | 23 possible stuck Sims listed (log only) |
| bp-rare-big-crowd-p1b | 19:06 | snapp1b | PASS 9.8 min | 0/9 | not analysed yet | not read yet |  |
| bp-rare-travel-university | 19:16 | tested | PASS 4.9 min | - | not analysed yet | - | trip home fix works live (docs/77 §2.3) |
| uni-rare-world-walk | 19:21 | tested | PASS 9.7 min | 1/12 (Replan) | not analysed yet | - |  |
| fr-rare-world-walk | 19:31 | tested | FAIL 2.8 min | - | not analysed yet | - | trip to France PASS, then agent `test_env` NullReferenceException (no SeasonsManager in vacation worlds); fixed in e519e07, rerun after an agent build |
| bp-rare-owned-vehicles | 19:34 | tested | PASS 8.7 min | 1/11 (Replan) | not analysed yet | - |  |
| bp-rare-stroller | 19:43 | tested | PASS 7.7 min | 4/9 | not analysed yet | - | **void**: no stroller or baby could be made (expansion content missing or household full) |
| bp-rare-horse-ride | 19:51 | tested | PASS 7.8 min | 1/10 (Replan) | not analysed yet | - |  |
| bp-rare-zombies | 19:59 | tested | PASS 8.8 min | 0/11 | not analysed yet | - |  |
| bp-rare-flight-broom | 20:08 | tested | PASS 8.7 min | 0/12 | not analysed yet | - |  |
| sv-rare-horse-ride | 20:17 | tested | PASS 7.8 min | 1/10 (Replan) | not analysed yet | - |  |

Night 2026-10-18/19 (chains 24-25, `tested` = the pinned 0.10.1 build, `snapp1b` = ts3native 0.27.0). A PASS here only means the job ran to the end: the queue did not yet fail a job on a failed repro step (fix held on branch, b0d062f). `@route.Replan` fails with TargetException in every job that calls it (cause under investigation), so replan-driven parts of each job are missing. Next: new-site analysis against bp-snap-probe2, then reruns of the void jobs.

## 7. Effort

| Task | Hours |
|---|---|
| Agent steps, repros, queue, this doc (done) | 3 |
| Queue 2: travel option, vehicle / stroller / horse / zombie commands, 6 repros (done) | 3 |
| Night run of queue 2 (unattended) | 2.5 |
| Night run of the queue (unattended) | 3.5 |
| Reports per job and the new-site list into docs/109 / docs/51 | 2 |
| Fix failed steps after the first run, rerun those jobs | 2 |

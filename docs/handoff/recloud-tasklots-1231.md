# Lane recloud-tasklots-1231: lots with bird cages and caged small pets go out again (WIP)

Branch `feature/recloud-tasklots-1231` from `feature/recloud-stampwalk-1231` @ e8cab26761 (worktree `C:\ts3wt\native-change-1231`).
Design: task-lots design 2026-12-31 (way 1, steps A and B). Not pushed, no game run.

## Built
- Census: `recloud-tasks:` once per world load (2 ms a step in RtStep) and on `recloud-tasks?` (adds one line per object: class,
  cause, parent, `proxy=`, bird cage `tick=` = mLastUpdateTime). It counts lots per cause over loaded lots that are not clouded;
  the other re-cloud refusals are not evaluated, so "only the task check" is not proven by the number.
- `recloud-failafter` (Repro- saves only): next page-out returns -29 in native behind EA's record call.
- `cloudedrecloudcagedpets` (kCloudedRecloudCagedPets, default off): allows the exact EA BirdCage class and EA-assembly MinorPet
  classes whose parent is a bird cage or EA pet terrarium. Loose pets, marine life, mod and unknown classes refuse.
- Task and OneShot execute types now refuse with the switch OFF too (today's test was `== Threaded` only).
- After a failed page-out: `recloud tasks-after-fail ... proxy= missing=`; a missing proxy is a FAULT line. No restart is tried:
  `Simulator.AddObject` would change the object id.
- EA's writer: this tree has no own page writer; OutWrite is the only route. An own writer must send these lots to OutWrite.

## Claims
- [inferred] an ended Threaded script starts again on its next walk. Managed code cannot see the script context, so `proxy=`
  does not prove it runs. Only the bird cage `tick=` moving proves it; minor pets have no such field.

## Checks
- EA 1.69 compile via build-fixes rc=0 (both commits). Native build.cmd + native selftest ok. recloudtrigger ok (step A only).
- NOT run: `recloud` suite (13 min, limit 1500 s), so new tests and mutants are unproven; recloudtrigger after step B;
  selftest-all; gate-check.

## Done 2026-12-31 (second agent)
- `recloud` suite on 168fe961f9: unit checks pass; the 7 `tasklots` mutants (19-25) are each killed by a named failing check (exes rerun by hand, no crash).
- Task/OneShot refusal with the switch off: KEPT. [verified, IL of every `GetScriptExecuteType` override in the EA 1.69 and Steam 1.67 assemblies]
  GameObject returns None; BirdCage, MinorPet, MarineLifeBase, Sim, Lot return Threaded; nothing returns OneShot or Task. So it refuses no lot the base
  allowed with EA objects. Only a script-mod or store class overriding it with OneShot/Task is newly refused (lot stays loaded); that its script would
  be ended by the lot save is [inferred].

- Suite on the head: rc=0 for `recloudtrigger`. `recloud`: unit checks and 269 of 269 mutants caught; one wiring pin was red (also on the branch base:
  293ac1f2fb moved the S3 Global rehold to `if (s.Stepped)` in the detach step and left the count at 12). Pin fixed to 11 plus that line; wiring part
  then rc=0 (52 of 52 caught), the 269 mutants not repeated.

## Left
2. Repro + queue `recloud-tasklots-1231-ea` (NOT written). Base: `tools/harness/queues/recloud-scripttask-rerun2-1227.json` and repro `recloud-scripttask-sv`
   in `tools/harness/repros.json` (born new game, `buy_object` BirdCage on lot 0x6C11001CBF267060, `recloud:`/`recloud-poll`/`recloud-in:`/`recloud-status`).
   Open point: how to get a pet into the cage. Try `put_on` (surface = cage id, a bird product; minor pets may not be Buy products) or an EA debug
   interaction (`MinorPetTerrarium+DebugImmediateStock` exists for terrariums; check `list_interactions` on the cage with testingcheats on).
   If neither works, add a test-only ts3agent command.
   Steps: `recloud-tasks?` (keep cage and pet ids), switch `cloudedrecloudcagedpets` on, lot out, page in, `recloud-tasks?` twice with a wait: same ids once
   each and `tick=` different between the two reads (FAIL otherwise); then `recloud-failafter` (only on a `Repro-` save: save the born game under that
   name first), page-out, `tick=` advancing again and `missing=0`. HOLLOW without a lot-out line. Then `tools/harness/test-audit.ts` on the queue.
3. Register builds (builds.json), docs/index.md line, docs/51 entry, PLAN.md row, push.

## Game test: findings of the third agent (2026-12-31). Repro, agent command and queue still NOT written
Everything here was read in the EA 1.69 IL [verified] unless tagged. It answers the open point in item 2.

**Pet into the cage.** EA's own put-in is one call: `MinorPetTerrarium.Stock` and `MinorPet.PutInTerrarium` both do
`pet.ParentToSlot(cage, cage.PetContainmentSlot)`; Stock then calls `SetBehaviorSMCStateActive()` and `StartBehaviorSMC(..)`.
`MinorPet.Make(species, setCaptured: true, startBehavior: false)` creates the pet out of world (null when the species has no data).
`DebugImmediateStock` is NOT a route: it only adds the pet to the cage's inventory. `AllowsPetType` guards the cage; BirdCage allows birds.

**Script proof for pets (corrects "minor pets have no such field").** `MinorPet.Simulate` loops: `mBehaviorSMCState` 1 (StopRequested)
makes the pet's own script stop the animation and write 2 (Stopped); then it sleeps `BehaviorAlarmCallbackFrequency` sim minutes. Outside
that loop only `SetBehaviorSMCStateStopped` (called by Stock) writes 2. So: set 1 by reflection, wait, read 2 = the script runs; still 1 =
dead script. Then call `SetBehaviorSMCStateActive()`. It works on any lot; `mHunger` does not, it moves only when
`DoesLotSupportTerrariumBehavior()` is true (active lot, outside, or the household's home). The empty cage and the bird cage use `tick=`.

**Plan for the test-only agent command `cagepets`** (new handler, registered in SystemHandlers.cs like `RegisterForceRakePick`, row in
`docs/data/gameplay-preconditions.csv`; refuse the household's home lot and unknown scope; pure verdict in its own `*Core.cs`):
- `setup`: put a pet in each given cage, optional loose pet. Use a species with no captured pet in the world, so the world-wide count of
  captured pets of that species must be exactly 1 afterwards (0 = missing, 2 = doubled, wherever the copy is).
- `ping`: write state 1 on each pet; `read`: one line with count, same id, parent is its cage, state 2, cage `tick=` moved, verdict PASS or FAIL
  with the reason; then set the pets active again.
Unit cases for the verdict: pass, missing pet, doubled pet, dead script (state 1, or `tick=` unchanged), never clouded (no lot-out line).

**Queue.** Base repro `recloud-scripttask-sv` steps 0-15 (control re-cloud included), EA lineage pins as in `recloud-stamp-1228-ea.json`.
- Job A: buy bird cage, terrarium and empty cage; setup, ping and read; switch on with read-back; `recloud:` out, `recloud-in:`, ping and
  read; last the loose pet: refused, naming the loose pet's id.
- Job B: same lot, save as `Repro-...`, menu, load it, `recloud-failafter`, `recloud:`; require `fail write` and `missing=0`, then read.
  Do not copy `"recloud: FAIL": 0` from the base queue's logForbid into this job.
- `CloudedSaveGuardCore.SaveNotRepro` lets a never-saved new game through (the load name is no `.sims3`), so `recloud-failafter` is not
  limited to `Repro-` saves alone. Job B must load the `Repro-` save itself.
- Longest step: `recloud stage=done ms=...` already carries the longest step (`CostLinesCore.StepTail`) and `recloud-commit:` the parts.
  `logReport` prints only proven or not proven, never a number. Either read the step in a repro step whose answer the result shows, or
  add a number form to `logReport`. Report only, limit 200 ms, target 50 ms.
- Expected minutes are not known: no run or dry-run of this queue exists.

## Fourth agent (2026-12-31): item 1 done, repro and queue written by the fifth agent below
Commit 6ce0fa8aa4. The agent and ts3fixes compile against EA 1.69; `cagepets` selftest ok (13 made-up reads: pass, missing, doubled, dead
script and more). No game run: that the commands work in the game is [inferred].

**Commands** (`CagePetsHandlers.cs`, verdict in `CagePetsCore.cs`; the lines in the sections above that name a `setup` op are superseded):
- `cagepets_put {cage: "{{cage}}"}` puts a pet in and tracks the cage; `{cage, empty: true}` only tracks it; `{loose_near: id}` places a loose pet
  on that object's lot (answer keys `pet`, `in_lot`). It refuses the home lot, a world lot and an unknown household.
- `cagepets_proof {op: "ping"}`, then a wait, then `{op: "read"}`: `cagepets: PASS cages 3 pets 2 alive` or `cagepets: FAIL <reason>`.
  A read uses up its ping. The empty cage must be a BirdCage: a terrarium has no script of its own.
- Test-world rule: `CloudedSaveGuardCore.TestWorld`. Harness new game = the world file `load_world` stored in AppDomain `ts3agent.newgame`,
  cleared when that world quits. Check in the smoke: if EA raises the quit event between `load_world` and the new world, every command
  refuses with "test worlds only" [not checked]. `recloud-failafter` uses the same rule, so job B can run in the born new game; no save and
  reload is needed.

**Next, in this order**
1. Two repros in `tools/harness/repros.json`, both starting with steps 0-15 of `recloud-scripttask-sv` (through the control page-in):
   - `recloud-cagepets-sv` (job A): `buy_object` BirdCage, MinorPetTerrarium and a second BirdCage (keep `cage`, `tank`, `empty`); three puts; ping, wait,
     read PASS; `recloud:`, poll with the same `retryOn` until `recloud out` (add `"hollow": "the lot never went out"` to that until, so never
     clouded = HOLLOW); `recloud-in:`, status `out 0`; ping, wait, read PASS; then the loose pet, `recloud:` and a poll that must match
     `runs a script task the save would end` with the loose pet's id.
   - `recloud-cagepets-fail-sv` (job B): same up to the first PASS; `recloud-failafter` must answer `armed`; `recloud:`; poll until
     `recloud: FAIL write -29 (lot stays loaded`; ping, wait, read PASS.
   The wait after ping must pass one `BehaviorAlarmCallbackFrequency` (sim minutes, value not read); poll nothing with `read`, it uses up the ping.
2. Queue `tools/harness/queues/recloud-tasklots-1231-ea.json` from `recloud-stamp-1228-ea.json`: `gateBranch` this branch, ts3fixes built with
   `build-fixes.ts --on` for `kCloudedRecloudCagedPets`, new agent, asi and fixes pins (none registered). `logRequire`: the
   `settings on: ... kCloudedRecloudCagedPets` read-back; job A one `recloud out` line; job B `tasks-after-fail .* missing=0`. The base's logForbid
   `recloud: out lot=... (refused|fail|FAIL)` must not go into job B, and job A's final refusal is another line (`recloud refused lot=`).
3. Never-clouded verdict test (HOLLOW comes from the harness, not from `CagePetsCore`), queue dry run, `tools/harness/test-audit.ts`.
4. Not run: `cagepets` mutants, the `TestWorld` mutant, `recloud` and `recloudtrigger` suites after 6ce0fa8aa4, selftest-all, gate-check.
   `saveguard`: its 680 and 1378 checks pass, but the shape pin "the world load keeps a lot given up on out of the background fill" is red.
   It reads `CbWorldLoaded` in `CloudedBorn.cs`, which 6ce0fa8aa4 does not touch; it needs a fix before the gate.
Build with `TS3_REF_DIR=<main checkout>/game-copy/assemblies-ea169`; this worktree has no game-copy.

## Fifth agent (2026-12-31): repros, queue and never-clouded test written. No game run
This replaces items 1 to 3 of "Next, in this order" above.
- Repros `recloud-cagepets-sv` (job A) and `recloud-cagepets-fail-sv` (job B); queue `tools/harness/queues/recloud-tasklots-1231-ea.json`.
  The switch is read back twice: a repro step reads `Instantiator.kCloudedRecloudCagedPets`, the log needs the `settings on:` line.
- Job A until: out or refused for an object ends the poll. Never clouded = HOLLOW; refused for the cage = FAIL. `cagepets` selftest checks both.
- [verified, IL] `BirdCage` and `TerrariumRodent` extend the abstract `MinorPetTerrarium`, so the repro buys `TerrariumRodent` by name. The
  pet loop sleeps `BehaviorAlarmCallbackFrequency` sim minutes, code default 5 (game tuning can change it); the wait after a ping is 90 s.
- World quit: `World.OnWorldQuit` is a native callback, so managed code does not show whether it comes after `load_world`. The cage commands
  and `recloud-failafter` are called only after the new world is live. If the quit clears the mark after `load_world`, waiting does not help:
  every command answers "test worlds only". [not checked in a game] The first `cagepets_put` of job A shows it.
- `test-audit.ts`: the only violations left are the three pins, not built or registered yet. Proposals not taken: fold the two jobs (job B
  needs its own clean lot), and a time limit under the sum of all allowed waits. The dry run (`--no-preflight`) plans both jobs and ends with exit 2 until the pins are registered (its audit step).
- `saveguard`: the red pin is fixed on the joined branch by 0d0d56aad2 (reads the whole method, not 900 characters); the first lines of
  `CbWorldLoaded` are the same on both branches. Take that commit, do not write another fix. [not run here with it]

**Next**
1. Rodney 2026-12-31: log every lot refused for an object script. NOT started (token limit). Own commit, small offline check.
   - There now: `recloud refused lot=0x..: object .. (id ..) runs a script task the save would end` on every try, first object only, no class.
     The census (`RcTcStep`, once per world load, 2 ms slices, normal play) logs only counts per cause. `recloud-task lot= object= class= cause=
     parent= proxy=` is written by `recloud-tasks?` only; its `parent` is the parent object id, not the parent class.
   - Missing: assembly, parent class, script type, per-object lines in normal play, once per lot and object, a count per class and reason.
   - Proposed lines (not in code yet; WP5 must use the same):
     `recloud-script-refusal lot=0x<16 hex> reason=<TkNames cause> object=0x<16 hex> class=<full type name> assembly=<name> origin=<EA|mod> base=<full parent type name> script=<Threaded|Task|OneShot>`
     `recloud-script-refusals class=<full type name> reason=<cause> objects=<n> lots=<n>`
   - Where: the census lambda in `RcTcLot` (already sliced) plus both `RcTaskRefusal` calls, for objects that arrive after the census. One seen
     set of lot + object, cleared at world load. Check that `RcTaskKindOf` still names the cages with the switch on: allowed objects are not
     refusals and must not be logged as such. Log file only, nothing in the save, allow list unchanged.
2. Build and register asi, fixes (`--on` for `kCloudedRecloudCagedPets`) and agent as `recloud-tasklots-1231-ea169`; dry-run without `--no-preflight`.
3. Take 0d0d56aad2, then the checks of item 4 above, selftest-all, gate-check.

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

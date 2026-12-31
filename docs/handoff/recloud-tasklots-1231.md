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

## Left
1. `timeout 1500 node tools/selftest/recloud/run.ts`, rerun recloudtrigger; fix what fails.
2. Repro + queue `recloud-tasklots-1231-ea` (one job per exe): save copy with an occupied bird cage and a terrarium;
   `recloud-tasks?`, switch on, lot out and back, `recloud-tasks?` (same pet ids once each, `tick=` advancing over two reads);
   `recloud-failafter`, page-out, `tick=` advances again, `missing=0`. FAIL on a missing or double pet, HOLLOW without a
   lot-out line. Run test-audit.ts on it.
3. Register builds (builds.json), docs/index.md line, docs/51 entry, PLAN.md row, push.

# tasklots-marine-1231: sharks / dolphins no longer keep a dive lot loaded

Branch `feature/tasklots-marine-1231` (from c7de1e4844). Worktree `C:\ts3wt\tasklots-marine-1231` (game-copy is a junction).
Design: `C:\ts3wt\_selftest-logs\marine-life-cloud-design-1231.md`. Nothing run in game.

## Done
- Code (commit 9a5efe991c): `CloudedMarineCore.cs` (order, refusals), `CloudedMarine.cs` (game side), one block in
  `CloudedRecloud.cs` before the census, pre-check omit (`McOmit`); the final check before the write stays strict.
- Switch `cloudedrecloudmarine` / `kCloudedRecloudMarine` = False (needs re-cloud on).
- Wait loop read [V] (Shark+SharkAttack.Run IL_01c3-01fd): not attacking -> StandardExit; attacking with no
  mActiveRoute and no mRouteTargetSlotAvailable -> StandardExit; else LoopIdle + Sleep(1). Clearing both fields ends it.
- Spawner: EA drops the entry on the object's ObjectDisposed event (`ObjectSpawner.OnObjectDisposed`) [V subscribe calls,
  [I] that Destroy raises it]. After Destroy, a listed entry is dropped with that same handler and logged.
  It happens before page-out, so the paged spawner never holds it.
- `node tools/selftest/marine/run.ts --mutate`: OK, 10 mutants caught (no scope-guard refusal).
- ts3fixes + ts3agent compiled, `build/marine-steam167/` (game-copy/assemblies) and `build/marine-ea169/`
  (assemblies-ea169). sha256 prefixes: ea169 fixes fa5185e379289d28, agent 40ee5f72a08dd4a4; steam167 fixes
  ed816e5517838ce3, agent c322b85a9b9fb8fe. Not registered.

## Open
- Repro: no agent command makes a shark or starts an attack. Add a test-world-only one (spawn with
  `MarineLifeBase.MakeRandomShark` + `TryToPlaceAndFadeIn`, attack with `RequestState(AttackInit, npc)`), then the queue
  with arms A-D (base: tools/harness/queues/recloud-cancel-npc-1224.json), dry run, test-audit.ts. Not started.
- selftest-all and native selftest not run on the commit.
- Docs: PLAN.md, fix ledger, docs/51 not updated. No counters reserved (log lines only).
- "Under 200 ms": free-check limit is 150 ms (`kFreeUs`); total time not measured or logged.
- Failed cancel: the animal stays marked Destroying (motionless) until a later scan; if the player arrives first it
  stays motionless. The design wants it destroyed on that retry anyway: not done.
- Free check does not look for a leftover SharkAttack jig. Mermaid SummonShark interaction is not cancelled.
- Unproven in game: the lot reaches the job with a shark on it (no other earlier refusal), cancel lets the NPC go in
  time, scuba posture stays, new sharks after page-in, save and reload.

## Part 2 (stopped at the context cap)
Done in code (replaces the "Failed cancel" and "Under 200 ms" open items above):
- Every way out after `Mark` destroys the marked animal (NPC still held, household arrives); the lot then stays for that
  scan. Attack jigs (`mSharkAttackJig`, read by reflection before the cancel) that are left are destroyed (`DropJigs`).
  No NPC reset. Spawner entry drop unchanged (same `Destroy`).
- Budget: `kStepUs = 50000`; cancels and destroys go on in the next step when it is used, refusals are rechecked after
  each yield. Log `recloud marine lot=0x... time us=<longest step> total-us= steps=`.
- `tools/selftest/marine`: new cases and mutants. Base test passes. Not proven: that the new test fails on the old core.

Exact next step:
1. `node tools/selftest/marine/run.ts --mutate` (15 mutants; over 280 s on the loaded PC, so run it in the background).
2. Old-core check: compile MarineTest.cs against `git show 68590575fd:mods/ts3fixes/src/CloudedMarineCore.cs`, expect FAIL.
3. Compile ts3fixes + ts3agent for EA 1.69 and Steam 1.67 (`CloudedMarine.cs` changed, not compiled since).
4. Repro `recloud-tasklots-marine-1231-ea` (not started). Plan:
   - ts3agent handler (new `MarineHandlers.cs`, register beside `RegisterLotsSpecial()` in HarnessHandlers.cs:51):
     `marine_state` {count, classes, states, npc posture}; `marine_spawn` (reflect protected
     `MarineLifeSpawner.SpawnObject()`); `marine_attack` (`shark.RequestState(MarineLifeStateType.AttackInit,
     npc.SimDescription)`, refuses household / selectable / unknown); NPC diver through `ScubaDive(new Args{sim: name})`.
   - Reuse `scuba_dive` / `scuba_state` (LotsSpecialHandlers.cs) and `sim_visit_lot` (how: goto) to leave the lot.
   - Re-cloud the dive lot: `reflect_call Ts3Fixes.Fixes.CloudedBornCheck ["recloud:0x<lot>"]`, poll `recloud-status`.
     IslaParadiso.world, switches kCloudedRecloud + kCloudedRecloudMarine via `build-fixes.ts --on`.
   - Arm order: household on lot (refused, shark untouched), household leaves, NPC attack (NPC lets go, keeps scuba
     posture, lot out), household back (new shark), leaves (rest shark, lot out), save, reload, status.
   - logRequire `^ts3fixes: recloud marine lot=0x[0-9A-F]{16} time us=`; logForbid
     `recloud marine .* time us=([2-9][0-9]{5}|[0-9]{7,}) `.
   - gameplay-preconditions.csv row, repro above `sweep-*`, dry run, test-audit.ts.

## Part 3 (stopped at the context cap, 2026-12-31)
Done:
- Mutants at c1015359a3: rc=0, 15, no FAIL (the c1015359a3 message and Part 2 calling it unfinished are out of date). m7 loops
  forever; its exe was killed by hand, which counted as caught. run.ts now has a 60 s timeout per exe (base rerun OK).
- Old-core check: MarineTest.cs against the 68590575fd core fails (4+ FAIL lines).
- ts3agent compiles EA 1.69 and Steam 1.67 (rc=0): game-copy/ts3agent.package.tasklots-marine-1231-{ea169,steam167}.
- Repro `recloud-tasklots-marine`, preconditions rows, queue tools/harness/queues/recloud-tasklots-marine-1231-ea.json.

Open, in order:
1. `node tools/setup/build-fixes.ts --on kCloudedRecloudMarine,kCloudedRecloudAuto=False`, once with TS3_REF_DIR=game-copy/assemblies
   (Steam; did not finish within 20 min on the loaded PC, run in the background) and once with game-copy/assemblies-ea169;
   copy build/ts3fixes-on-kCloudedRecloudMarine-kCloudedRecloudAuto.package (NOT build/ts3fixes.package, that one has the
   switch off) to game-copy/ts3fixes.package.tasklots-marine-1231-{steam167,ea169}. Steam is done (rc=0), only EA is open.
2. `native/ts3native/build.cmd <out>` (the queue needs game-copy/ts3native.asi.tasklots-marine-1231-ea169; no registered build matches).
3. Register asi, fixes, agent in builds.json (builds.ts; lineage).
4. Queue dry run, test-audit.ts, selftest-all, gate-check, PLAN.md / docs status. Do not start the queue while another runs.

## Part 4 (2026-12-31)
Done (this replaces the "Part 2" and "Part 3" open lists; the mutants are finished):
- ts3fixes EA 1.69 and Steam 1.67 built (rc=0): game-copy/ts3fixes.package.tasklots-marine-1231-{ea169,steam167},
  sha256 06186920210525d4 / 294ea8a171767fa1.
- m7 caught by run.ts itself (60 s timeout), rc=0; new option `--mutate --only <i>`.
- ts3native sources equal c7de1e4844 (no native change); EA 1.69 asi is built with `CL=/DTS3A_TABLE` +
  `native/ts3native/build.cmd build/marine-asi-ea169`.
- Reserved, not yet written: docs/12399 (marine life clouding), docs/51 section 889. Design text:
  `C:\ts3wt\_selftest-logs\marine-life-cloud-design-1231.md` (outside the repo).
- The asi build hit its 590 s limit inside the native selftest.exe and was killed (not a test FAIL, no verdict).
  build/marine-asi-ea169/ts3native.asi (sha256 025175f8a0dc7c3c) is written but unverified: rebuild with a limit of
  30 min or more before registering it. Nothing of this agent is still running.

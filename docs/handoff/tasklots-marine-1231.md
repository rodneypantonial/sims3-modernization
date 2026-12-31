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

# Handoff: save-audit-small-1222 (2026-12-22, second agent)

Branch `bugfix/save-audit-small-1222` from c12459cb1b, worktree C:/ts3wt/save-small-1222 (game-copy is a junction). Pushed to dev.

## Done
- J3-1..J3-4 (8175c77672), G2-5 (6406525ba6), G2-4 (26a87cf6d3), G2-3 (29d1c0eec8).
- F5 park gate only (06b4f038b0): FpGate reads SaveInProgress() besides sSaveBarrier. savebarrier shape check updated; selftest PASS (17 shape checks, 7/7 mutants).
- Managed build (tools/setup/build-fixes.ts) on 06b4f038b0: 0 errors, 0 unresolved refs. G2-4 now compiled. Output build/ts3fixes.package; native build/small/ts3native.asi (native source unchanged since 29d1c0eec8).

## F5: rest of the design is wrong, not built
- "Move thaw to the completion CbStep polls": not needed. SbRunOnce freezes again around the write (CloudedSaveBarrier.cs:209, 235). Only the queued gap is open, and clouding steps there already read SaveInProgress().
- "Move FarSaveDone / StoneSidecarSave to that completion": CbStep's poll (BuSaveDetach) sees only SaveInProgress false, not whether the write succeeded. The point that knows the result is CbSaveHook.SaveGameHook (r == 0; it already runs PlayedSyncKey there), but it is installed only with the clouding hooks, and editing its IL needs a kept legacy copy (docs/1021 section 5). Needs its own design.
- What that leaves open [verified in decompiled OptionsModel.SaveGame: async unless synchronous]: on an async save FarSaveDone / StoneSidecarSave commit before EA writes. A failed save leaves a sidecar stamp that no save matches. [inferred] An async Save As commits under the OLD save key, so the old save's far block is replaced.
- FarObj lot re-parking in the gap: not gated; FlushParked sets a park dwell of sim time [inferred enough while the clock stands].

## Not done
1. G2-3 mutant marker ("a copy cut off by a crash has the final name"): NOT run. The selftest-scope guard denies mutant runs to lane agents; not worked around. The merger runs it at the fold. [inferred] killed: with `WCpy(part, dst)` the planted .part is never removed, so the test assert fails.
2. docs/index.md line, fix ledger rows (docs/data/fix-ledger.jsonl: J3-1..4, G2-3, G2-4, G2-5, F5 gate), PLAN.md top bullet.
3. builds.json: `node tools/builds.ts add <file> --name ts3fixes.package.save-small-1222` and `ts3native.asi.save-small-1222` with a lane lineage (not `integration`: `register` would repin integration queues to a build without integration fixes). Also pin ini and agent set entries as the queues need.
4. Queue files (design below), `node tools/selftest-all.ts`, then `node tools/harness/gate-check.ts --branch bugfix/save-audit-small-1222 --json` (check no other gate or TIMING run holds the lock).

## Queue design (two new repros in tools/harness/repros.json, one queue each; do not arm)
J3-1 `clouded-lottype-nextsave-sv`: steps 0..10 of clouded-lottype-sv; save_game Repro-J31; recloud-kind:vacant; set_speed pause; reflect_call CloudedBornCheck recloud-lottype:out:kMisc_NoVisitors; value_check reflect_get Ts3Fixes.Fixes.sSmPend.Count atLeast 1 (hollow); main_menu; load_save Repro-J31.sims3 with waitS 0 (8 passes, one a second, would empty the list anyway); value_check sSmPend.Count atMost 0 at once; delete_scratch. Check reflect_get can walk a static list's Count.
G2-5 `clouded-pageout-hhswitch-sv`: clouded-frozen-pageout-sv up to recloud-kind:venue (step 14); right after "begun" call switch_household {household:"@other"}; then the repro's recloud-in, RecloudPending 0, roundtrip differs 0; compare household inventory / owned objects of both households before and after. Need an observable that the switch landed while the job ran (recloud-poll running after the switch, hollow otherwise). switch_household refuses on vacation, University, future.
Queue format: copy tools/harness/queues/clouding-worldquit-reset2-1220.json; set gateBranch to this branch.

## For the merge
CloudedRecloud.cs, CloudedBorn.cs (CbWorldQuit line) are near bugfix/save-audit-fixes-1222 edits. FarSimPark.cs one line added.

## Background runs
None alive.

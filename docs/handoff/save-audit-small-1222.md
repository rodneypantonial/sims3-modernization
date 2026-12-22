# Handoff: save-audit-small-1222 (2026-12-22)

Branch `bugfix/save-audit-small-1222` from c12459cb1b, worktree C:/ts3wt/save-small-1222 (game-copy is a junction). Pushed to dev.

## Done (one commit each)
- J3-1..J3-4 (8175c77672): sSmPend cleared at quit and load; sCiOut, sRhHhTrips at quit; sRcDamaged reset at quit unless a native -99 / -20 set it (sRcNativeFault). worldquitreset 25/25 with mutants.
- G2-5 (6406525ba6): CloudedCore.OhStale, owner answers asked again after a household switch. householdexempt ok, 141/141 mutants, 2 sites listed.
- G2-4 (26a87cf6d3): CleanupUnsafe reads sSaveBarrier. savecleanup selftest wiring check + mutant.
- G2-3 (29d1c0eec8): .keep copy made as <name>.part, renamed when whole. Native build (small) + native selftest ok.

## Left
1. F5 (not built, not re-checked beyond DisposeSpread.cs:195-205). The hook runs FpSaveFlush and FarSaveFlush, then SaveOrig, then thaws in finally; on the async path SaveOrig can return before EA writes (audit, I). Design: keep FarSaveDone / StoneSidecarSave gated on the write having happened, i.e. move thaw + sidecars to the point where EA's write ends when synchronous is false (the completion CbStep already polls), and add SaveInProgress() to FpGate (FarSimPark.cs:117) so no Sim parks in between. Repro: SaveGame(false) with a forced refusal, compare sidecar with save. Touches CbStep (other agent's file): merge point. The FpGate line alone is a small safe first step.
2. `node tools/selftest-all.ts` (incremental) not run on the head.
3. docs/index.md line, fix ledger rows (J3-1..4, G2-3, G2-4, G2-5), PLAN.md.
4. builds.json registration and gate-check: not done. Native build output build/small/ts3native.asi, managed build/ts3fixes.package (built before G2-4).
5. New mutant marker in savewrite.cpp ("a copy cut off by a crash has the final name") not run through run-mutants.

## For the merge
CloudedRecloud.cs, CloudedBorn.cs (CbWorldQuit line) are also near bugfix/save-audit-fixes-1222 edits (CbSaveFlush / CbStep untouched here). No fix needed in ClearNpc.cs / DesimSave.cs.

## Game runs needed
J3-1 (change lot type in save A, quit, load B of the same town, compare lot objects); G2-5 (switch household during a frozen page-out). Nothing queued.

## Background runs
None alive.

# Handoff: copy-first save (step 3 of "never stop the player")

Branch `bugfix/copy-first-save-1227` (worktree `C:\ts3wt\copy-first-save-1227`), base `773fc1562` (separate-save lane)
plus step 2 cherry-picked (1c1aa2419, 4986b3631, c14912b97, 2012832b3, bfb20b48f).

## Built [verified by offline selftests only]
- `SeparateSaveHook.SaveHook` runs `SgCopyFirst` before EA writes: one settle, lots out / short / no scripts get one
  full copy (`KeepFrom` + op 19). `SaveRun.sSgCopyHeld` stops `SgKeepWrite` from copying again. Short lots first judged
  inside the write (not at the helper's settle) still go through the old arm.
- Copy fails: `SepName` free name, `SaveOrig`, `SgRefusedUnlessNew` lets it write; the name is remembered until world quit.
- Second save: `SbQueue` waits (no ceiling but the gate's 60 s staleness). Travel / town move keep the 30 s ceiling.
  Any number of waiters queue, each writes in turn. Still 11 only when not in a task (the other save cannot go on).
- One notice per lot and session; one for the new name.
- Selftests saveguard (sepsave 378), savebarrier, householdexempt: pass. Mutant lines added, not run.

## Not done
- Lot-source-keep failed review and is being fixed on its own branch: pick up its new commits.
- `.keep` total size log once per session (native `savewrite.cpp`, after `SwKeepCopy` succeeds). No rotation was added.
- Docs/1061, PLAN.md, fix ledger, build, builds.json, queue, full selftest-all, gate. No build or game run.

## Unproven [inferred]
- Autosave and the pause-menu save both reach `OptionsModel.SaveGameSynchronous`.
- EA's `LoadFileName` after `SaveOrig(true,false)` (either value is handled).
- The in-game compile (`Sims3` mono) of the new code; only the offline csc saw it.

## Step 4: sites that still refuse (lines in this commit)
On the copy-ok path these still run after the helper; on the new-name path the first three are bypassed.
- CloudedSaveBarrier.cs 383 (`CslSaveRefuse | SgRefuse | BuSaveRefuse`, incl. CloudedSaveGuard.cs 405 `SgOutRefuse`)
- CloudedSaveGuard.cs 1025, 1036 (`SgKeepWrite`, no copy armed; skipped whenever the helper holds the copy)
- Not through the helper: CloudedSaveBarrier.cs 239 (kept name), 244 (town move), 367/450/456 (`DsRefuse`),
  385 (copy-only write), CloudedSaveGuard.cs 445 (`SgKeepsOld`, save-as over a file), travel and move routes.

# Handoff: release-tests-fix2-1231

Branch `bugfix/release-tests-fix2-1231` (worktree `C:\ts3wt\release-tests-fix2-1231`), from `69f7842983`. Test files only. Stopped on the context limit; no game run, no push.

## Done
- `793aacbec2` release-5: trip-wait-stuck `^save-guard:` / `^travel-hold:` keys now start `^ts3fixes: ` (userdiag.cpp:743, no timestamp in ts3native.log; no excerpt of these two lines found), timeoutMin 125. Already covered: 20 lots out, 20 hold-end lines, equal object counts (roundtrip mustMatch), no replay-before-ready, no judge-late. hhcleanup smoke job deleted; the two keep jobs require `hhcleanup: hh=` and `at cleanup saveId= played=` lines.

## Second pass (8b3a9555fb, 3dfe04f1f1, 997578b610, 9a5edf316b, 19b612aa76)
- Done: release-5 (non-zero requires; hhcleanup jobs on clfinal1231d, 1229b had no at-cleanup line), release-0 rerun4, release-1 (not damaged/pageinfirst), save-own-a 70, resortstaff 70/80, walk-stale-1229 marked superseded.
- Refuted: the back-reference \2 in trip-short-wait-1228 is right (objects is group 2); safespot already has DxDiagCache 0; repro-wiring exit 1 was a wrong file name (repro-wiring-selftest.ts passes).
- Left: item 5 (release-4b control package), item 7 (pair-mismatch save_result).
- Dry-runs of release-0 rerun4, -1, -5 still exit 2: pinned ini lacks Clouded.StaleRestore, OlderPage, UnboundHoldSteps (release-5 did at 69f7842983 too); goes away with the final repin.

## Left (findings 2-9 as in the task)
- Same anchoring fault: `recloud-walk-stale-1229-ea.json`, jobs recloud-stale-on/off-ea169, key `^clouded-savecomplete: status` needs `ts3fixes: ` (CloudedSaveAll.cs:195-199 writes it with DiagLine). None in repros.json. The other agent's files were not reported on.
- 3: release-1: `"recloudAuto": true` on job release-matrix-bp-trip-ea only, say in bp-smoke's note it is the baseline; timeoutMin alarmcarry 90, damaged 90, pageinfirst 80.
- 4: release-0 rerun4: not started. Look at save-matrix.ts `recloudFirst` (lines 156-277, "running recloud" at 250) for the single job slot.
- 5: famswitch yes-save and et-yes timeoutMin 80 (waits sum 94 min for both, the same repro shape).
- 6: safespot-asleep-save-ea ini `Startup.DxDiagCache` 0; save-own-a 70.
- 7, 9: not started. 8: resortstaff smoke 70, keep 80 (repro wait sums 79 and 113 min).

## Coordinator items (S, 1-4), not edited
- S verified: `kCloudedSeparateSave` = true (Instantiator.cs:1374); an overwrite copies first (CloudedSeparateSave.cs:~320, `SgCopyFirst`), logs `save-guard: copy first, lots=N result=R` (:225); SgOutWarn (CloudedSaveGuard.cs ~455) writes `(copied before an earlier save)` when how == kOutEarlier and skips SgNotice when `sSgCopyHeld` ("the separate save has its own message, SepDoneNotice"). So no-warning is NOT established: check SepDoneNotice's caller and text before reporting it.
- Overwrite confirmed by step order for release-3 older and save-mid (s35/s36), damaged (s31) and both famswitch saves (s30, s37 over s16).
- repros.json step numbers: damaged slot waits at lines 540233, 540415 (maxS 180); pageinfirst 543267, 543313. pageinfirst last save_lot is s26 (no mustMatch); load_save s22 has no dialog_expect before it. damaged load_save s42 has none either; repair-mid already has s51. Edit repros.json as text (JSON.stringify does not reproduce its format).
- famswitch save_game waitS 10: picker s30, et s37.
- 4: save-matrix.ts treats a save with no lot out as skip, not HOLLOW; do not edit (bugfix/savematrix-camera-ring-1231 changes it).

## Checks
Run on release-5 only: fix-repro-check, fixes-require, repro-order-check, test-audit, repro-wiring --self-check (exit codes in the agent report).

## Third pass (41a2eab679 and later)
- release-4b: now on the 1228 set (asi/ini follow-up-fold-1224, fixes save-own-base2-1228, no SaveOwn). Never repin; a PASS is no release evidence. save-own-a timeout 75 min (waits sum 70.3).
- pair-mismatch: strings match NativeGate.cs; old asi is pair 1, so the message is "does not match package ts3n-pair=2". A matching pair FAILs (not HOLLOW), never PASSes. final-repin-1231.js already skips its asi/iniBase.
- walk-stale-1229: queue.ts has no SUPERSEDED handling; queue moved to queues/drafts/*.json.draft. forced-1231 covers it.
- trip-wait-slow-1228: 900 s dialog windows, re-armed before the second load and both travels.
- Dry-runs exit 2 for release-0 rerun4, -1, -4, -5, resortstaff: only missing ini keys Clouded.StaleRestore, OlderPage, UnboundHoldSteps. release-4b and pair-mismatch exit 0.
- Repin: the hhcleanup jobs in release-5 are on placeholder clfinal1231d-ea169.
- Left: trip-short-wait-1228 still holds a trip-wait-stuck copy (test-audit V count-zero, unprefixed travel-hold key, dry-run fails on its old pinned build). bugfix/release-tests-fix5-1231 removes that job; merge takes that removal.

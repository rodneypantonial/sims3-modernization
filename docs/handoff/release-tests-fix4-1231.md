# Handoff: release-tests-fix4-1231

Branch `bugfix/release-tests-fix4-1231` (from fix2 @ `9b40b25125`). Test files only; no game run, no push.

## What the player sees (kCloudedSeparateSave on; read in code, not run)
- Save over an existing file, lot not loadable: `SgCopyTell` (CloudedSeparateSave.cs:521) shows "These lots could not be loaded back completely: ... A full copy of your save was made first." `SgOutWarn` only logs.
- New name (Save As): no copy-first; `SgOutWarn` shows "Saved with lots that could not be loaded back" (no old file).
- Household lot: same path, no household filter.
- Second save with the same lot in one session: NO notice (CloudedSeparateSave.cs:524 and CloudedSaveGuard.cs:453, one per lot and session, deliberate). Not changed.

## Done
`8e08b8f190` release-3, `28cff0334c` release-1, `647251f17a` release-2: keys, repro waits and dialogs, timeouts.

## Checks
JSON parse, fix-repro-check, fixes-require, repro-order-check: 0. repro-wiring --self-check: 1 (same on base per the task, fix2 agent). test-audit --at write: release-3 0, release-2 0, release-1 2 (count-zero on bp-smoke and bp-trip `clouded-ids: walk` keys, jobs not touched here).

## Second pass 12-31
- release-1 `clouded-ids: walk` key: now `steps=[1-9][0-9]* ` (source counts the step before logging, so a logged line has at least 1). test-audit 0.
- release-2 famswitch: allowed waits sum to 129.7 and 129.9 min; `timeoutMin` 80 to 135.
- New notice keys checked against source format strings, queue-level regexCases present and passing; no change. Not covered on purpose: `(full copy first, of a file written without one)` and the new-name notice.
- OPEN: `queue.ts --dry-run` exits 2 on release-1, -2 and -3. The pinned 1229b/1230 builds' ini lacks `Clouded.StaleRestore`, `Clouded.OlderPage`, `Clouded.UnboundHoldSteps`, which the repo ini ships since `2d03f6e299` (already in 69f7842983). Fix: build from a head with these keys and repin (merger). Not waived with iniDiffOk: the release queues must test what players get.
- The dry run created a `game-copy` junction and `build/` in this worktree; remove it only with the cleanup tools.
- repro-wiring --self-check: 0 here and on base (`repro-wiring-selftest.ts`), correcting the 1 above.

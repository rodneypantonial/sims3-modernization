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

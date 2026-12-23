# Handoff: third fold (notes from the second fold, 2026-12-23)

Carried over, not merged into the second fold (PR #3 comment 7964797131 notes them as missing from master; neither is a save fix):

- `b6706cfd5` on `bugfix/farcost-names-1223`: far child/beeper census (docs/1041). [verified: not an ancestor of the fold head]
- `e90c63b73`: adds `farcost` to the ts3agent switch names list. [verified: not an ancestor of the fold head] Needs a ts3agent rebuild. [inferred]

The save fix that comment asks for, `bugfix/fhalarm-v035-body-1223` @153a6b8f7, is in the second fold. [verified: ancestor of the fold head]

## Owed: mutation runs (second fold, waived)

Duet's merged runs (`69954a52d`) are in the fold. These 29 files still have no current mutation record [verified: gate-check on ab80bc2c47]. Run them, record them, then merge.

- `mods/ts3fixes/src/`: `ClearNpcCore.cs`, `CloudedCarryCore.cs`, `CloudedCore.cs`, `CloudedSaveGuardCore.cs` (stale record), `CostLinesCore.cs`, `TokenPruneCore.cs`, `UnloadDesimCore.cs`
- `tools/`: `counter-slots.ts`, `default-branch.ts`, `export-plugins.ts`, `git-env.ts`, `hh-lint.ts`, `pr-evidence.ts`, `pr-preflight.ts`, `publish-public.ts`, `save-merge-real.ts` (no selftest touches it), `selftest-all.ts`, `selftest-cache.ts`, `selftest-lock.ts`, `selftest-trace.ts`, `switch-evidence.ts`, `turbo-compat.ts`, `worktree-clean.ts`
- other: `tools/claude-clear-probe/driver/drive.ts`, `tools/harness/fix-repro-check.ts`, `tools/harness/gate-check.ts`, `tools/harness/skip-fixed.ts`, `tools/release/pre-gate.ts`, `tools/setup/build-fixes.ts`

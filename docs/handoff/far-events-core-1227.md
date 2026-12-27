# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), stacked on `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.1,
docs/1067 (branch far-events-rest) §3-§5.

## Done
- Interface for F1-F13 (below). All switches default off. `node tools/selftest/farevents/run.ts` passes (run once).
- Reserved: `doc-1064` (row in the main checkout's live reservation file).

## Done since (2026-12-27, second pass)
- Slots reserved (no free block of 100 or 65 left, so five): `fixes-9463` 9463-9512, `fixes-9766` 9766-9805, `fixes-9420` 9420-9459,
  `fixes-6320` 6320-6339, `fixes-6393` 6393-6407. Code and docs/1064 updated. `reserve --at` needs `node --max-old-space-size=8192`
  (hundreds of worktrees) and takes some minutes.
- Rodney's D1-D6 are in `FarEventCore.cs` and docs/1064 §4 (`kD5PromOnlyTiedTeens` is now `kD5BodiesOnlyWhenViewed`).
- The two mutant markers moved from `run.ts` to `FarEvent.cs` (the runner reads markers only from the mutated file):
  `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarEvent.cs --check "node tools/selftest/farevents/run.ts"`, 2 killed with `--dry`,
  so no record was written.
- check-docs-code and `tools/static/check-live-map.ts` pass (1122 hooks, 0 constant gaps).

## Open
1. Package NOT compiled (another worktree's selftest-all was running throughout): `tools/setup/build-fixes.ts` (needs EA assemblies,
   `TS3_REF_DIR` or `game-copy/assemblies`), then `builds.json` row and lane gate.

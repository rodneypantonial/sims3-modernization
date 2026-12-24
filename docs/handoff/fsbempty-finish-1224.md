# fsbempty-finish-1224 handoff
Branch `bugfix/fsbempty-finish-1224`, worktree `.claude/worktrees/fsbempty-finish-1224`. Not pushed.

## Done
- FsbEmpty: EA's `Car.GetOut`, 5 passes, then placement (bus, school, home lot; never a clouded lot); no spot = bus kept, retried every 30 s; save flush places at once. No new switch.
- Saved bus with a rider (1055c1976a): once per new world `FsbAdopt` makes it the live bus again (rule `FarSchoolBusCore.Orphan`), then the same empty-and-retry path. farschoolbus switch.
- EA on load (decompiled): only destroys out-of-world `IDeletedIfOutOfWorldOnLoad` cars (LotManager ~2676); an in-world bus keeps its persisted passenger list, nothing empties it. The household's bus stays owned by CarpoolManager's persisted `mCar` [inferred: default field persistence].
- Selftest `tools/selftest/farschoolbus/run.ts` passes. Package compiled clean, staged `game-copy/ts3fixes.package.fsbempty-1224`, registered in builds.json.
- Household decision at the code and in docs/1024.

## Queue dry-run `fsbempty-riders-1224`: exit 2
Job preflight 9 ok 0 fail. Blockers: `V superseded` (pins rc1219-fold2-1218-ea169; `node tools/harness/repin.ts thirdfold1223t-ea169 --queues fsbempty-riders-1224` at fold) and `P pending-ledger` rows from 12-17 branches (not ours).

## Left
- Repin at fold, then dry-run again. Not armed.
- Mutants (the `// mutant:` lines, incl. 4 new on Orphan) not run. selftest-all, gate-check, push: not run.
- No save/reload step for the gap: would need a new test hook that drops the record with riders aboard. Offline only.

## Risks (only a game run proves)
- Placement calls and `FsbAdopt` not run in game: passenger list and `CreatedFromCarpoolManager` surviving a load, the rider's posture after load.
- Adopted bus that stays on screen is emptied at the 8 min ceiling, else once unseen. School fallback is lost after reload (bus spot, then home).
- A mod's own school bus made outside CarpoolManager with no driver or a pool driver, mid-ride at load, would be adopted.

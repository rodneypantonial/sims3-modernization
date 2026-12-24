# fsbempty-finish-1224 handoff
Branch `bugfix/fsbempty-finish-1224` (from 4213112333), worktree `.claude/worktrees/fsbempty-finish-1224`.

## Done
- FsbEmpty: EA's `Car.GetOut`, 5 passes, then placement (bus, school, home lot; never a clouded lot); no spot = bus kept, retried every 30 s; save flush places at once. No new switch.
- Household decision at the code and in docs/1024. Selftest `tools/selftest/farschoolbus/run.ts`. ts3fixes package compiled (`--tag fsbempty-1224`, in `build/`, not staged, not in builds.json).
- Queue `tools/harness/queues/fsbempty-riders-1224.json` + repro `fsbempty-riders-sv`, test hook `FarSchoolBusCheck board / riders expect ...` (NPCs only). Not armed, not dry-run.

## Left
- Stage the package as `game-copy/ts3fixes.package.fsbempty-1224`, register `ts3fixes.package.fsbempty-1224`, dry-run the queue.
- selftest-all, gate-check, push: not run (task limits).
- Recompile after this commit is not needed: no .cs change since the compile.

## Risks
- Placement calls (`ReleaseSimRef`, `UnParent`, posture reset) compile; not run in game.
- No spot at a save: bus saved with the rider, and after reload no record of it exists, so it would stay.
- Queue covers EA's exit only; forced failures are offline only.

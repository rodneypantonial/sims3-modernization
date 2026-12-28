# quit-sim-reset-1228: skip the Sim placement search while the world is discarded

Branch `bugfix/quit-sim-reset-1228`, worktree `quit-sim-reset-1228` (has a `game-copy` junction: remove only with `cleanup.ts worktrees`). No push, merge or game run.

## Done (2026-12-28)
Passport save gap closed (no skip while `UIManager.TaskCount` > 0, docs/12389). `CheckLiveMap.cs` entry for `quitsimreset` comes from `tools/static/check-live-map.ts` (switch literal now in `HrResetHook`). Build `ts3fixes.package.quit-sim-reset-1228b-steam167` (sha in builds.json), queue repinned, lineage `ts3fixes-quit-sim-reset`.

## Left
1. Mutants: the 5 `// mutant:` lines in `tools/selftest/hhaudit/run.ts`; `run-mutants.ts` refuses lanes, so the merger runs them at the fold.
2. `node tools/selftest-all.ts`, then `node <main checkout>/tools/harness/gate-check.ts --branch bugfix/quit-sim-reset-1228`.
3. Game proof (queue `quit-sim-reset-1228`); check `skipped=` > 0, since the task-count check may keep EA's reset. Default ON only after it.

No background runs of mine are alive.

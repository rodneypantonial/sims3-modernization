# quit-sim-reset-1228: skip the Sim placement search while the world is discarded

Branch `bugfix/quit-sim-reset-1228`, worktree `C:/ts3wt/quit-sim-reset-1228` (has a `game-copy` junction: remove only with `cleanup.ts worktrees`). No push, merge or game run.

## Done (2026-12-28, third agent)
4 review minors fixed (docs/12389). Build `ts3fixes.package.quit-sim-reset-1228-steam167` (sha256 16b5195b786e, tuningDigest 9d38086d0bb5, lineage `ts3fixes-quit-sim-reset`, in `game-copy/`). hhaudit PASS, hh-lint clean, quit-cycle self-check ok, queue dry-run exit 0 (12 jobs). `stallStackOverS` removed from the queue (key only on the quit-stall branch).

## Left
1. Mutants: the 5 `// mutant:` lines in `tools/selftest/hhaudit/run.ts`, not run.
2. `node tools/selftest-all.ts`, then the gate (orchestrator starts them).
3. Default ON only after the game proof.

No background runs of mine are alive.

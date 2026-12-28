# quit-sim-reset-1228: skip the Sim placement search while the world is discarded

Branch `bugfix/quit-sim-reset-1228`, worktree `C:/ts3wt/quit-sim-reset-1228`, from master 2aecd31d22, plus cherry-pick of a9636bed9 (closeGame probe guard). No push, no merge, no game run.

## State (2026-12-28, second agent)
Done: code (exact ids 5/6/7 in `HhAuditCore.QsrSkip`, final-totals flush at state change, world quit, load finished), selftest hhaudit PASS, hh-lint clean, docs/12389 (callers, state 5 kept), index, PLAN.md, fix ledger, queue `tools/harness/queues/quit-sim-reset-1228.json` (8 jobs: smoke, 3 off/on pairs, travel) with repros. No ini entry (switch set by the `patches` step, like `cooldownquit`).
Not done: not compiled, mutants not run, queue not dry-run, gate not run.

## Left (after chain quit-stall-1228 ended: `node tools/harness/track.ts status`)
1. `node tools/build-ts3fixes.ts --help`, build ts3fixes into `game-copy/ts3fixes.package.quit-sim-reset-1228-steam167`; read back the version; `node tools/builds.ts register` it as `ts3fixes.package.quit-sim-reset-1228-steam167` (lineage of `ts3fixes.package.fvcroad-stall-1228b-steam167`). The queue also pins that lineage's asi, ini and ts3agent files: they must exist in game-copy.
2. `node tools/selftest/hhaudit/run.ts`; hand mutants from the 3 `// mutant:` lines in `tools/selftest/hhaudit/run.ts`.
3. `node tools/harness/queue.ts tools/harness/queues/quit-sim-reset-1228.json --dry-run`.
4. When the orchestrator says: `node tools/selftest-all.ts`, then `node <main checkout>/tools/harness/gate-check.ts --branch bugfix/quit-sim-reset-1228`.
5. Default ON only after the game proof.

No background runs of mine are alive.

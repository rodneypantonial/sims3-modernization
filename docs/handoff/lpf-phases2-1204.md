# Handoff: [LoadProfile] phases 2 (2026-12-04)

Branch `feature/lpf-phases2-1204` (worktree `.claude/worktrees/lpf-phases2-1204`), pushed to `dev`. Built (`native/ts3native/out-lpf2`, staged `game-copy/ts3native.asi.lpf2-1204`, builds.json `ts3native.asi.lpf-phases2-1204`), native selftest ok, selftest-all 431 PASS 0 FAIL. docs/371 §8, ledger §665, counters v232.

Open (stopped at the context limit):
- Mutation runs not done: native (drop the `id >= LP_P2 && !g_lpOpen` gate, swap `LP_RET_LOTLOOP` / `LP_RET_WORLDLOT`, drop `g_lpPost = 1`; each should fail `TestLoadProfile2`) and collector (`rest (-?\d+)` -> `(\d+)` should fail the negative-rest regex case). One native build each (~3 min, `build.cmd out-mut`).
- No queue of its own: `world-census-1204` on `feature/street-cloud-1204` merges this branch and needs `"loadProfile": true` on its jobs.

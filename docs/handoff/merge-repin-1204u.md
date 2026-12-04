# Handoff: merge/repin-1204u (2026-12-04)

Branch `merge/repin-1204u` (worktree `.claude/worktrees/merge-repin-1204u`, pushed to `dev`) holds everything; master is NOT fast-forwarded yet.

Why not: at the end, `track.ts status` showed chains `night1204-loadprofile2` / `night1204-loadprofile3` running `chain.ts` from the main checkout, and the branch changes `tools/harness/*.ts` (queue.ts, track.ts, publish-bg.ts). No harness merge into master during a run.

## Left to do (in order)
1. Wait until `node tools/harness/track.ts status` shows no job, no game, no chain.
2. Main checkout has uncommitted live registry edits (`docs/registry.md`, `docs/data/registry-reservations.json`, others). The branch also changes both files, so `git merge --ff-only` refuses. Without `git stash`: copy both dirty files to a scratch folder, `git checkout -- <both>`, `git merge --ff-only merge/repin-1204u`, then put the dirty lines back with `git merge-file <new> <old-master-version> <dirty-copy>` (3-way) and check the reservations JSON still parses.
3. `node tools/agent-merge.cjs finish <branch>` for: bugfix/harness-guards-1204, bugfix/atlas-splitrender-rerun-1204, bugfix/atlas-rdregistry-compare-1204, bugfix/atlas-oneway-binade-1204, bugfix/atlas-slide-bounds-queue-1204, bugfix/atlas-knowncases-rerun-1204, bugfix/atlas-r4-queues-1204t, bugfix/atlas-lazyslide-queue-1204, bugfix/atlas-rdgaps-queue-1204. Several worktrees hold untracked results md / modified docs/ai-usage.md, so finish may refuse: report, do not force. Do NOT finish feature/load-profile-1204 (merged at 41897ef83; its agent may still add work).
4. Push master to `dev` only (never `pub`).
5. Remove the merge worktree's `build-m1204u/` (untracked build intermediates) and the worktree itself once master has it.

## Build set m1204u (registered in docs/data/builds.json)
- ts3native.asi.m1204u `0.36.312-m1204u` fdab91c2, ts3native.ini.m1204u 5936ec65, ts3fixes.package.m1204u d99396c5, ts3agent.package.m1204u 2969705c (= m1203n). Native selftest ok; selftest-all 430 PASS 0 FAIL (after harness-guards).
- Atlas `atlas-main-1204u`: boundless-atlas main d644411 (worktree `boundless-atlas-main1204u`), atlas.asi df052d3d, atlas.package 738c1041 (pkg=482c9bb8), rebase version 28; asi-selfcheck PASS (1036 checks, 0 failed, all runs); log formats unchanged vs 14c5b84. Mod set `game-copy/mod-sets/atlas-main-1204u`.

## Open points
- R5 rdgaps stays on `ts3native.asi.simframe-1204` (export from unmerged `bugfix/simframe-export-1204`).
- `tools/holder-coverage.ts` lives in boundless-atlas, not here.
- feature/atlas-rebase-chain-1203 is not merged; only its rr4 queue was copied.

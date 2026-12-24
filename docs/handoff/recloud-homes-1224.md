# recloud-homes-1224 handoff (2026-12-24, second agent)

Branch `feature/recloud-homes-1224`, not pushed, not run in game. Needs fold.

## Done
- `kCloudedRecloudHomes` default ON, household checks repeated at the commit, per-cause skip tally.
- Native and managed compile; recloudtrigger 203 mutants killed, 0 survived.
- Late-spawned resident: covered by existing page-in hooks (docs/416 sec. 6), no code change.
- Build `ts3fixes.package.recloud-homes-1224` (tuning acd1fac6176e, from 322bfc317f). Queue `tools/harness/queues/recloud-homes-1224.json`, dry run rc 0, pins thirdfold1223t-steam167 asi/ini/agent.

## Left
1. Owned-object count from lane household-leftovers-1224: add it to the `RtCounts` output (`mods/ts3fixes/src/CloudedRecloudTrigger.cs`) or as a step beside `same(...)` in `tools/harness/gen/recloud-auto-visits-1212.mjs` (regenerate the homes entry in repros.json in place), then rebuild and register.
2. selftest-all, gate-check (incl. `--record-mutation`), fix-ledger row if the gate asks, push.
3. The dry run created a `game-copy` junction in this worktree: remove the worktree only with `tools/harness/cleanup.ts worktrees`.

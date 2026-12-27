# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), from `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.

## Done
- Interface, switches (`farevents` + `farev*`, default off), one stub file per lane, selftest `tools/selftest/farevents`
  (11 mutants, pass), README row. Compiles with `tools/setup/build-fixes.ts`; `check-live-map --check` clean.

## Open
1. Slot reservation 9711-9810: `node --max-old-space-size=12000 tools/registry.ts reserve fixes 100 --at 9711 --by
   feature/far-events-core-1227 --what "far events (docs/1064)"` was still running at handoff. Check the main checkout's
   `docs/data/registry-reservations.json` for `fixes-9711` and this worktree's `docs/registry.md` for its row, then commit
   the row. If refused as taken, pick another block and change the `kFev*Slot` constants, FarEvent.cs header and docs/1064.
   - Blocks 0-1999, 6000-6999, 9200-9999 count as full without `--at`. 9420-9519 was refused (9460/9461 in some worktree's source).
   - The tool runs out of memory at Node's default heap (it reads every worktree's source), leaving `docs/registry.md.lock`
     in the main checkout; about 10 min per run.
2. Not done: selftest-all (game running), lane gate, `builds.json` row, PLAN.md.

## For lane agents
docs/1064 §5.1 "F0a built". Edit only your `FarEvent<Lane>.cs` plus the shared entry in your §5.2 row. Build regenerates
`CheckLiveMap.cs` when you add `Patch` calls; commit that. `FevAdd`, `FevHolds`, `FevOnView`, `FevMoodlet` etc. are stubs
until F0b.

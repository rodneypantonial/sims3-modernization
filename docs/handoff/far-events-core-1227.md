# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), from `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.

## Done
- Interface, switches (`farevents` + `farev*`, default off), one stub file per lane, selftest `tools/selftest/farevents`
  (11 mutants, pass), README row. Compiles with `tools/setup/build-fixes.ts`; `check-live-map --check` clean.

## Open
1. Slots 9711-9810 are NOT reserved. Both refusals were very likely self-collisions: the tool counts the numbers and ranges
   written in our own `FarEvent*.cs` stubs as "in source". Move `mods/ts3fixes/src/FarEvent*.cs` out of `src`, run
   `node --max-old-space-size=12000 tools/registry.ts reserve fixes 100 --at 9711 --by feature/far-events-core-1227 --what
   "far events (docs/1064)"`, move them back, commit the `docs/registry.md` row. About 10 min; Node's default heap is too
   small. If 9711 is refused for another reason, change the `kFev*Slot` constants, the comments and docs/1064.
2. Not done: selftest-all (game running), lane gate, `builds.json` row, PLAN.md.

## For lane agents
docs/1064 §5.1 "F0a built". Edit only your `FarEvent<Lane>.cs` plus the shared entry in your §5.2 row. Build regenerates
`CheckLiveMap.cs` when you add `Patch` calls; commit that. `FevAdd`, `FevHolds`, `FevOnView`, `FevMoodlet` etc. are stubs
until F0b.

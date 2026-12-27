# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), stacked on `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.1
("F0a built" lists the interface changes), docs/1067 §3, §4.

## Done
- Interface, switches (`farevents` + `farev*`, default off), one stub file per lane (F10-F12 included), review findings fixed.
- Selftest `node tools/selftest/farevents/run.ts` passes. No selftest-all, gate or game run.

## Open
1. NOT reserved: slot block 9711-9810 and doc 1064 (not yet compiled either). Doc: run `reserve doc` from a checkout without docs/1064
   (it hands out max+1), release if it is not 1064. Slots:
   move `mods/ts3fixes/src/FarEvent*.cs` out of `src`, run `node --max-old-space-size=12000 tools/registry.ts reserve fixes 100 --at 9711
   --by feature/far-events-core-1227 --what "far events (docs/1064)"`, move them back.
2. Compile (only while no selftest-all or gate-check process runs; one ran at handoff) with `tools/setup/build-fixes.ts`, `builds.json` row, lane gate.
3. F0b: the stub bodies in `FarEvent.cs` (`FevClear`, `FevAdd` sets Seed/Key; `FevHh` must also ask `HhInvolved`; drop by `Alive`).

## For lane agents
Edit only your `FarEvent<Lane>.cs` plus the shared entry in your docs/1064 §5.2 row. Build regenerates `CheckLiveMap.cs` when you add
`Patch` calls; commit that. F13 still needs `FevKind` `Alien` and switches `farevnight`, `farevfuture`, `farevhold` (docs/1067 §4.5).

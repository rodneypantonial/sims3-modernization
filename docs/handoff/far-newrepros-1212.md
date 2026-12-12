# Handoff: missing far-Sim repros and queue (2026-12-12)

Branch `bugfix/far-newrepros-1212` from dev `merge/integration-1212d` @a51a05941. WORK IN PROGRESS, nothing run in the game.

## Done so far
- `mods/ts3fixes/src/FarReproChecks.cs` + `FarReproCore.cs`: harness check `Ts3Fixes.Fixes.FarReproCheck` (compiles against EA 1.69).
- `farcensus` prints the old / new moodlet rule counts; counters 9340-9344 (`fixes-9340`).
- ts3agent `switch_household` takes `@fixes:<field>`.

## Left
- repros.json entries, queue `far-newrepros-1212.json`, selftest `tools/selftest/farrepro`, dry run, PLAN / index.

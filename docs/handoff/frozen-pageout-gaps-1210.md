# Handoff: frozen page-out gap fixes (2026-12-10, branch bugfix/frozen-pageout-gaps-1210)

Base: dev `merge/clouded-cost-1208v` @9c37a9972 + `docs/frozen-pageout-checks-1210` @2afb29a1b merged. Docs: docs/399 sec. 10.2, ledger §787, counters 6201-6205.

Done, with offline tests (game not run):
- O1-a: `RcPreDecide` runs after the first census and before the Global hold and the reset (household facts + `CldHeld`; unknown or a throw refuses).
- O1-b: shared predicate `Fixes.HhLinkedNpc` (PlayerSims.cs: linked interaction or shared situation with a household-scope Sim; a throw counts as linked) in `FpoGate`. The site is listed in householdexempt sites.json.
- O1-c: spawners blocked only by the freeze are noted by `SgPreBlock` and `SgGate` (which now takes the spawner). After an F cancel they are replayed by `FpoSpawnReplay` from CbStep (live, unpaused).
- O3-a: `CbFirst` calls `FpoFirst` before anything else, which cancels F (why `first-<why>`).
- O4: handles whose timers repeat on a whole number of days are not shifted (lot release and the dt part of the Global end shift). A dt line is logged on every release.

Tests:
- frozenpageout `--mutate --coverage`: core coverage 91/91 statement lines; 255/255 mutants caught (33 of them new).
- householdexempt: ok, 64/64 mutations killed.
- farsimshells alone: ok, 221/221 core and 42/42 shape mutants, exit 0. So the FAIL seen on the docs branch was load or a flake, not a real failure.
- selftest-all: see the commit message.

Queues: `clouded-frozen-pageout-1210` and `-rerun1-1210` are repinned to `game-copy/ts3fixes.package.fpo-gaps-1210` (asi, ini and agent stay on 1208v) and now require the dt line.

NOT done (left):
- Register the build. Run `node tools/setup/build-fixes.ts` at the commit (the default tuning equals 1208v main, 0 diffs checked). Copy `build/ts3fixes.package` to `game-copy/ts3fixes.package.fpo-gaps-1210`, then run `node tools/builds.ts add <file> --name ts3fixes.package.fpo-gaps-1210 --commit <sha>`.
- Dry-run both queues.
- Run the native selftest.
- Optional fixes not built: O3-b kill list, O4 handle snapshot, O2 native.

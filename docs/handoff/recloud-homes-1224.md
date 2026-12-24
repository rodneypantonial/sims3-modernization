# recloud-homes-1224 handoff (WIP, 2026-12-24)

Branch `feature/recloud-homes-1224`, base 4213112333. Not compiled with build.cmd, not registered, nothing queued, no game run.

## Done
- b8826aa984: `kCloudedRecloudHomes` default ON (code + TUNING_XML); the commit check `RtNpcHold(lot)` repeats the home gate and household-scope resident test.
- WIP commit: per-cause tally of distinct lots and mean objects on the `recloud-auto: sum` line (household, home-off, held, near, view, occupied, wait, home-gate);
  harness ops `recloud-auto:sum`, `recloud-auto:counts-snap:<lot>`, `recloud-auto:counts-diff:<lot>` (test only; they do not check household scope, read-only).

## Gates that protect an NPC home [verified by reading]
- Resident at home: `GetSimsCount`/`RtOccupied` wait, `RtNpcHold` "on the lot".
- Sim heading there: `RtRouteTo`, `RtCrosses` (route cross default on), household walks; arrival at an out lot pages in (`CaArrive`).
- Save running: `RtGate` starts nothing; `RcStep` pauses, sliced walk cancels "save".
- Household: `FarLotExempt`, `Cb2HomeGate` (deeds, travel home, held), `RkExemptSimOn`; gap closed: the last two were not re-checked at the commit.
- Homes also need `unloaddesim` (default on).
- Not verified: a resident not instantiated while away, and instantiated later onto an out home (no hook read).

## Left
1. `node tools/selftest/recloudtrigger/run.ts --mutate`: 201 killed, 2 anchors missing before the last sed (`occupied lot ready`, fixed by sed, not rerun; `route wait: a crossing Sim passes at 2 s`, not looked at, check against base).
2. Compile (`node tools/setup/build-fixes.ts`), selftest-all, register `ts3fixes.package.recloud-homes-1224`.
3. Queue (not armed, dry-run) from repro `recloud-auto-homes-sv` (tools/harness/repros.json): add `recloud-auto:counts-snap:7787005354166349920` before the wait at step 15,
   `counts-diff` after step 17 and after reload (step 23); expect `classes=same sims=N/N gone=0 new=0`; `recloud-auto:status` expect `home-outs=[1-9]` (the fail-if-nothing-paged-out check);
   `recloud-auto:sum`. `reload equal` in recloud-status can be 0, do not rely on it. Drop the old `-homes` variant if a queue still sets it.
4. docs/index.md, docs/416 sec. 6 (says default off), PLAN.md, gate-check.

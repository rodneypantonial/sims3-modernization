# StageLive lots held out of the page sets (2026-12-27)

Branch `feature/fev-stagelive-preload-1227`, from `feature/far-events-core-live-1227` @3b236da5a8.

Problem [verified: code read]: `FevOnView` stages a `StageLive` event only with the camera in the ring, so a lot paged in from
farther by the preload ring or the background fill (floor slices included) showed before its guests were built.

Change: `FevPageHold(lot)` (FarEvent.cs, pure part `FevCore.HoldsPageIn`) keeps such a lot out of the ring's join, the seam's
request pick and the fill. No new switch: needs the far-events kind on. Unchanged: must-loads, camera radius, save, Edit Town,
play flow. `FevComing` now also counts a household or selected Sim whose route ends on the lot (affects staging too).

Checked: `node tools/selftest/farevents/run.ts` ok (far lot held, camera inside ring, household there or on the way, event not
due); package compiles with `tools/setup/build-fixes.ts`.

Not done: selftest-all, gate-check, `builds.json` row, run-mutants, rule review, any game run (waits for the party smoke).
Not tested: the game-side wiring and the route-end read.

## Review fixes (2026-12-27)

- Page hold: closure moved to `FevPageHoldDue`, `FevCore.HasDue` (allocation-free) comes first. [inferred: no ildasm, IL not read]
- A queued preload or fill entry of a held lot is dropped when it would start (`SpiStep`); a ring member still Requested gives
  its cap slot back (`PlScan`). Must-loads go through; a flight already started finishes.
- Cancel: the core has no cancel hook, but the hold now asks `FevAlive`, so it ends at the next check after EA drops the event.

`farevents/run.ts` ok and the package compiles (`TS3_REF_DIR` = main checkout `game-copy/assemblies`). Untested: the game-side
wiring (the queue drop and slot release have source rules only, the `FevAlive` read none) and the new `// mutant:` lines.

## Second review follow-up (2026-12-27)

- A queued entry dropped at start now also takes its Requested ring member out (`PlDropRequested`), so a hold that ends before
  the next `PlScan` leaves no unqueued member pinning a cap slot; the next scan asks again. Must-loads untouched.
- A throwing adapter `Alive` now ends the page hold (the lot shows) and logs once per record. Everywhere else it still counts
  as alive, so a parked EA event is not dropped on an adapter bug.

`farevents/run.ts` ok and the package compiles. Untested in game: the queue drop and ring member removal, the hold ending on a
cancelled or throwing event, the route-end read. All have source rules only.

## Gate papers (2026-12-28)

- Added: design section in docs/1064, builds.json row `ts3fixes.package.fev-stagelive-preload-1227-ea169` (from e3e9cba21).
- No game run: the package holds the FvcRoad code; wait for the coordinator.

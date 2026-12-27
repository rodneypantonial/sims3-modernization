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

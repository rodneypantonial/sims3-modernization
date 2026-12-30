# visit-home-1230: cloudedvisit (greyed visit to a clouded home)

Design: visit-home-design-1230.md (case A). Built, compiled, offline tests run, not run in game.

- `VisitWant.cs`: menu test hook, one wanted lot for 30 s, `visittest:<lotId>|claim|again` op.
- Hold: `RtNpcHold(lot)` answers "visit wanted" (game-started re-clouds only, via `RtStay`).
- Repros: `visit-home-off-1230`, `visit-home-on-1230`, `arrive-hitch-1230`. Never run; they skip the design's
  `sim_visit_lot` step, identity checks and the on-camera control.

Left: build registration, queue, game run.

# Jig reload A/B, handoff 2026-12-31

- [verified] Chain `jig-reload-ab-1231` at dc713d8a61: 5/5 PASS (10:35-10:44). A mop Jig saved mid-mop (Born=0) is present after load in both Born arms, two loads each, at 0 s and 10 s. This load does not lose it in this repro.
- [inferred] The missing Jig in save-matrix run-1 was lost on the save side or by EA. Not tested.
- Not the shipping setup: the save is made with Born=0 and both born0 lookups run Born=0 (the variable under test).
- Lookup jobs declare `noRoutes` (queue.ts): paused loads plan no route; RouteAsync stays on.
- Open: gate stamp is for dc713d8a61, not for this docs commit; `verdict.ts` from the main checkout reads VOID (no rows there), rows are in the lane worktree.

## Born=1 save proof (queue jig-born1-save-1231.json, 2/2 PASS at 6ca6b5fc31)

- Results: [2026-12-31-queue-jig-born1-save-1231](../data/results/2026-12-31-queue-jig-born1-save-1231.md). The `OK` form of the born line is required since the review after that run.

- Rerun [2027-01-01](../data/results/2027-01-01-queue-jig-born1-save-1231.md) at build 5827d5ad0f: 2/2 PASS (09:35-09:40 PHT).
- make with born1 saves only while the mop interaction runs; lookup born1 strict FAILs unless the saved Jig is there (same id, class, lot, level, within 0.5). The id held over a load in the 5/5 run of jig-reload-ab-1231.
- No agentArm sim_gone_load in the new queue: its delegates on household Sims would be written into the save.
- Settings: the pinned ini equals master's shipped ini, and the pinned fixes tuning lacks nothing the v037into release package has on. The v0.3.7 tag ini itself ships Born=0, RecordSkip=0, KeepScriptState=0 (all on here).
- A PASS proves one mop Jig on one lot and save, loaded paused, is there at 0 s and 10 s. It does not prove the Sim resumes mopping, unpaused play, other Jig kinds, or a clouded lot (the Jig is on the active lot).
- Done: queue jig-born1-save-1231 2/2 PASS on 2027-01-01 (the look read `mopRunning` ran in game in that rerun at 5827d5ad0f). Rule review PASS at b0471e1f3a.
- LEFT: incremental selftest-all, gate, push, fold.

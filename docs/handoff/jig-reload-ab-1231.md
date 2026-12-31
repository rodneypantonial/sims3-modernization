# Jig reload A/B, handoff 2026-12-31

- [verified] Chain `jig-reload-ab-1231` at dc713d8a61: 5/5 PASS (10:35-10:44). A mop Jig saved mid-mop (Born=0) is present after load in both Born arms, two loads each, at 0 s and 10 s. This load does not lose it in this repro.
- [inferred] The missing Jig in save-matrix run-1 was lost on the save side or by EA. Not tested.
- Not the shipping setup: the save is made with Born=0 and both born0 lookups run Born=0 (the variable under test).
- Lookup jobs declare `noRoutes` (queue.ts): paused loads plan no route; RouteAsync stays on.
- Open: PLAN.md and save-matrix doc not updated; gate stamp is for dc713d8a61, not for this docs commit; `verdict.ts` from the main checkout reads VOID (no rows there), rows are in the lane worktree.

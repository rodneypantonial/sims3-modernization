# Handoff: gap F, Sim-blocked unload stub (2026-12-05)

Branch `gaps/f-desim-stub-1205` (on `gaps/e-classifier-1205` fc55899ab), worktree `.claude/worktrees/gaps-f-1205`. Design and
gap table: docs/370 §42. Build `ts3fixes.clouded-gapf-1205`, queue `clouded-desim-gapf-1205` (dry-run clean, NOT ARMED).

## Open (in order)
1. **Re-cloud port (D10)**, separate commit on `feature/recloud-1204`: in `RecloudDecide`, before refusing on a Sim on the lot / a
   Sim's `LotHome` / occupied (R4), call `ClearArea(lot, "recloud", false, out refs)` when `UdOn()`; lift those refusals only when it
   returns true; R4's occupied fact still added for every NPC home when the switch is off. Mutation: drop the `UdOn()` gate -> the
   R4 selftest case must fail. Needs `UnloadDesim.cs` + `UnloadDesimCore.cs` cherry-picked first.
2. **docs/372 pointer (D11)** on `feature/street-cloud-1204` (file not on this branch): "Sim-blocked page-out of a street uses
   docs/370 §42 `UnloadDesim.ClearArea` / `BeforeEnter`; no own de-sim code." Atlas tile page-out and paging: same note in the Atlas docs.
3. D4: `SimDescription.Instantiate(Vector3 ..)` callers that put a Sim on a born lot by position (grep callers, hook the base overload with `LotManager.GetLotAtPoint`).
4. D2 / D7 / D13 (docs/51 I-660-29, I-660-30): trace description-held lot references field by field; pets/horses.
5. Then Rodney arms the queue.

## Notes
- `IsPlayerSim` (not `HouseholdExempt`): de-instantiation is a fake/teleport class change, `HouseholdToo` never lifts it.
- selftest: `tools/selftest/unloaddesim/run.ts` (+ `--mutate`: 7 mutations, all killed).

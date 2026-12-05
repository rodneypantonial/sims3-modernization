# Handoff: household job / school lots clouded between commutes (docs/370 §56), 2026-12-05

Branch `gaps/rh-household-1205` (on `gaps/rh-live-1205` 7bde24f6e), worktree `.claude/worktrees/rh-household-1205` (game-copy junction made).

## Done
- Pass 1: rule core `CloudedRhHouseholdCore.cs`, `CloudedRabbitHoleHousehold.cs`, census `tools/selftest/rhhousehold/readers.tsv`
  (90 rows), fail-closed reader table, harness ops `rhhh`, `rhhhreaders`, `commute-base`, `commute`, queue `clouded-rhhh-1205.json`.
- Pass 2 (§56.6): park redesigned (FixHook masks the owner id of household-scope job / school / quit careers with one known out
  row, EA's fixup runs in full, id restored; `RhHhBind` does EA's bind step once the lot is in). Guards built 37 of 73: RepairLocation,
  FixUpCareers placeholder, AssignSchool pin, Dispose via re-cloud park (`RhHhDetach`), CarpoolLotEndLocation (x5 rows), by-window
  rows (window end + 15 min), policy rows. `Career.StartWorking` compensation (`CompensatedStartTicks`). Self-test 20/20 mutants,
  census check (every row names a defined guard, code rows = census rows).
- Readers still NOT ok: 36 rows `RhHhTodo`, so household lots still stay in (fail closed).

## Next (in order)
1. Choke point `Career.CreateWorkInteractionInstance` (+ CreateWorkOrCarpool, GetInteractionToTakeSimToWork, PushGoWork, car menu,
   teleporter, routine machine): page-in is not synchronous (objects init over frames, rebind in RhTick), callers do not accept null.
   Build a stand-in interaction on the Sim ("wait for job lot") that calls `RhHhDemand`, waits for `RhHhBind`, then pushes EA's
   work interaction; log the wait so `RhHhCompensate` pays it back.
2. NRE G rows: hide-the-parked-job wrapper (cm.mJob/mSchool null for the call) for `BeforeExitRabbitHoleAndRouteAway` (548 checked:
   vanilla answer false), then read and do the same for `RabbitHole.InRabbitHole`, `Restaurant.GetCostForSim`, Opportunity NotWorkplace.
3. Synchronous P rows (`LeaveJobNow` x2, transfer, holiday bonus, phone, beepers, ProSports, opportunities, Film age-up, BegForJobBack):
   either the stand-in wait (interaction-driven ones) or keep-in rules (e.g. teen near age-up keeps the school lot in for graduation).
4. `OfficeLocation` / `Sim.CareerLocation` (autonomy) / `WorkMapTag.Target` / `Opportunity.MapTagTarget`: map-view page-in hook
   (default plan, Rodney to confirm) ; record tag `kCloudedRhHouseholdMapTagRecord` only if a per-row owner record lands.
5. Shortcut to upgrade: `RhHhLotOf` uses row career bits (unique row only); a per-row owner-guid record removes the ambiguity.
6. Rebuild + re-register `ts3fixes.clouded-rhhh-1205` after each guard batch; arm the queue only when `rhhh` prints readers ok.

Ask Rodney: OK that household lots page in on map-view open (work map tag) instead of a stand-in tag?

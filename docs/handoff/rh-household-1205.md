# Handoff: household job / school lots clouded between commutes (docs/370 §56), 2026-12-05

Branch `gaps/rh-household-1205` (on `gaps/rh-live-1205` 7bde24f6e), worktree `.claude/worktrees/rh-household-1205` (game-copy junction made).

## Done
- Pass 1: rule core `CloudedRhHouseholdCore.cs`, `CloudedRabbitHoleHousehold.cs`, census `tools/selftest/rhhousehold/readers.tsv`
  (90 rows), fail-closed reader table, harness ops `rhhh`, `rhhhreaders`, `commute-base`, `commute`, queue `clouded-rhhh-1205.json`.
- Pass 2 (§56.6): park redesign (owner id masked during EA's fixup), 37 guards, `Career.StartWorking` pay-back.
- Pass 3 (§56.7): work-trip stand-in `RhHhWaitWork` at `Career.CreateWorkInteractionInstance` (HUD, alarm, carpool / bus, rider
  handler all go through it), beepers (LawEnforcement, Medical) push the stand-in, ProSports never parks (`RhHhNoPark`, 3 rows),
  multi-building careers logged (`rhhh no park`). 46 of 73 built; selftest shape ok, 20/20 mutants.
- Still `RhHhTodo` (27), so household lots still stay in (fail closed).

## Next (in order; static facts already read are in §56.7)
1. Interaction-run readers: wait inline with `RhHhWaitBound(c, Actor)` before EA's body: `Teleporter.DoTeleport` (145),
   `RoutineMachine.DoTeleport` (919), `AgeUp.RunNonPersistable` Film (427), `SocialCallback.BeggedForJobBack` (quit career: needs
   a quit-career variant of the wait), `ScheduleCarpoolDebug` (debug Run). Phone `OnCallFinished` (interaction).
2. Hide-the-job wrapper (cm.mJob / mSchool null for the call, `finally` restore): `BeforeExitRabbitHoleAndRouteAway` (548),
   `InRabbitHole` (3290). NOT for `Restaurant.GetCostForSim` / `Opportunity.CheckRequirement` NotWorkplace: answer from the row
   (the parked building is never the restaurant in question; vanilla discount needs only the career level).
3. Synchronous non-interaction P rows: `CheckForHolidayBonus` (alarm; ObjectId for the TNS only: pass the Sim's id or defer the call
   until bound), `LeaveJobNow` x2 (sync from quit / fire / age-up; vanilla clears the owner id and removes coworker links of the
   building's Workers: emulate over the Sims whose same career is bound / parked / held on that owner id, then clear the id;
   School keeps its location after leaving), `TransferBetweenCareerLocations` (null-safe old location: Workers.Remove only),
   `AssignJob` / `AssignSchool` (null == null keeps a stale boss: compare owner ids), opportunities x3 (`GetTargetForEvent`,
   `GetCompletionEventTarget`, `GetSetupObject`: defer the opportunity add until bound, or keep-in while an opportunity targets work).
4. G from record: `IsScenarioForSetObjectWorklotBonus` (lot id = `RhHhLotOf`), graduation names x2 (CatalogName: record or page in
   at the graduation alarm), `FindClosestCareerLocation` (inherits rh-live's `Locations` page-in; decide G by that policy).
5. Map tags (`OfficeLocation`, `Sim.CareerLocation`, `WorkMapTag.Target`, `Opportunity.MapTagTarget`): subscribe
   `CameraController.OnCameraMapViewEnabledCallback` (map open) -> `RhHhDemand` for every parked household job; autonomy
   (`Sim.CareerLocation`, Autonomy.cs:2332) yields, so a page-in there is OK.
6. Performance compensation (§56.7): credit r·N/60 after the first at-work `UpdatePerformance`; drop the waited trip's
   `mHoursToReachWork` sample.
7. Rebuild + register `ts3fixes.clouded-rhhh-1205` after each batch; arm the queue only when `rhhh` prints readers ok.

Ask Rodney: OK that household lots page in on map-view open (work map tag) instead of a stand-in tag? OK that ProSports keeps the old
hold?

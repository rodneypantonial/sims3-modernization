# Handoff: household job / school lots clouded between commutes (docs/370 §56), 2026-12-05

Branch `gaps/rh-household-1205` (on `gaps/rh-live-1205` 7bde24f6e), worktree `.claude/worktrees/rh-household-1205` (game-copy junction made).

## Done
- Pass 1-3 (§56.1-56.7): rule core, census (90 rows), park redesign, work-trip stand-in `RhHhWaitWork`, beepers, ProSports no-park.
- Pass 4 (§56.8): inline waits (`RhHhWaitSim`) for both teleporters, Film age-up, phone call-in-sick, debug carpool, beg-for-job (+ its
  test as bound); beeper NRE catch narrowed (`BeepIsOurs`); performance credit (`LostWorkMinutes`, `PerfCredit`); commute record needs no
  subtraction (timer starts after the stand-in [V]); map-view page-in as a fallback only (off when `kCloudedMapTags` exists and is on).
  52 of 73 built; selftest 27/27 mutants. Fingerprint change explained in §56.8 (expected).
- Household lots still stay in (21 `RhHhTodo`, fail closed). Queue `clouded-rhhh-1205` NOT ARMED.

## Next (in order)
1. Car menu `CarOwnable.GoToWorkOrSchoolProxy.Definition.AddInteractions`: check `CanBeUsedBy` first, hide parked school / job (cm fields
   null) for EA's call, then insert stand-in pairs in EA's order (school first at the start index, job last); `RhHhWaitWork.Definition`
   needs a vehicle variant whose Run builds `WorkInRabbitHole.Definition(car)` / `GoToSchoolInRabbitHole.Definition(car)` on the bound
   building. Pie name: vanilla is `RabbitHole.WorkInRabbitHoleName` (needs the building) - decide record name or page in.
2. `LeaveJobNow` (Career / School, §56.8 plan), `TransferBetweenCareerLocations`, `AssignJob` / `AssignSchool`, `CheckForHolidayBonus`.
3. Hide-the-job wrapper: `BeforeExitRabbitHoleAndRouteAway` (548), `InRabbitHole` (3290). Record answers: `Restaurant.GetCostForSim`,
   `Opportunity.CheckRequirement` NotWorkplace (career level / rabbit-hole type from the row).
4. Graduation names x2, `FindClosestCareerLocation`, worklot bonus, opportunities x3. Map-tag / OfficeLocation / CareerLocation rows: after
   design C merges (gaps/maptag-c-1205), map its readers onto these 4 F rows; drop `RhHhOnMapView`.
5. ProSports page-in-on-read study (readers listed §56.7) - not done.
6. After each batch: `node tools/setup/build-fixes.ts --on <rh-live set>,kCloudedRabbitHoleHousehold --tag clouded-rhhh-1205`, copy to
   `game-copy/ts3fixes.package.clouded-rhhh-1205`, commit, `node tools/builds.ts add` (re-register), dry-run the queue; arm only on readers ok.

# Handoff: household job / school lots clouded between commutes (docs/370 §56), 2026-12-05

Branch `gaps/rh-household-1205` (on `gaps/rh-live-1205` 7bde24f6e), worktree `.claude/worktrees/rh-household-1205` (game-copy junction made).

## Done
- Pass 1-3 (§56.1-56.7): rule core, census (90 rows), park redesign, work-trip stand-in `RhHhWaitWork`, beepers, ProSports no-park.
- Pass 4 (§56.8): inline waits (`RhHhWaitSim`) for both teleporters, Film age-up, phone call-in-sick, debug carpool, beg-for-job (+ its
  test as bound); beeper NRE catch narrowed (`BeepIsOurs`); performance credit (`LostWorkMinutes`, `PerfCredit`); commute record needs no
  subtraction (timer starts after the stand-in [V]); map-view page-in as a fallback only (off when `kCloudedMapTags` exists and is on).
  52 of 73 built; selftest 27/27 mutants. Fingerprint change explained in §56.8 (expected).
- Pass 5 (§56.9): lend (`RhHhLend`): known EA readers run with the parked job bound to the paged-in building for the call (LeaveJobNow x2,
  holiday bonus, assign, opportunities x4, worklot, graduation x2, restaurant, OfficeLocation, Sim.CareerLocation); transfer = policy; job
  search via rh-live Locations; map tags via fallback / design C. 70 of 73.
- Household lots still stay in (3 `RhHhTodo`, fail closed). Queue `clouded-rhhh-1205` NOT ARMED.

## Next (in order)
1. Car menu `CarOwnable.GoToWorkOrSchoolProxy.Definition.AddInteractions` (plan as before: `CanBeUsedBy` first, hide parked jobs for
   EA's call, insert stand-in pairs in EA's order; the pie name can now come from a lend around `WorkInRabbitHoleName`).
2. `BeforeExitRabbitHoleAndRouteAway` (548) / `InRabbitHole` (3290): methods of the generic `RabbitHoleInteraction<,>`; find a non-generic
   entry (or check whether the swap can take a closed generic) and lend there.
3. ProSports page-in-on-read study (readers §56.7).
4. After the first armed run: read `rhhh late page-in` / `rhhh read before init` lines; raise `kPageInMarginMinutes` if any wait > 0.
5. Rebuild + register as before (`build-fixes.ts --on <rh-live set>,kCloudedRabbitHoleHousehold --tag clouded-rhhh-1205`, copy to
   `game-copy/ts3fixes.package.clouded-rhhh-1205`, commit, `builds.ts add`); arm only on readers ok.

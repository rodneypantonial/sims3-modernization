# Handoff: household job / school lots clouded between commutes (docs/370 §56), 2026-12-05

Branch `gaps/rh-household-1205` (on `gaps/rh-live-1205` 7bde24f6e), worktree `.claude/worktrees/rh-household-1205` (game-copy junction made).

## Done
- Rule core `CloudedRhHouseholdCore.cs` (MustLoad, InWindow start - 3 h, CompensatedArrivalHour, ReadersOk), game file
  `CloudedRabbitHoleHousehold.cs` (park unbound in the manager, RhHhMust in RhLiveMust, on-demand page-in helper `RhHhDemand`,
  commute log + harness ops `rhhh`, `rhhhreaders`, `commute-base`, `commute`). Switch `kCloudedRabbitHoleHousehold` (off; off = no hooks).
- Census `tools/selftest/rhhousehold/readers.tsv` (90 rows: G 24, P 30, S 5, W 17, F 14), wired as `RhHhReaders()` (generated);
  every non-W row installs through `RhHhTodo` (false) => readers not ok => nothing parks. Household lots stay in today.
- Self-test `tools/selftest/rhhousehold` (16/16 mutants). Build `ts3fixes.clouded-rhhh-1205` staged + registered.
- Queue `clouded-rhhh-1205.json` NOT ARMED (dry-run clean); fails at `rhhh ... readers ok` until the guards exist.

## Next (in order; each guard = replace `RhHhTodo` in its row with a real install, regenerate nothing)
1. F hooks that destroy a parked job: `FixUpCareersAndCareerLocations` (skip parked), `RepairLocation`, `SimDescription.AssignSchool`,
   `CareerLocation.Dispose` (only with re-cloud), `Household.ImportContent`, `Career.OnLoadFixup` fallback. Never use the
   `CareerLoc` setter on a parked career (clears the owner id).
2. Park change from the census: run Occupation/Career fixup at load and skip only the bind (task listener, anniversary alarm,
   carpool, career events), with `CarpoolLotEndLocation` answered from the record (`LotManager.GetLot(lotId)`).
3. P choke point `Career.CreateWorkInteractionInstance` -> `RhHhDemand`, plus the listed bypasses; compensation hook at
   `Career.StartWorking` (`CompensatedArrivalHour`, wait only).
4. G rows from a mark-time record (lot id, position, catalog name, type per rabbit hole): needs a record store on the mark (not built).
5. Decide map tag / `Sim.CareerLocation` / `OfficeLocation`: page in on map view, or a G answer; the autonomy reader is the hard one.
Ask Rodney: OK that household lots page in on map-view open (work map tag) instead of a fake tag?

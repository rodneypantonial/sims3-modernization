# Handoff: bugfix/far-household-1212 (household-effect findings of the far-Sim return table)

Base: dev `merge/integration-1212d` @a51a05941 (the table, `docs/handoff/far-return-table-1212.md` on dev `docs/far-return-table-1212`, was read at
f300e40bf). No game run, no native change. Markers: **[V]** read in our source, **[V-IL]** read in the IL of both EA 1.69
(`game-copy/assemblies-ea169`) and Steam 1.67 (`game-copy/assemblies`); the two listings are byte-equal for every EA member named here.

## Done

### F5 household funds: the stub keeps the reserved car
- EA: `Sim.Dispose` calls `Vehicle.OnReservingSimDisposed` for the reserved vehicle. `CarOwnable.OnReservingSimDisposed`: a Sim that is not
  selectable and has no home loses the car (fade or destroy); else `TryParkCarInSpace(sim.LotHome, car)` and, when that fails,
  `SellBase`, which calls `ModifyFamilyFunds` on the household of `Sim.ActiveActor` [V-IL].
- Fix: `UdFade` takes the reservation off a Sim that has a home before the reset and fade (`UdCarOff`, rule `UnloadDesimCore.CarOff`);
  `PosHook` hands it to the next Sim of the description (`UdCarBack`, rule `FarSimT4Core.CarBack`), never to the Sim that still fades.
  A Sim with no home is left to EA (car destroyed, nobody paid). A far take that times out puts the car back on the Sim first
  (FarTake.cs, unchanged) and the stub then takes it off again.
- Log `clouded-desim: car-off sim= car=` / `car-back sim=`; the `desimstate` line ends with `cars-off= cars-back=`.
- Limit (same as the far take): a car whose Sim never comes back in this session stays in the world or the family inventory with
  no reservation. A save makes every claim, so the car is back on its Sim in the file.

### F9 household: a switch to the family of a Sim that still fades
- EA: `Household.PrepareToBecomeActiveHousehold` makes only members that are not in the household's actor list; a Sim that still fades
  is in it, so EA makes no new one and the fade alarm then destroys a household Sim [V-IL].
- Fix: `DsHouseholdTick` (DesimSave.cs, called each frame from `UdTick` before the far takes), rule `UnloadDesimCore.HouseholdClaim`.
  A claim whose description is in the active household (or whose Sim is selected): the fading Sim is destroyed as before a save, and
  once EA's Dispose has run the member is made at the home's entry point and reset, in live state only, one a second. No active
  household (unknown scope): nothing destroyed, nothing made. Away, dead, deleted, no home: left to EA. NPC claims are not touched.
- FarTake.cs: a take whose Sim is destroyed and not yet disposed waits one more frame (else the car went back onto the dying Sim).
- Log `desimsave: switched-to sim= fade ended` / `made at home` / `make FAILED, again in 1 s` (60 lines at most). No counter.
- Selftest `unloaddesim`: 10 rule cases, 7 mutants, 6 shape pins. Not covered by a game run (F10: no repro).

## Left
- F7 (FarSimSearch.cs:118: claims source for the opportunity search), F4 (FarSimT4.cs:47, :238: approach wakes 1 per second).

## Checks
- `node tools/selftest/unloaddesim/run.ts`, `farsim*`, `householdexempt`, `desimsave`; ts3fixes build for Steam and EA with an absolute
  `TS3_REF_DIR` under `game-copy` and a separate `TS3_BUILD_DIR` each.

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

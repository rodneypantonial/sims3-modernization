# SafeSpot save failure: handoff 3 (2026-12-28, built and compiled, not run in game)

## Cause
- [verified, `waiting-hook-locals.ts --discover` on the branch copy-first-save-1227 build] `SemRoutable` (`SemLot`, `SemEntry`) and
  `RoutableCheck` (`SpotVerdicts`) held own classes on a frame that can sleep.
- [verified in IL, EA 1.69] EA `Sim.IsPointInLotSafelyRoutable` holds a `RadialRangeDestination` (no `[Persistable]`) across the plan.
- [inferred] which value the save writer refuses first; that it refuses the destination type.

## Done
- `EaCheck` (SpotEdgeMemo.cs), written from the behaviour, not copied. [verified against EA 1.69 IL and SimIFace enum values]
  same order and answers for: null lot or corners, Zero / OutOfWorld, other lot, sea / pond / pool, world lot (true), corner
  then edge middle, radius 1 (houseboat 2), water planning = IsHuman, Succeeded = true. No `why` output, no basement case.
  A null routing component throws, as EA's does. Steam 1.67 IL not compared separately.
- Another mod's hook on the check (`!L3Ok && !OwnSwap` at install): its code is called, memo off, one log line.
  A save during a sleep in it can still fail. A mod that hooks after us is unaffected by this.
- Compiles for EA 1.69 and Steam 1.67 (refs-resolve-check 0 problems on both, before the last `SemMemoLine` edit;
  EA 1.69 rebuilt after it, Steam 1.67 NOT rebuilt).
- `waiting-hook-locals.ts`: `Route::PlanFromPoint` callers are seeds; `RadialRangeDestination` is refused. Planted cases added.
  run.ts passes. `SemRoutable`, `RoutableCheck`, `SemPlan`, `EaCheck` are ok and off known-offenders.txt.

## Open
1. `BEp4DsHook::RouteHook` holds a `RadialRangeDestination` local: the new rule found it. Older than this branch, not fixed;
   added to known-offenders.txt. Needs the same frame split as SemRoute if it can sleep.
2. `routableasync` callers of EA's check (unseen NPCs): not examined. [inferred] callers go through `RoutableHook` and reach
   `EaCheck`, since the hook replaces the method itself; which callers or worker paths bypass it is unchecked.
3. Mutants: none run. Wanted: a `RadialRangeDestination` local back in `SemPlan` must fail run.ts; drop the PlanFromPoint seed
   and the planted BadDestination must fail.
4. builds.json, ledger (`scope`), PLAN.md, docs/1016 §19 (pre-mortem, static review), EA queue (save during a SafeSpot wait,
   savefail_ours 0, reload; hitch of the check), selftest-all, gate-check, push.

# SafeSpot save failure: handoff 2 (2026-12-28, fix half built)

## Refused values (static)
- [verified by `waiting-hook-locals.ts --discover` on the build of branch copy-first-save-1227] `Fixes.SemRoutable` locals
  `SemLot` / `SemEntry` and `RoutableCacheHook.RoutableCheck` local `SpotVerdicts` (own classes). Both were in
  `tools/selftest/waitinglocals/known-offenders.txt`.
- [verified in IL, EA 1.69 = Steam 1.67 body] EA `Sim.IsPointInLotSafelyRoutable` holds a `RadialRangeDestination` local across
  `Route.PlanFromPoint`. That type has no `[Persistable]` and no interface; `PersistedClass.Init` asks with inherit = false.
  `Route` is persistable. `SemPlan` had the same local.
- [inferred] which of these the writer hit first in the log; that the writer refuses the destination type (rule read, not run).
- [verified from defaults] `routableasync` is on, so EA's own callers of the check (unseen NPCs) could sleep there too, not only SafeSpot.

## Design (instead of pending mark + rerun)
No rerun. `EaCheck` (SpotEdgeMemo.cs) is a copy of EA's check and replaces every `RoutableOrig` call; `SemRoute` builds the
destinations in a frame that is gone before the plan; SemRoutable / RoutableCheck keep only `SaveHold` numbers. The sleep stays,
EA's body is never on the stack, so there is no pending mark, stale plan or repeat limit. EA's check is one plan, so the copy is small.
Side effect to note in the doc: a mod that hooked `IsPointInLotSafelyRoutable` before us is now bypassed.

## Done
Code in SpotEdgeMemo.cs and FewerPlans.cs. NOT compiled, NOT tested.

## Next
1. Compile (find the managed build script: see builds.json rows / AGENTS.md), EA and Steam packages.
2. `tools/waiting-hook-locals.ts`: discoverSet must also treat a call of `Sims3.SimIFace.Route::PlanFromPoint` like a `*Orig` call
   (SemRoutable no longer calls a `*Orig`, so it drops out of the check), and badType must refuse `RadialRangeDestination`.
   Self-check case for each. Remove the two lines from known-offenders.txt. Old build must FAIL, new must pass.
3. Offline test of the SemLearn / SemSeed helpers if they have a harness (grep selftest for SemNext / SemSeed); mutants.
4. builds.json rows, ledger row with `scope`, PLAN.md, docs/1016 §19 (pre-mortem, static review: compare EaCheck line by line with EA's IL;
   corner / midpoint order; `lot.IsWorldLot` returns true after the guards; callers above EA-initiated checks were not read).
5. EA queue: save during a SafeSpot wait (spotwaithold on bugfix/safespot-savefail-1226), want savefail_ours 0, reload;
   hitch of the check against today's build. Dry-run, test-audit.

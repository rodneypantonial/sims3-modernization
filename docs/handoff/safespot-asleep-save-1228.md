# SafeSpot save failure: handoff (2026-12-28)

Base fcc0bc3a8. Stopped on the context limit. No code change, no build, no queue, no game run.

## Evidence
Log: save-matrix-separate-save-1227-ea-2026-12-28-bp-savematrix-sepsave-1227-0200-matrix-ts3native.log
(in C:\ts3wt\copy-first-save-1227\probe-out\queue).
- 4917: `savefail: task=526e002ba3624000 scope=household sim=Aimee Lefebvre ours=yes why=method ... SafeSpot>SafeSpotBody>SafeSpotLoop>+11`
- 4944: `ufplan: kind 2 18562 ms why -1 src spot:visit@Champs Les Sims Nectary Aimee Lefebvre`

## Cause
- [inferred, strong] The Sim slept in the spotasync route job (docs/616) through the 14.75 s save.
  Path: SafeSpotLoop > SpotVerdictH > SpvRun > Sim.IsPointInLotSafelyRoutable (EA, hooked) > PlanFromPointHook >
  UfPlan > PlanFromPointAsync > AsyncWait > Simulator.Sleep. EA never sleeps inside that check.
- [verified] `why=method` only means a frame is a method of ours. It is not the writer's reason (docs/1016, 1041).
- [not known] Which value the writer refuses. SafeSpot, SafeSpotBody, SafeSpotLoop and SpvRun locals look saveable
  [inferred from source]. SpotCtx, UfLast, UfSplit, UrLearn, RouteSrcCall are structs (waiting-hook-locals.ts lets
  structs with saveable fields pass). EA's frames between SpvRun and PlanFromPointHook were not read.
- [verified] spotasync returns true in v0.3.7 (Fixes.cs:2859 at the tag): released, on by default.

## Player impact [docs/1016, managed code; not tested on this save]
The save is written (result 0) but holds a failed entry for this task. At each load of it that Sim is reset once:
running and queued actions lost. Load of this save not tested.

## Household scope
`scope=household` is computed at save time; this is a travel save with no active household, so unknown counts as
household [inferred]. TownieUnseen rejects IsPlayerSim at shortcut time [verified], so no second bug is shown.

## Next
1. Name the refused value: run the sepsave save with the logging of bugfix/savefail-log-rerun-1227
   (`savefail: why ... msg=`), or build and run `node tools/waiting-hook-locals.ts <Ts3Fixes.dll> --discover`
   and read the chain above.
2. Root fix candidate, whatever the value: do not sleep in SpvRun's check (SpvAsyncWould false: the spot check
   takes no verdict or plans sync). Cheapest form: `spotasync` default off (costs the ~300 ms hitch of docs/616),
   which conflicts with "features stay ON", so ask first. Alternative that keeps it: run the job from a wait in
   SafeSpotLoop with no EA frame on the stack, then take the cached verdict.
3. Then: offline test and mutant, EA and Steam builds, builds.json, ledger row with `scope`, docs/1016 section,
   EA queue saving during a held SafeSpot wait (spotwaithold on bugfix/safespot-savefail-1226) and reloading.

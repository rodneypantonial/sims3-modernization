# bodiless-sim-keep-1224: a Sim without a body across save and travel; far school bus riders

Status 2026-12-24: **investigation only. No code changed, nothing compiled, no selftest, no queue.** Stopped at the context limit.
Branch `bugfix/bodiless-sim-keep-1224` from `merge/follow-up-fold-1224` @4213112333. Not pushed.

## Task decisions (Rodney)
1. Refusals for an NPC without a Sim stay separate from the safety copy's "refuse once, then warn": never save when that loses a Sim.
2. FsbEmpty may take a household Sim off the bus (the bus is being removed). Document at the code and in docs/1024.
3. 12-22 rule still stands. Order: rebuild (EA or sidecar) first. If that fails:
   - non-household Sim that is a removed, unreadable one: clear it from the save with the existing `clearnpc` code
     (`ClearNpc.cs`, `ClearNpcCore.cs`), with a log line naming the Sim. No second clearing path.
   - a Sim that is only paged out or not loaded yet is not unreadable: never clear it; recover or refuse.
   - household or unknown scope: repair, reset, then refuse.
   - Test both sides: unreadable NPC cleared, paged-out NPC kept.
4. New behaviour behind switches, ON by default.

## Does EA rebuild a bodiless resident in a vacation, university or future world?
Answer so far: **unclear, no generic rebuild found**, so build the sidecar. Same answer for all three world types; no
world-type branch was found that would differ. Static, EA script DLLs, not run.
- [verified, read] `GameStates.PostTravelingFixUp` (Sims3GameplaySystems): instantiates only new children of travelling mothers
  and aged-up active-household Sims.
- [verified, read] `SimDescription.PostLoadFixUp`: the only `Instantiate` seen in the part read is for boarding-school pupils
  when EP4 is not installed.
- [inferred] `RoleManagerTask.FillInWorldRole` (has a world-type test) fills role Sims only; not a resident rebuild. Not read.
- Not read: `Household.PostSimDescriptionLoadFixup`, the rest of `PostLoadFixUp`, `LotManager` load, `ImportTravellingHousehold`
  (`GameStates.cs` ~2059-2350), service and ambient creation in away worlds. The scan only matched methods whose name contains
  Load, Fix, Startup, Start, Arriv, Travel, World or Init and that test `CreatedSim == null`.

## What exists (read in our code)
- Home world load: `UdReinstate` (UnloadDesim.cs ~502) makes every resident with a home lot and no Sim, outside household,
  away, dead and role scope. `UdReinstateArm` (~468) never arms it in vacation, university or future worlds (`ArmOn`).
- Travel, move and hold saves: three more build rounds (`UD.SaveRounds`, DesimSave.cs ~598-618), then written with the Sim lost
  because EA ignores a refusal there. That is the open loss.
- `FarSidecar.cs` / `FarSidecarCore.cs`: per-save sidecar through ts3native (`far: open/put/commit`, `[Far] Sidecar` default 0).
  It is tied to the far-object switches; a lost-Sim list must not depend on them.
- FarSchoolBus.cs `FsbEmpty` already takes every passenger (household included) off with EA's `Car.GetOut`, and `FsbDropObjects`
  destroys nothing while a rider is left or unreadable; `FsbSaveFlush` keeps such a bus in the save. No ride carries children.

## To build
1. Lost-Sim sidecar list: ids (with name and home lot) still lost after the save rounds; one file per save key, written after a
   save that returned true, CRC like the far sidecar. On every world load (all world types) rebuild exactly those ids with
   `UdRsInstantiate`, keep the entry until the Sim has a body. Do not rebuild other bodiless Sims in away worlds (EA may have
   left them so). Missing or damaged list at a point that needs it: refuse, with the Sim's name (a travel save cannot be refused
   by EA: find where to stop the trip, `CloudedTravelHold.cs` gates). Check: report a listed Sim still missing after arrival and
   return.
2. FsbEmpty: fallback when `GetOut` leaves the rider aboard: routable spot (`World.FindGoodLocation` or `FrbAt`), cancel the
   ride interaction, pop the posture, check school state. Bound the retry (today once a second for ever): after N tries stop
   asking, keep the bus, log once. Household comment at the code, row in docs/1024.
3. Selftests: rebuild fails, list missing or damaged, no routable place, household aboard, two passengers, save during emptying.
4. Queues, not armed: Sim count before and after for save/reload, travel out and back, bus case.
5. Reserve counters and switch slots first (`tools/registry.ts`, `ts3-agent-merge`).
6. PLAN.md, docs/index.md, ledger.

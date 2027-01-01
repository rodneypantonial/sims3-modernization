# Handoff: far visit for an NPC that starts seen or near (2027-01-01 lane, design check only)

Rule (Rodney 12-28): only household Sims may keep a far, unseen lot loaded. Question: why does an NPC walking to a clouded
far lot still load it. State: design check done, no code, no queue, nothing built or run.

## Cause [verified by read at 01f997d385]
The far arm (`unloaddesimfar`) takes only an NPC unseen at trip start (`TgTripStart`, CloudedTeleportGate.cs; `VgDecide`
FarLanding in CloudedVenueGate.cs). An unseen NPC near a viewer is declined (`TgHoldStays` tests the NPC's position, not
the lot's). Every other NPC pages the lot in at queue (`VnQueue.InsertHook`, `VnDestOf`) and at run (`VgRun`, `VnDestOf`).

## Design verdict: holds, with one unproven point
- Skip the page-in for an eligible NPC heading to a clouded lot; it walks; `CaArrive` (CloudedArrive.cs) decides on
  arrival: unseen = far take (`CaStep`), seen or declined = page-in (the player never sees an empty lot). No visit record
  is needed, the Sim is already on the lot at the take [inferred: the `CaStep` take leaves the take's lot set, unlike
  `TgFarTake`; check that `UhTick` treats that as intended].
- Routing onto a clouded lot: [inferred] plans succeed (`TgRouteStart` runs after a successful plan; no native crossing
  gate or route-around veto found in `native/`). docs/12387 section 6 question 5 is still open. Footprints, portals and
  stairs are absent while the lot is out. The repro must prove it.
- Route fails: `CaArrive` never fires, the lot stays clouded, EA handles the failed interaction [inferred].
- Camera follows: the camera ring (`HpMust` kCameraNear) pages the lot in [inferred].
- Save halfway: plain EA Sim and queue, no mod data. On load the same tests apply again [inferred].
- Risk: the `CaArrive` page-in is synchronous and whole (`CbFirst`), possibly over 200 ms on a big lot. Same call as
  today's `VnDest` at queue, but measure it in the repro.
- Unchanged: household, selected and unknown scope; running situations (`DhKeeps`); service and role Sims; animals
  (`TakeRule`).

## Build plan
Switch `farvisitheading` (`kFarVisitHeading`, Instantiator.cs, ON by the clouding rule; case in Fixes.cs `ShortcutOn`;
name list in ts3agent PatchHandlers.cs if needed).

Predicate `TgHeading(a, lot, target)`: switch, `UhOn()`, `TpGateCore.FarScope(true, UdPlayer(a), a.LotCurrent == lot)`,
`TgState(lot) == kClouded`, target is the Lot itself (never an object on it), `!DhKeeps(a)`, and
`UnloadDesimCore.TakeRule(...) == kTakeOk` with the arguments of `TgFarRule` but seen and near forced false. Put the pure
part in CloudedTeleportGateCore.cs with cases in tools/selftest/tpgate.

Call sites that must skip the page-in:
1. `VnQueue.InsertHook` (CloudedVenues.cs): beside `TgFarCandidate`.
2. `VgRun` (CloudedVenueGate.cs, the live run hook) before `VnDestOf`; also `VnRunGate` (fallback) and `VnInst.RunHook`
   (check whether `ApplyVnInst` still installs it).
3. Born scan `ClearArea` (UnloadDesim.cs): beside `TgTripQueued`, which needs the NPC unseen.
4. Route: nothing to skip (`SpiRouteHook` is household only; `TgRouteStart` returns false when seen).
Grep `VnDest(` and `CbFirst(` for any other NPC path before calling it done.

## Counters (no numbers assigned; 3 wanted)
Plain static ints plus a log line until numbers exist: FV-SKIP (page-in skipped), FV-TAKEN (far-taken on arrival),
FV-SEEN (loaded on arrival because seen). Tell skipped-then-taken apart with a small set of Sim ids read in `CaArrive`
and `CaStep`.

## Far arm proof: none found
No game PASS for the existing far arm. `bp-tpgate-far` FAIL (clouded-tpgate-1207 on 12-07, rerun1 12-08);
docs/handoff/far-sim-on-1212d.md says no far-Sim path ever passed; the later reruns
(`clouded-far-gate-1208z-rerun2-1212`, `-rerun3-1213`) are marked not run and sit in tools/harness/queues/archive/.
Not checked: results on other machines or unmerged branches.

## Queues to write (none written)
1. Far arm proof, EA 1.69: repro `clouded-tpgate-far-bp` plus job `bp-fargate-open-tpgate`, re-based on the current
   build set.
2. New repro: a visit order to a clouded lot for an NPC that is seen at the start. Arm A: camera moved away; expect the
   skip line, the walk, the far take on arrival, lot still clouded. Arm B: camera on the lot; expect loaded-because-seen
   and no route failure.

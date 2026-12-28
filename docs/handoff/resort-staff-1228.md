# resort-staff-1228: hired resort staff lost when the lot clouds

Status 2026-12-28, second session: fix, selftest and wiring built (see "Built"). Proof job (repro + queue) NOT written. No game run.
Branch `bugfix/resort-staff-1228` from 26a98e8d4. Applies to every resort, household-owned included.

## Fault (static reading, not seen in game)
`ResortWorker.mWorkerInfo` (key = object id, saved with the game) holds the hired Sim and the uniform of each staffed object.
Both ways in end in the private `ResortWorker.UnregisterObject(ObjectGuid)`, which runs `EndService` and removes the record:
- cloud-out: `RcSliceTick` `g.Destroy()` -> `ResortStaffedObjectComponent.Dispose` -> public `UnregisterObject(GameObject)` -> private one.
- lot left out: `FindAssignmentForObject` calls the private one directly when `GameObject.GetObject` answers null.

At page-in `RegisterObject` adds an empty record only if the key is missing. `EndService` clears only `Situation`,
`CurrentSimDescriptionID` and `CurrentShift`; hired Sim and uniform fields stay [verified in IL]. So a kept record needs no refill.

## Gate 1: is the active player's own resort hit? No [verified by reading, except as marked]
- `RcFacts` (CloudedRecloud.cs:489, :510) -> `CldFacts` -> `HouseholdProperty = HhDeedHolds(active household, lot)` (CloudedCensus.cs:399).
- `HhDeedHolds` (HouseholdDeeds.cs) walks all of `RealEstateManager.AllProperties`, no filter on type, so venues count; no household or a throw = yes.
- `RecloudDecide` (CloudedCore.cs:610) refuses on it. The world-load mark keeps it too: `RzResortFact` (CloudedResort.cs) uses `FindVenueProperty`.
- Not read: the bodies of `CloudedCore.DeedLot` / `DeedHolds`. No game run.
- Hit: a resort of another played family, and one that is out at the moment the player buys it or switches to its owner.

## Gate 2: does a staffed object keep its object id? Yes by the docs, not proven for staffed objects
- World-file page-in: the stream create restores the stored id [verified, docs/370 sec. 65.1].
- Page-out then page-in: same stream path, marked [inferred] in docs/370 sec. 65.2; the harness comment in CloudedRecloudTrigger.cs (`RtCounts`) says ids are kept.
- Exception: an id collision. `CiResPageIn` (CloudedIdentity.cs) gets old -> new pairs; the staff record must move with those pairs.
- Staffed owners: `BarAdvanced.ResortStartup`, `ResortFoodStand.OnStartup`, `ResortFrontDesk.OnStartup` (Objects dll).

## Proposed fix (design, not built)
1. New file `CloudedResortStaff.cs` plus a pure core. Patch the private overload with the `Type[]` form of `Patch` (example: DoorGen.cs:90), because a public overload with the same name exists.
2. Keep the record (run `EndService` only) when the call comes from our own drop, or when the object is not found and its id belongs to a lot that is out. Else EA's body.
3. Trap: a sale on a loaded lot also passes through `Dispose`; whether `GetObject` already answers null there was not read. A rule of "object not found and some lot is out" could therefore keep a sold object's record. Tell the two routes apart, for example by also hooking the public overload, which only `Dispose` calls.
4. Lot of an id: `RcLot.Dropped` for paged-out lots, `sCiMark[lot]` for lots left out at world load (both hold object ids). This may close the notes' open point that route 2 cannot name the lot. Not checked: how `sCiMark` is filled, what it holds after a save made while lots are out, and what it holds with the identity switch off.
5. After a successful page-in only: move records by the collision pairs first, then run EA's body for ids of that lot that did not come back. After a failed page-in keep everything. `RzCatchUp` is called from `CbVenueReplay`; check that both page-in paths reach it before using that spot.
6. Saved stack: `EndService` calls `ServiceSituation.SetToLeave`, not read; if it can yield, our hook frame could be in a save. Settle this before building.

## Built
- Gate: can `SetToLeave` sleep? Treat as yes. `ResortWorkerSituation.SetToLeave` -> `SetState(LeaveLot)` -> queues an interaction; no sleep in these bodies, but the queue insert sends an event whose listeners can reach `Simulator.Sleep` [verified as a static call path by name in the 1.69 IL; inferred that it ever happens live].
  So `RsfEndShift` does EA's `EndService` itself, with `SetToLeave` in EA's `OneShotFunctionTask` (delegate on EA's object, none of our methods on that stack). A sale also takes this way: the Sim leaves one task step later than in EA.
- `ResortStaffCore.cs` (pure), `CloudedResortStaff.cs` (hooks). Replaces design points 2 to 5:
  - Object overload (only `Dispose` calls it): keep only while our drop of that lot runs and the id is in its list. A sale deletes, whatever lot is out.
  - Id overload (staffing pass): object not found and any lot out = keep. The lot need not be named, so the content of `sCiMark` does not decide this.
  - Page-in: `RsfMove` with the collision pairs, then `RsfPageIn` removes records of that lot's ids whose object is missing. Called from `CiPageIn`, `CiLotIn` (only when `LotIn(rc)`) and `CiUrnsBack`. A failed page-in keeps everything.
  - An orphan of a lot without a mark list stays until no lot is out, then EA's next pass deletes it.
- EA detail: `FindAssignment` enumerates the records while the id overload removes one, so a removal there breaks off that pass (static reading). `RsfPageIn` removes outside the pass.
- Switch `cloudedresortstaff` (`kCloudedResortStaff`), default on: it is a Clouding fix; off = EA's delete, the control arm. Session harness op `resort-staff` (next to `resort-own`) lists every record.
- Selftest `node tools/selftest/resortstaff/run.ts --mutate`: 19 of 19 mutants killed.
- Compile script, both versions: `_selftest-logs/resort-staff-1228-build.sh` in the worktree root folder. Result: 1.67 and 1.69 both without compiler errors after the last code change.

## Static review and pre-mortem
- Not checked: whether EA's pool clean-up (`CheckIfSimsShouldBeRemovedFromPool`, called by `ValidateWorkersInternal`) drops a hired Sim while the lot is out; then EA itself picks another Sim although the record is kept.
- A save made while a slice is half done: the save flushes the slice first (existing rule), not re-read here.
- A `CbFinish` that ends in "judge-late" reaches `CiPageIn` or `CiLotIn` later; until then the lot counts as out and records stay.
- The delete of a lot's record depends on `GameObject.GetObject` right after the page-in; an object that comes in later than the check would lose its record.

## Left
- Step 4: agent step, repro and queue. Proof job: Island Paradise. Buy a resort, hire a named Sim who is not first in the list on desk, bar and food stand, set a uniform, make another family active, page out, assert the records (op `resort-staff`), run `FindAssignment` while out, page in, assert; then page out, save, load, `FindAssignment`, page in, assert. Control: `cloudedresortstaff` off must FAIL. Negative: sell a staffed object on a loaded lot, its record must go.
  New for it: an op that hires a given Sim and sets a uniform, one that runs `FindAssignment`, one that sells the object. `fix-repro-check.ts` has a placeholder line for the switch: replace it.
- PLAN.md, fix ledger, docs/51, docs/index.md and registry: not updated. No selftest-all, gate, build registration or push (lane rules).

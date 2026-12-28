# resort-staff-1228: hired resort staff lost when the lot clouds

Status 2026-12-28: step 1 (reads) done, steps 2 to 4 not started. No code changed. Nothing compiled, tested or run.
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

## Left
- Step 2 fix; step 3 selftest with a mutation per case (drop, not found while out, id moved, sale, object missing after page-in, failed page-in), compile for 1.67 and 1.69; step 4 repro and queue with a fix-off control that must fail, not run.
- Proof job: Island Paradise. Buy a resort, hire a named Sim who is not first in the list on desk, bar and food stand, set a uniform, make another family active, page out, assert the records, run `FindAssignment` while out, page in, assert; then page out, save, load, `FindAssignment`, page in, assert. Negative: sell a staffed object on a loaded lot, its record must go.
- PLAN.md, fix ledger, docs/51 and registry: not updated.

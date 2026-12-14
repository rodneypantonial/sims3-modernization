# Dalexlol's clouding PRs, 2026-12-14

Branch `bugfix/household-objects-1214`, from `bugfix/lot-race-1214` (1295f52e4). State: WIP. Nothing compiled, no selftest, no mutants, no game run (a timing run was on).

## #1098, objects owned by the household: the gap is real [code read]

- `RcObjectsRefusal` has no owner check and `CldHeld` looks only at vehicles, also in `feature/chain-lots-1214` (a5cb08a00).
- EA sets the owner lot to the Sim's home when an object enters the inventory (`Inventory.SetLotOwner`). Moving it to another lot keeps that owner (`UpdateOwnerLot` acts only on an empty one). So a guitar put down on a park is recognisable.
- At the take-out the object is written to the lot's page and destroyed, and made again at the page-in with its id. By reading it comes back; that has not been run. It is lost if the page-in fails.
- The automatic take-out is on in `preview/far-sim-fs16`, `preview/clouding-1212e` and `preview/clouding-1214`. In v0.3.4 the take-out is off.

Their commit is 5ccf2913b (author kept). Conflicts were only in the switch list and repros.json. Their evidence: one PASS of `sv-cloudedownedhold`, which changes the owner field and asks the pick; no real take-out.

### Ours on top

- One rule, `CloudedCore.OwnedHold`: also holds for no owner lot, an owner lot that is an empty home, and a lot the household bought.
- `GraveHold`: the household's graves (`Urnstone.mOriginalHouseholdId`).
- Switch and active household read once per lot, not per object. The owner test is the last one per object in `RcObjectsRefusal`.
- It is asked in `CldHeld` (pre-check and take-out) and in `RcObjectsRefusal`, so more than once per take-out. For an object on its own lot it costs a type test and a field read. Not measured.
- No owner lot holds only in `RcObjectsRefusal`, not in `CldHeld`: at the load mark objects may not have started, and then every lot would stay in.
- 11 checks, 8 mutants, wiring lines in `householdexempt`, repro `cloudedownedhold-guitar`, queue `coh-1214a` (still has their build paths: repin).

### Not covered

- Made or bought on the park itself, or put down by a Sim without a home: the owner lot is the park.
- The household moved and another family lives in the old home: the object counts as that family's.
- Household things inside a container of the park: they stay live and are put back, no owner check.

### To do

1. Compile through capped.ps1 once GATE-DONE is in sm-tm2.log. Then `cloudedcensus`, `householdexempt`, `recloud`, `recloudtrigger`, selftest-all.
2. Check the id format of the `recloud:<id>` op, and the refusal text the repro expects (`held`).
3. Run `cloudedownedhold-guitar`.
4. Test the merge into `feature/chain-lots-1214`. Its changes in the two files are in other hunks.

## #1094, #1095, #1096, #1097: not reviewed

Only title, commits and file list were read. No verdict and no help text for the two failing ones yet. Heads fetched as `refs/pr/<n>`. #1097 is stacked on #1096.

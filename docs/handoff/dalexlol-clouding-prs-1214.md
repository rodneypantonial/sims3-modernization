# Dalexlol's clouding PRs, 2026-12-14

Branch `bugfix/household-objects-1214`, from `bugfix/lot-race-1214` (1295f52e4). State: WIP. Nothing compiled, no selftest, no mutants, no game run.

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

### Part 2: things EA's owner lot does not show (994da1a27) [code read, NOT compiled, NOT tested]

What EA records: no general maker or buyer. Some classes keep one (inventions, paintings, nectar, trait chips). `Inventory.SetLotOwner` copies the container's owner, so a household thing put in a park's fridge becomes the park's.

`CloudedHouseholdMade.cs` remembers object ids in memory:

- (b), (c): everything that leaves the inventory of a household Sim or a shared household inventory (`ModGuard.cs` RemHook, needs `kCloudedModGuardG1`, default on).
- (a): everything on a foreign lot when a household Sim leaves it that was not there when the first one came. Spawner finds are left out. What NPCs left there during the visit counts as household.
- After a save that returned true the ids standing on foreign lots go to the played sidecar (`played.cpp`: `# own`, `# ownat <sim clock>`), never into the save.
- A load whose sidecar clock differs has no whole record: a thing a Sim can carry, owned by its lot, not a spawner's and not in a bookshelf, holds the lot. No count of lots yet: needs a run or old census logs. If it holds nearly every community lot, narrow it further.

Cost: `OhRefusal` runs last in the pre-decide, before the freeze resets anything, and again in the step that writes, where it asks only objects that are new, or all of them if a household Sim put something down since (`sHmGen`). There is no yield between that second call and the write. `RcObjectsRefusal`, the take-out's `CldHeld` and the trigger's pre-check no longer ask. Keep ops (rabbit hole, houseboat) are asked only at the write, so after the reset step.

### Open doubts

- Does the sim clock at load equal the one at the save? If not, every load counts as "no whole record" (safe, holds more). Read `ownedhold: record whole=`.
- Are the household Sims there when `HmLoad` runs (`visited=` in the same line)? If not, the first lot they leave gets all its carriable things recorded.
- `Sim.OnLotChangedEvent` is a static EA event. The IL shows no persist attribute on its field, but check that a save does not hold our handler.
- EA keeps object ids over a save by reading (docs/370 D1). Ids of objects made by script at load differ.
- Not covered: the household moved and another family lives in the old home.

### To do

1. GATE-DONE was not in sm-tm2.log (it ends with ST-DONE): nothing was compiled. Then EA 1.69 and Steam 1.67, managed and native, through capped.ps1.
2. `householdexempt`: the wiring lines for the owner test are updated, not run. Add cases and mutants for `MadeHere` and `UnknownOrigin` to `cloudedcensus`, and wiring mutants for the two `OhRefusal` calls, `HmTaken`, `HmSave` and the trigger's `CldHeld(lot, hh, false)` (its mutant in `recloudtrigger/run.ts` line 238 and the one in `frozenpageout/run.ts` line 553 still hold the old text).
3. Run cloudedcensus, householdexempt, recloud, recloudtrigger, frozenpageout with mutants, the native selftest, then selftest-all.
4. Extend `cloudedownedhold-guitar` with (a) to (c) and a save and reload on a copy that counts each object once. Not started. Repin `coh-1214a`.
5. Add part 2 to docs/2016 and its index line.

### Test merge with feature/chain-lots-1214 (git merge-tree)

No text conflicts (994da1a27). The first owner answer (pre-decide) comes before `ChBeginOut(lot)`, so a held lot reserves nothing. The second one, in the step that writes, comes after it: check that the chain gives the reservation back when that one refuses. The merged code was not compiled.

## #1094, #1095, #1096, #1097: not reviewed

Only title, commits and file list were read. No verdict and no help text for the two failing ones yet. Heads fetched as `refs/pr/<n>`. #1097 is stacked on #1096.

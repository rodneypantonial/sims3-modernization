# Lane tasklots-settle-1231: pets and cages brought to rest before a re-cloud page-out

Branch `feature/tasklots-settle-1231` from c7de1e4844. All behind `kCloudedRecloudCagedPets` (off as shipped). Not pushed, no
gate, no game run. Rodney 2026-12-31: no waiting; cancel, reset, page out in the same go.

## Code
`CloudedRecloudPets.cs` (game side), `RecloudPetCore.cs` (decision, test `tools/selftest/petsettle`, 7/7 mutants).
`RcPetSettle` runs before the early task check and again in the OutBegin step. A household, selected or unknown Sim on the
lot, or using the object: nothing is touched.

## Per item (game behaviour unproven until the game test)
1. BirdTree counts as a cage [verified, class derives BirdCage].
2. Flying parrot: EA's `ResetFromFlying`; a set `IsLandingZone` is cleared.
3. Dead pet in a cage without mourn broadcaster: EA's `KillPet` / `Bird.FinalizeDeath(false)` once. [inferred] after a
   page-in EA restores the broadcaster; if not, the message repeats once at the next page-out. A dead pet outside a cage has
   no marker: left as is.
4. Pet with no parent, not in world, not in an inventory: placed with EA's `PlaceAtGoodLocation`. [inferred] that such a pet
   is in the lot's object list at all; EA removes from the inventory and places without a sleep in between.
5. Loose pet: `StopBehaviorSMC`, goes out. [inferred] its Simulate restarts after page-in (same as a save load); no own restart.
6. Tree of Prosperity: `CbTreeRestart` at page-in: when `mTreeFunction` has no script proxy, null it and call `StartTree`
   (itself a no-op while set). [inferred] a live task has a proxy.
- Other Sim using a pet or cage: `InteractionQueue.CancelAllInteractions` (all of that Sim's actions, not only the one on the
  pet). [inferred] the cancel is asynchronous, so the Sim may still be listed in the same step: the lot then stays loaded
  ("(retry)") and goes out at a later scan.

## Not done
- No time budget enforced; the step logs `us=`. Scan-side filters that read "in use" were not traced: a scan may skip such a
  lot before settle runs.
- Per-item commits: one code commit. Game-side reset code has no offline test, only the decision core.
- Checks: EA 1.69 + Steam 1.67 compile rc=0, cagepets, recloudtrigger, petsettle 7/7, recloud units 467/467, tasklots mutants 7/7, wiring 52/52; the other recloud mutants were NOT completed on this code (the full run hit the 290 s limit; a "269 of 269" line from the filtered run is not real, it skips them).
- Left untracked, safe to delete: tools/selftest/recloud/settle-run.tmp.ts.
- Shark, dolphin: other agent. builds.json, docs/index, docs/51, PLAN.md, gate: open.

## Game test steps to add to `recloud-tasklots-1231-ea` (queue not written yet)
- Parrot in flight between two cages, page out: `pet-settle step 1`, after page-in bird in a cage, no landing zone.
- Kill a caged pet (and a caged large bird), page out mid-animation: one death message only, cage dirty.
- Loose pet, page out, page in: pet moves again.
- Non-household Sim watching a cage, page out: Sim cancelled, lot out on this or the next scan.
- Household Sim using a cage: lot stays loaded, action not cancelled.
- Store Tree of Prosperity: page out, page in, `recloud tree-restart` or fruit changes after 25+ sim minutes; never two tasks.
- Every run: `recloud pet-settle lot=` has `us=` under 200000.

# Lane tasklots-settle-1231: pets and cages brought to rest before a re-cloud page-out

Branch `feature/tasklots-settle-1231` from c7de1e4844. All behind `kCloudedRecloudCagedPets` (off as shipped). Pushed to `dev`, no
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
- Per-item commits: one code commit. Game-side reset code has no offline test, only the decision core.
- Checks: EA 1.69 + Steam 1.67 compile rc=0, cagepets, recloudtrigger, petsettle 14/14, recloud units 467/467, tasklots mutants 7/7, wiring 52/52; the other recloud mutants were NOT completed on this code (the full run hit the 290 s limit; a "269 of 269" line from the filtered run is not real, it skips them).
- Second pass `recloud`: units 467/467, random 63/63, mutants 269/269 caught; the full run then failed one wiring check (old pre-check text). Fixed, wiring 52/52 re-run without mutants (scratch `tasklots-settle-wiring.tmp.ts`, untracked).
- Left untracked, safe to delete: tools/selftest/recloud/settle-run.tmp.ts.
- Shark, dolphin: other agent. builds.json, docs/index, docs/51, PLAN.md, gate: open.

## Added 2026-12-31 (second pass)
- "In use" filters: `RcUseHolds` (RcFacts `ObjectsInUse`, `RcObjectsRefusal`) lets a pet or cage used only by other Sims through
  to the settle step. The in-play trigger never read "in use" (`CloudedRecloudTrigger.cs:489`).
- Budget: a stepped job settles before the walk and census, 50 ms per sim step, resumed at the same object; the commit reads
  and settles all of them again in the OutBegin step. One object's reset is not interrupted. An unstepped call runs in one go.
- General "object in use" refusals, a later lane (all in `mods/ts3fixes/src`): `CloudedRecloud.cs` :702 (other objects),
  :971 (stale stamp: a cancelled user changes it, one retry), :1332, :3996 (test spawn pick); `CloudedRecloudUnit.cs:63`;
  `CloudedHouseboats.cs` :77, :324; `CloudedFrozenPageOut.cs:713`; `CloudedGeneric.cs:248`; `CloudedBorn.cs` :1225, :1690, :1772;
  `CloudedRabbitHoleLive.cs:276`; `CloudedWeatherStone.cs:217`.
- [inferred] a cancelled Sim is still listed in the same step, so the first try can end in "(retry)": waiting one step after
  the cancel is not done. Other refusals a Sim at a cage may cause (open interaction, script reference) were not traced.

## Game test steps to add to `recloud-tasklots-1231-ea` (queue not written yet)
- Parrot in flight between two cages, page out: `pet-settle step 1`, after page-in bird in a cage, no landing zone.
- Kill a caged pet (and a caged large bird), page out mid-animation: one death message only, cage dirty.
- Loose pet, page out, page in: pet moves again.
- Non-household Sim watching a cage, page out: Sim cancelled, lot out on this or the next scan.
- Household Sim using a cage: lot stays loaded, action not cancelled.
- Store Tree of Prosperity: page out, page in, `recloud tree-restart` or fruit changes after 25+ sim minutes; never two tasks.
- Every run: `recloud pet-settle lot=` has `us=` under 200000.

## Third pass 2026-12-31: "object in use" after our cancel
- Pet settle: a stepped job waits one sim step after a cancel, then rechecks (`kStepWait`). The commit call cannot wait.
- Freeze reset (`CloudedFrozenPageOut.cs`, FpoResetScan / FpoResetIter): in-play trigger jobs cancel NPC users too (the
  docs/416 sec. 1 give-up is removed); after one step the object is reset, seen or unseen user. Kept: household/selected/unknown;
  tied and situation-named Sims; `RcCancelKept` seen Sim (no return); `ResetExcluded` (CowPlant, BabyDragon, MarineLifeBase,
  MinorPet, threaded); `reset would lose progress` for a Vehicle, Stove, WashingMachine or Dryer a Sim still uses.
- Stale stamp: before the reset the stamp is checked, then taken again without what the reset cancels or resets (`sRcOurs`).
- Not touched: the other sites listed above (unit, houseboats, generic, born, rabbit hole live, weather stone, test pick).
- Checks: petsettle 16/16 mutants; frozenpageout core + wiring ok only with 3 pins removed that also fail on HEAD f2e52c4131
  (RcOutIter plain return, Global hold release before AcCapture, Global hold after AcCapture). NOT run: frozenpageout
  `--mutate`, recloud suite. New refusal lines need the inventory / docs; PLAN, docs, gate open.
- Game test: NPC sitting at an object on a far lot, trigger page-out: `frozen user-cancel`, lot out in the same job, no "walk stale";
  NPC driving on the lot: `reset would lose progress`; household Sim using an object: lot stays, not cancelled.

## Fourth pass 2026-12-31 (WIP, context cap)
- The 3 "removed" pins were only in a scratch copy. Fail since 293ac1f2fb (detach moved to `RcSliceDetach`): pins outdated, updated.
  Real fault behind them (switch `cloudedrecloudgapdetach`, off) [verified by reading]: the Global hold was released at the commit, one
  sim step before `AcCapture`. Fixed: rehold at the commit, release again in the detach. feature/recloud-detach-1231 needs the same.
- a9e93673ac changed freeze-reset behaviour with no switch: now behind `cloudedrecloudcagedpets` (off = as shipped).
- "reset would lose progress" removed. IL EA 1.69 [verified, base classes only; subclass DoReset NOT swept]: `Vehicle.DoReset` =
  lights and effects; `WashingMachine.DoReset` = EA's own `StopWashCycle` (finishes the cycle for the owner); Dryer has no
  `DoReset`; `Stove.DoReset` destroys the food being cooked in its containment slots (an NPC's, not player-owned).
- Old "trigger never cancels an NPC" rule (docs/416 sec. 1, f8346537fe): do not disturb NPCs on an unprompted job. Rodney 12-31
  supersedes it for object users, BUT `RtNpcHold` (pre-check, commit, `RtGameOp` line ~2033) still holds a triggered lot with a Sim
  on it, using it or heading there. So the planned game test "NPC at an object, lot out in same job" cannot pass with the trigger.
  Open, needs a change in `RtNpcHold`.
- Still refusing, NOT re-analysed: CowPlant, BabyDragon, MarineLifeBase, MinorPet, threaded. No class named `CowPlant` or
  `BabyDragon` was found in the EA 1.69 GameplayObjects/Systems IL: the exclusion may match nothing. Check before the game test.
- NOT done: recloud suite, recloudtrigger, householdexempt entries, default-ref edition and both compiles (`build-fixes.ts` reads
  `game-copy/assemblies` or `TS3_REF_DIR`; `assemblies-ea169` also exists), selftest-all, repro, queue, test-audit.
- Later: frozenpageout --mutate 305/305; EA-ref compiles of game-copy/assemblies and assemblies-ea169 rc=0 (which edition assemblies/ is: not confirmed).

## Fifth pass 2026-12-31: RtNpcHold analysis only, no source changed (context cap)
Why the hold exists (docs/416 sec. 1, f8346537fe 2026-12-12): the trigger is unprompted, so it was to de-sim, cancel and fade
nobody. Rodney 12-31 supersedes that for NPCs using objects. Still valid: route / route-crossing hold, household / selected /
unknown scope, and the commit as last check (nothing may walk onto the lot and be taken out with it).

Design (verified by reading, not compiled), all behind `cloudedrecloudcagedpets`:
1. Pre-check (`RtLotRefusal`) and job pre-check (`CloudedRecloud.cs:2033`), NOT the commit (:2121): in the `RtNpcHold` loop, a
   `!x.Hh` Sim with r "on the lot" / "exit slot" / "posture container" / "queued interaction" holds nothing if the lot is a home
   and the Sim is not in labour, tied (`UdTied`), situation-named (`DhKeeps`) or in a protected act (`VcActs` act/with).
   Do not use `RtNcAsk` for this: it needs a standing Sim, so a seated user stays held. `ClearArea` (home) then de-sims by the
   existing path, `FpoResetScan` cancels and resets users (already before the facts, :1980).
2. Scan ready gate (`CloudedRecloudTrigger.cs:354`, `RtOccupied && !VcOnlyLeavers`) also keeps an NPC-occupied home waiting:
   needs the same predicate, else the lot is never asked.
3. `KoHold` (`DesimReturn.cs:237`) keeps a home with a resident on it (`clouddesimkeep`): decide whether it stays.
4. Community lots: an NPC on the lot is refused `kSimsOn` anyway (`DesimClear` is home only). The only existing way out is
   visitor clear (`kCloudedVisitorClear`, default off). So "NPC at an object" passes only on an NPC home, or with visitor clear.
5. Pins that will move: recloudtrigger run.ts shape rows "no Sim on the lot..." and "an occupied lot is not ready";
   householdexempt sites.json needs the new `x.Hh` line.
Open: all code, test, mutant, both compiles, suites, repro, queue, test-audit.

## Sixth pass 2026-12-31: NPC pass built (WIP)
- `RtNpcPasses` / `RtAllPass` (CloudedRecloudTrigger.cs), behind `cloudedrecloudcagedpets`, homes only: pre-check, job pre-check (`sRtPre`), ready scan, `KoHold`. Commit unchanged.
- recloudtrigger `--mutate` 317/317 killed, rc 0 (three stale pins and two anchors from earlier passes updated). sites.json: three lines for this change.
- householdexempt still red on earlier passes' sites (at 8c24f10149: 11 unlisted in CloudedIdentity/Recloud/RecloudPets, 2 pins gone in CloudedIdentity).
- To check: both compiles, recloud suite, HouseholdExempt result.
- Risk: `KoHold` second clause ("a removed resident waits to return") unchanged; after ClearArea de-sims a resident and the job answers "desim in flight", the next pass may refuse there.

## Seventh pass 2026-12-31: compiles, KoHold loop fixed (WIP, context cap)
- Compile of this commit: `TS3_REF_DIR` = main checkout `game-copy/assemblies-ea169` rc 0 and `game-copy/assemblies` rc 0 (taken as Steam 1.67 [inferred]).
- Loop found and fixed, by reading [inferred in game], both only with `cloudedrecloudcagedpets`:
  1. `clouddesimkeep` on (off as shipped): after "desim in flight" `KoHold` held the home for the removed resident, `DrTick` made him again, de-sim again. Now a removed resident neither holds nor pages the home in, except late pregnancy, opportunity, visit.
  2. keep off (shipped), `clouddesimreturn` on: an unseen resident was made again within 1 s, before the next ask (3 scans later). `DrWaitOut`: no make at that home for 2 retry cooldowns.
- Test: two rows in `tools/selftest/unloaddesim/run.ts` (red before, green after; `--mutate` NOT run). recloudtrigger may pin the changed lines: not run.
- householdexempt, `sites.json` NOT changed. 11 unlisted, 2 gone (node sweep over sites.json). Read from the one-line text only:
  - gone CloudedIdentity.cs "Children(o, kids" and "ObjOn(": changed lines, same `player` argument and Refuse (now :670, :797). Update entries.
  - :809 `sCiTargets` line: not judged (multi-line).
  - CloudedRecloud.cs :945, :953, :955, :989 and CloudedRecloudPets.cs :29, :50, :73, :101: every visible line skips or refuses on `UdPlayer`; open each before listing (`RcUseHolds`, `FpoUsers` cancel scope, :953 cut off).
- Left: judge and list those sites, then suites householdexempt, recloudtrigger (`--mutate`), frozenpageout, unloaddesim `--mutate`, full recloud. Not ready to merge.

## Eighth pass 2026-12-31: household sites judged, DrWaitOut ended early where needed
- householdexempt: 11 sites listed in `sites.json`, 2 gone pins updated. All exempt and intact: `UdPlayer` = null, no description,
  any `IsPlayerSim` (household, selected, selectable, unknown) or a throw. No code change needed. 135/135 mutants.
- `DrWaitOut`: ends after 2 retry cooldowns, cleared per world, static (not saved), only `DrTick` reads it (saves make Sims by
  `DsSave`). Found by reading: it also held late pregnancy / opportunity residents and a visit wish, and `VisitWant`'s wake.
  Fixed: `DrOutWaits` (DesimReturn.cs), not `DrHomeBusy`; source-shape rows red before, green after. Not run in game.
- Both editions compile. recloudtrigger `--mutate` 317/0, frozenpageout ok, recloud 269/269.
- recloud wiring failed on the stale guard count (11, now 12: gapdetach `FpoGlobalRehold`). Pin updated, condition checked alone,
  suite not rerun.
- unloaddesim `--mutate` rc 1: mutants "save: written with one Sim-less" and "save: travel refused" find no anchor
  `return left && !travel;`. `DesimSave.cs` / `UnloadDesimCore.cs` unchanged since c7de1e4844, so it predates this lane [inferred
  from that; base not rerun]. Left open.
- Left: fix or retire those two mutants, rerun unloaddesim and recloud, then gate. Not ready to merge.

## Ninth pass 2026-12-31: the two lost unloaddesim mutants repointed (context cap)
- Cause: 3fad433ebb removed `UnloadDesimCore.SaveRefuses` (dead: only tests read it) and its asserts in `UnloadDesimTest.cs`,
  but not the two mutants in `run.ts`. Replaced on purpose, not lost by accident.
- Protection now: `CloudedSaveBarrier.cs` `SbRun*`, from `bool ignored =` to the end of `if (noSim != null)` (about :730-738).
  `run.ts` `barrier()` runs that real block on stubs (6 cases); the old save kept on disk under a new name is `SepSaveTest.cs`.
  "written with one Sim-less" and "travel refused" both killed; `run.ts` rc 0.
- Seen, not changed: a trip with only NPCs without a body is logged, not shown to the player (`DsRefuse` notices: list fault,
  household, gone town), and no copy is made for it.
- `unloaddesim --mutate` (150 mutants, about 30 s each on the loaded PC, about 75 min): NOT completed; 33 killed, 0 survived
  before it was stopped. Needs slices under 30 min each.
- Not run: full recloud suite, both compiles (no `mods/` change since the eighth pass, where both compiled).
- Left: the rest of the mutants, recloud suite, both compiles, then merge. Not ready to merge.

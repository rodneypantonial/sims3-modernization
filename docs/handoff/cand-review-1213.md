# Independent review of merge/cand-1212e-ea-1213 (2026-12-13)

Branch `bugfix/cand-review-1213` off `merge/cand-1212e-ea-1213` @55f895768. Not folded. NOT RUN in the game.
Scope: diff `401ae1a9d..55f895768` in `mods/` and `native/` (42 files). The reviewed worktree was not edited.

## Verdict
No fault found that must stop the merge: nothing that loses save data, treats a household Sim as an NPC, crashes or
waits forever. Two faults fixed here (below), five reported and left open.

## Fixed on this branch (failing offline test first, one commit each, EA 1.69 and Steam 1.67 compile)
1. `a88d4a181` **K4 rest, approach wake of an evicted household** [proven by reading]. `Ft4Frame` (FarSimT4.cs) woke a
   record on approach without asking the home or the bin; G3 dropped such records only before a flush and only with a
   placeholder. Sequence: far or clouding take of an NPC resident, player evicts the household in Edit Town, camera
   comes near the stored spot: a body is made for a household in the game bin. Now `Ft4Frame` runs `Ft4DropHomeLost`
   before the wake loop once a real second, and a take is dropped when its household has no home and is in the bin
   (`EventCrowdCore.Evicted`, after `IsPlayerDesc`). A homeless townie take is not in the bin and stays.
   Test: `node tools/selftest/farsimt4/run.ts` (4 pins), `householdexempt` 520 sites.
2. `d1577464a` **desimrefs gone pass: one alarm walk per Sim** [structure proven by reading, ms not measured].
   `DhReport` read every Global alarm through reflection once per Sim gone in a frame, with both switches off too (the
   DEADREF detection is always on). Now once per pass; read again only after timers were really ended.
   Test: `node tools/selftest/desimrefs/run.ts` (35 of 35).

## Open findings (not fixed; smallest fix named)
- **F-B hitch, desimsitkeep on** [inferred]. `DhKeeps` remembers only "kept". The stub walker (UnloadDesim.cs, `|| UdTied(s) ||
  DhKeeps(s)`) and the ghost step (CloudedIdentityUrn.cs) ask every frame per Sim: a reflection walk of up to 64 running
  situations each time. Fix: remember "not kept" for ~0.5 s, or ask only on the frame the walk would end. Default off.
- **F-C placeholder dropped while the lot stays** [proven by reading, low]. UnloadDesim.cs `return Ft4UnloadLot(lot, ref refs)`
  is commented as last, but CloudedRecloud.cs (after `ClearArea` returns true) can still refuse on "desim in flight",
  `RcRouteClear` or `RcObjectsRefusal`. The record becomes a take while the lot stays loaded, again at each retry. The Sim
  is not lost (wake or save rebuilds it). Fix: call `Ft4UnloadLot` from the re-cloud after its last refusal.
- **F-D household Sim missing in a save made in Edit Town** [inferred, rare, older than this diff]. Player switches in Edit
  Town to a family with a member still fading; `DsHouseholdTick` ends the fade but the make is held outside live state; a
  save made there skips the claim as household scope (`kRsScope`). The file has an active-household member with no Sim, and
  nothing rebuilds it after the load. Fix: `DsBeforeSave` makes household-scope claims that have no Sim.
- **F-E hitch, farsimaway on** [proven by reading, ms not measured]. Liveness.cs `LgHostsBack`: the cap
  `AwayHostMore(sLaHostSpot.Count)` counts only hosts that found a spot. With no hidden spot every away candidate runs
  `LaSpot` (road search) in one EA call. Fix: count tries, not finds. Default off.
- **F-F CheckReady change is wide** [inferred]. `CbStarted` changes when every in-play page-in check may end (2 passes, was
  often the 60-pass cap). The host addresses of docs/370 sec. 231 were read in Steam 1.67 only. Worst case of an early end
  is a census "differs" line or a refused save, not a loss. Needs one EA 1.69 run that reads the `CbStarted` line.

## EA behaviour checked in both editions (own IL reads, System.Reflection.Metadata)
Verified, EA 1.69 and Steam 1.67 identical:
- `Sim.Placeholder` of the exact type is made only through `Placeholder.Dematerialize`, called only by the age-up NPC
  situation; the caregiver placeholder is its own type. So the G1 belt cannot destroy an EA placeholder.
- `Sim.Dispose` (same IL in both): sets `SimDescription.CreatedSim = null` first, never clears `mSimDescription`, tells
  the reserved vehicle and `sAllSituations`. The wait-for-dispose and scope reads of FarTake and DhTick hold.
- `Situation`: `mChild`, `mParent`, `sAllSituations`, exit flag set up the chain, `Exit` clears no Sim field, `PostLoad`
  drops exited ones. DhRoot and DhStored hold.
- Reflection names: `AlarmManager.mTimers` (dictionary of lists), `Timer.CallBack/Handle/ObjectRef`,
  `LoadSaveManager.mObjectGroups`, `Simulator.GetProxy`, `ActiveNodeBase.Owner`, `Bin.Singleton.Households`.
- `BinCommon.CreateActors` instantiates only a description with no `CreatedSim`: a dropped record does not block a later
  move-in of the binned household.
Not checked by me (the authors claim both editions): the object group's `mObjects` field (a miss leaves the roster "no",
so the fix does less, never more), the EvictHousehold / `Bin.StoreHousehold` chain, `PrepareToBecomeActiveHousehold`,
`CarOwnable.OnReservingSimDisposed`, the native addresses of sec. 231 and the BesideSkip bytes in the EA exe.

## What was read
Fully: the whole diff except the parts below; DesimRefs.cs, DesimRefsCore.cs, DesimSave.cs; the changed functions of
FarSimT4.cs, FarTake.cs, UnloadDesim.cs, CloudedBorn.cs, CloudedCore.cs, CloudedIdentity*.cs, CloudedRecloud.cs,
CloudedSaveBarrier.cs, EventCrowd.cs with their callers.
Not read: FarReproChecks.cs and FarReproCore.cs (harness, function list only), the PatchHandlers.cs name lists,
`native/` beyond the clouded.cpp diff lines (no exe bytes compared). Of the lane handoffs only cand-1212e-ea-1213.md
(first half) and travel-save-graves-1213.md were compared; both agree with the code as read.

## Not run
No native build, no `selftest-all`, no mutants, no game job (machine busy with the chain). Run after the chain:
`node tools/selftest-all.ts`, then `node tools/selftest/desimrefs/run.ts --mutate`.
Game proof of fix 1: evict an NPC household with a held resident, move the camera to the home; expect
`farsimt4: N placeholder record(s) dropped, the household has no home` and no body.

## For Rodney
- Fold this branch into the candidate, or ship the candidate as is and take it later? Both fixes are small and offline-tested only.
- F-C and F-D touch files of the re-cloud and save lanes; they need their owner.

# RsGateId save risk, WIP handoff (2026-12-25)

Branch merge/follow-up-fold-1224, started at 7fe308f19a. NOT MERGEABLE: the save risk is NOT fixed, and `waitinglocals` is red.

## Done
`tools/waiting-hook-locals.ts`: new `sleepHelpers` (helpers that sleep on behalf of a hook); closure `this` is now a finding.
On the unchanged mod code it flags `RsGateId` (closure and delegate locals). `node tools/selftest/waitinglocals/run.ts` FAILS.

## Not done (in order)
1. Fix `RsGateId` (mods/ts3fixes/src/CloudedRecSkipPlayer.cs:156-190). Design, not yet written or tested:
   - `RecSkipEnsureCore.Run` holds delegates and sleeps inside itself. Split it into a static pending table: `Begin(...)` returns an
     int token, `Step(token)` returns "sleep again", `End(token)` returns allow. Delegates live only in the table entry.
   - `RsGateId` frame: ids, bools, the int token, base-library lists; `while (RsStep(t)) { Simulator.Sleep(0); RsSlept(t); }`.
     No `using`, lambda or delegate in that method. A lambda anywhere in it creates a closure local.
   - Token missing or other `sCbEpoch`: block, tell the player (unless quiet). Statics survive a world load but not a process
     restart, so seed the token counter per process and also compare the entry's lot id, or a loaded token can hit a new entry.
   - Clear the table where `sCbEpoch++` happens (CloudedBorn.cs:493 and 547).
2. Move-in (`RsMoveIn`, line 248): never yield (simplest; no EA caller was shown to tolerate one). Add the lot to `sRsOutLots` when
   records were out, or `RsRefreshPaged` never refreshes it. Also check `HlPageSync` / `CbFirst` in `CbLotHook.MoveInHook`
   (CloudedBorn.cs:3414-3424) for a sleep on the same stack: not looked at.
3. Selftests (tools/selftest/recskipensure): normal path, token missing after load, world quit with entries pending, two pending.
   Its mutant and pin strings quote the current `Run` and gate text and must be updated.
4. Audit self-test case in waitinglocals Planted.cs: hook > helper with lambdas > runner `Invoke` > `Sims3.SimIFace.Simulator.Sleep`
   (declare a fake Simulator there).
5. Triage the other new audit rows below, then docs/1016 section 19.2 and a step in follow-up-fold-step2-1225.md.
6. Rebuild and repin: not done here, done once after the trip hold merge.

Other callers of `RsGateId` (all via `RsGate` or direct, CloudedRecSkipPlayer.cs 252-377) already treat false as "refused", so the
core fix covers them. `ResortOwnerHook` frame holds `List<ulong>` and `RealEstateManager` only (read, not IL-checked).

## Extended audit output (untriaged)
The rows are NOT proven hazards: some lambdas may run as their own tasks, whose stacks are never saved (docs/1043 G5), and the
runner rule (`Fn|Func|...::Invoke`) is a heuristic. Sleeps inside game methods are not seen.

```
      1 Fixes+<>c__DisplayClass1f6::<SbRunOnce>b__1eb
      1 Fixes+<>c__DisplayClass32e::<DsShortRepair>b__326
      1 Fixes+<>c__DisplayClass3d4::<ErrorTrapSpreadNow>b__3d3
      1 Fixes+<>c__DisplayClass5af::<PwStart>b__5ae
      1 Fixes+B12CnHook+<>c__DisplayClass767::<SingHook>b__766
      1 Fixes+B12CnHook+<>c__DisplayClass76a::<BandHook>b__769
      1 Fixes+BCsHook::CsRun
      1 Fixes+CbSaveHook+<>c__DisplayClass790::<SaveGameHook>b__78f
      1 Fixes+ErrorTrapSpreadHook+<>c__DisplayClass7a8::<CheckHook_v035>b__7a7
      1 Fixes+ErrorTrapSpreadHook+<>c__DisplayClass7ab::<EtStart>b__7aa
      1 Fixes+GoHomeHook::Stage
      1 Fixes+PlayHooks+<>c__DisplayClass7cc::<PlayExistingHook>b__7cb
      2 Fixes+ReachAssist::TryResolve
      1 Fixes+SwAbuseWaitHook+<>c__DisplayClass7ec::<InitHook>b__7ea
      1 Fixes+SwAdoptWaitHook+<>c__DisplayClass7f0::<InitHook>b__7ee
      1 Fixes+SwPetAdoptWaitHook+<>c__DisplayClass7f4::<InitHook>b__7f2
      1 Fixes+SwPutUpWaitHook+<>c__DisplayClass7f8::<InitHook>b__7f6
      1 Fixes::BuApproach
      1 Fixes::CastFillRun
      1 Fixes::CompactGo
      1 Fixes::CpRhIn
     10 Fixes::DsBeforeSave
      1 Fixes::DsPetTick
      2 Fixes::DsRepair
      6 Fixes::DsResumeTick
      3 Fixes::DsShortRepair
      4 Fixes::DsShortSave
      1 Fixes::EtSleep
      1 Fixes::EvrStepAside
      2 Fixes::FhsDue
      2 Fixes::FpChecks
      1 Fixes::FpIdle
      1 Fixes::FpInline
      1 Fixes::FpRestore
      1 Fixes::FpSleep
      2 Fixes::LfsWait
      1 Fixes::OjsRhWaitLoop
      1 Fixes::OwInventoryPass
      1 Fixes::PenWait
      1 Fixes::PwBody
      3 Fixes::RcSaveWait
      1 Fixes::RcSliceStep
      4 Fixes::RsGateId
      8 Fixes::SbRunOnce
      1 Fixes::SjcBegin
      1 Fixes::SrGrace
      1 Fixes::StageNear
      1 Fixes::TagLap
      2 Fixes::ThHold
      1 Fixes::ThWait
      1 Fixes::UdTick
      1 Fixes::UfFinishPlace
      1 Fixes::UfGhostSnap
      1 Fixes::UfGhostStep
      1 Fixes::UfGhostTick
      1 Fixes::UfHold
      1 Fixes::VpFindBefore
      1 Fixes::VpYield
      1 Fixes::WaitWhileFrozen
```

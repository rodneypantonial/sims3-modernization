# Handoff: clouded-reentry-cpark-1211 (lane A, items 1 + 6), WIP, NOT BUILT, NOT RUN

Branch `feature/clouded-reentry-cpark-1211` off `baa2c92e0`; worktree `.claude/worktrees/clouded-reentry-cpark-1211` (game-copy junction linked).
Announced on dev PR #3. Reserved: fixes slots 6271-6274 (`fixes-6271`), docs/51 §814 (`ledger-814`). Agent stopped at the 180k context cap.

## Done (code, uncompiled)
- Switches `kCloudedDestroyGate`, `kCloudedEpVenueRecloud` (Instantiator.cs, default true; rows in tools/setup/build-fixes.ts TUNING_XML).
- `mods/ts3fixes/src/CloudedReentryCore.cs` (new, pure): `DestroyEnter/Leave`, `OurDestroy`, `EpQueue`, `EpHand`.
- CloudedBorn.cs: `CbDestroyEnter/Leave/Gated` (raise `sCbNativeEv` with src `ourdestroy`); born destroy sites in `CbClearEnsure`,
  `CbDropArchTwins`, `CbWbdLateKill`, `CbWbdSweep` use `CbDestroyGated`. EP-venue recloud: `sEvrKept` filled at `CbMark`'s
  `EpMarkKeep` branch (cleared at each mark, `sEvrPlacing` = targets known on a placing load), `EvrQueue()` after `RequiredOrig()`
  in `CbEpVenueHook.RequiredHook`, `EvrStep()` in `CbStep` before `ScStep` (hands `recloud:0x<id>` to `sRcJob`, reads the answer with
  `SaveAllCore.After`, retry with `RecloudCore.RetryGapUs`; RcOut keeps the household / selected / unknown-scope refusals).
- CloudedRecloud.cs: `RcSliceTick` raises the depth around its drop loop (leave in the existing finally); `FpoKillAfterPageIn` call
  wrapped.

## Static evidence (for docs/405 §9, [verified] byte scan + capstone, Steam 1.67 TS3W.exe)
- `ObjectEvents_Register 0x936BC0`: 113 rel32 call sites. Event 5 handlers: only `0xC8A5B0` (push at `0xC8B329`, reaches
  `World_FireEvent 0x78F2B0` via `0xC8A5CE` -> `0xC8A473`, event 0x13) and `0x944250` (reg `0x944B83`; component cleanup via
  `0x935770`, `0x862980`, `0x9441F0`: no call to `0x78F2B0` nor host slot `+0x134/+0x138` within 5 levels of direct calls).
  Event 6 handlers `0x942DD0`, `0x9495B0`, `0x94A500`, `0x94EA70`, `0x95B6A0`, `0x94F5A0`: none reaches managed dispatch (depth 4).
  So the native destroy's only managed entry is 0x13, already gated by docs/405 §7 (`World.OnObjectPendingDestruction` swap).
  [inferred] indirect (vtable) calls not followed. Managed `Dispose` runs at the next script tick (V-631-10), not nested.
- The remaining nesting = our own managed destroy loops (EA's `Sim.Destroy` / situation exit / map-tag removal run synchronously
  before `base.Destroy`), hence §9.

## To do (next agent)
1. CloudedVenues.cs `NevDeferPageIn` / `NevDeferFlush`: `if (CloudedReentryCore.OurDestroy(sCbNativeEv.Src)) PatchCounters()[kDgDeferred]++;`
   (kDgDeferred = 6271 is declared in CloudedBorn.cs, unused so far). Note `ExtendedSrc("ourdestroy")` also counts [6206].
2. Selftest: add `CloudedReentryCore.cs` to `AREAS.VEN` in tools/selftest/cloudinggates/run.ts; GatesTest.cs `#if VEN` cases
   (DestroyEnter off -> null + depth 0; on -> depth 1, src ourdestroy, Leave restores; nested inside world13; EpQueue / EpHand truth
   tables) + mutants for the 4 functions + shape pins (RequiredHook calls EvrQueue after RequiredOrig; RcSliceTick leave in finally;
   CbStep calls EvrStep before ScStep). Record with gate-check `--record-mutation`.
3. Build ts3fixes (`tools/setup/build-fixes.ts`, BelowNormal priority), register `ts3fixes.package.clouded-reentry-cpark-1211` in
   builds.json with sha256; version read-back.
4. Queues (do NOT arm): Central Park new-game SV (`cloudedborn: ep-venue recloud lot=0x7D6F001A00D62480 out`, `ep-venue recloud queued=`),
   destroy gate repro (re-cloud an NPC home while its visitor is on the dropped lot: `native-defer kind=pagein ... src=ourdestroy`),
   regexCases, `gateBranch`, dry-run with reachability.
5. Docs: docs/405 §9 (destroy gate) + §10 (Central Park), static review + pre-mortem; docs/51 §814; docs/index.md line; PLAN.md;
   fix ledger rows. `selftest-all --changed`, then full run in background; `gate-check.ts --branch feature/clouded-reentry-cpark-1211`.

## Pre-mortem (draft)
- A page-in a destroy loop asked is now one frame late: readers get the not-in-yet answer (accepted rule docs/405 §3).
- EvrStep and ScStep share `sRcJob`; a harness op that overwrites `sRcJob` mid-run gives EvrStep that op's answer.
- Festival-due Central Park pages straight back in (`special due`): wasted re-cloud, not wrong.

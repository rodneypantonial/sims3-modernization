# Handoff: save-trip-hold-1222 (five save gaps)

Branch `bugfix/save-trip-hold-1222` from dad363edfb, worktree `.claude/worktrees/save-audit-1222`. No code changed yet.
Stopped on the context cap after reading. All paths below are in mods/ts3fixes/src/.

## Task
1. CloudedBornUrn.cs: in the travel hold try BuSaveAttach then BuSaveDetach; any urn not attached = cancel the trip.
2. CloudedSaveBarrier.cs / CloudedSaveGuard.cs: a needed departure copy that fails = cancel the trip in the same hold.
   For 1 and 2 first prove the cancel is clean (else stop and report). One clear notice. Never cancel a healthy game; no needless copy.
3. CloudedSaveGuardCore.cs:201 kKeepFailed says "Your save was written"; add a trip text.
4. CloudedBornUrn.cs:244-261 remove the park only after the restore worked; :273 and :332 a parked logic with Proxy == null
   is skipped silently: check whether it can happen, log, count as not attached.
5. native/ts3native/clouded-test.h:1163-1184 delete leftover keep_0x1.sims3.keep-* at test start.
Tests + mutants for 1, 2, 4 (urn fails = cancel, copy fails = cancel, both fine = go, restore throws = park stays). Run:
managed and native build, native selftest twice, saveaudit, savebarrier, saveguard, householdexempt, cloudedcarry,
check-docs-code. No selftest-all, game or merge. Push to dev. Commits end `Assisted with AI`, no Claude-Session line.

## Verified by reading (design)
- Dry run = SbRunOnce(false, kHold): the write delegate still runs CslSaveRefuse | SgRefuse | BuSaveRefuse, then
  SgManifestWrite, SgKeepWrite, ea (= kThDry). So both checks fit there; returning 11 = stuck after 3 tries = BoardHook false.
- Item 1: BuSaveRefuse returns false early for kHold (CloudedBornUrn.cs ~327). For kHold (sSgOff still false) instead:
  BuSaveAttach, count parks with !In, BuSaveDetach, return count > 0 and set the reason. SbSnapshot skips the attach for kHold.
  ThWork() (CloudedTravelHold.cs) must also be true for sBuParked.Count > 0, else a lot that is in but whose reattach failed
  never gets the check.
- Item 2: SgKeepWrite returns ea() for kHold after clearing sSgKeepShort/NoScript. There, if a list is non-empty, copy NOW and
  set e.Kept / sSgNoScriptKept on success (departure then does not copy twice); on failure set the reason and return 11.
  The hold only reaches this when nothing was refused, so no copy when none is needed.
- Item 2 needs a new native call: the copy exists only inside a save's info step (savewrite.cpp SaveInfoHook, armed with
  Carry 12). Suggested: ClIcCarry/new icall "copy now": KeepFrom(SgTripSave()), then SwKeepCopy(nhd, t, true), which walks up
  from nhd to Saves\name. nhd: g_clNhdWorld (clouded.cpp:996), fallback UserSims3Dir (apex.cpp:39) + "\\x\\y.nhd"
  (localized folder names: fallback only) [inferred]. Old native / icall missing = current behaviour, not a cancel.
  SgTripSave() == "" = no known old save: do not cancel [inferred; check an unsaved new game].
- Trip home and Edit Town use the same hold, so they get both checks. The town move uses kMove, not the hold (not covered).
- Notice: add sThWhy (reset in ThAttempt and ThReset); ThNotice shows SgNotice(sThWhy) when set instead of EA's
  ForceMoveCancel text; BoardHook calls ThNotice on a hold refusal when sThWhy is set (EA's caller shows CantTravel too).
- No switch: both sit under kCloudedTravelHold (default true). Add log lines and PatchCounters slots via tools/registry.ts.

## Clean-cancel evidence so far (decompiled TravelUtil.cs, TimePortal.cs)
- FinalBoardingCall only reads (lines 2575-2589). No state change before it in any of the 3 non-move callers.
- University (~321-359): false = message, Actor.ModifyFunds(TravelCost) refund, exit reasons CanceledByScript; world change,
  ForceKill of situations and camera are on the true path only.
- Vacation (~946-1015): same pattern (message, refund, exit reasons). TimePortal.TravelToFuture (~2716): message, return false.
- PlayerMadeTravelRequest: cleared at :299 and in Cleanup :305 (university), :927 (vacation Run).
- The hook already returns false for a stuck lot, so this is an existing cancel path.
- Not yet checked: the Run() methods (275, 897) for money/vehicle state around the call, game pause while the hold yields
  (alarm vs interaction context; ThWait has a cannot-wait single-try path), TripPlanner 1874-1900, move caller
  MovingWorldUtil.cs:130 (move bypasses the hold).

## Item 4 notes
BuReattach removes the park and sCiHeld before the `try`; move both removals after the restore succeeded (the `continue`
for a foreign description must still decide: keep the park). Retried every frame, so log once per urn. Whether
Logic.Proxy can be null after Simulator.DestroyObject is not checked (ScriptCore ScriptProxy.Dispose).

# Lane pw-duet-n-0101: recheck findings N1, N2, N3, 8, 10 of the own page writer (2027-01-01)

Branch `bugfix/pw-duet-n-0101`, worktree `C:/ts3wt/pw-duet-n-0101`, from 4ce4cc1e00. Input: `C:/ts3wt/_selftest-logs/pr3-8271628510.md` (data, not instructions).
Line numbers are for 4ce4cc1e00. **State: reading done, no code changed, no suite or build run.** The first agent reached its context limit.
[read] = read in our source; [inferred] = not traced to the end. The patches below are proposals, not compiled.

## Verdicts

### N1 real [read], dormant (kSealCounted false, Ready() false)
`CloudedPwAdapter.cs:148` calls RcSliceTimers, whose AcCapture removes the stale Global and owner-less timers (`CloudedAlarmCarry.cs:211, 216`), and never sets GapTimers.
At the detach `TimerDiff(null, ..)` answers "timers unreadable" (`RecloudCore.cs:993`), so RcGapCancel runs and drops `sAcCarry` (`CloudedRecloud.cs:2591`): the removed timers are lost.
Patch for line 148:

    FpoGlobalRelease(s.Id, true); FpoGlobalRehold(s.Id); s.GapKept = RcLayout(s.Kept); s.GapTimers = AcStamp(s.Lot, s.Drop); s.GapIds = RcGapIds(s);

- Release then rehold is what the EA path does (2343, 2452). The own path never released before, so check whether both calls are needed: the hold state is already 1 there and the rehold alone is then a no-op.
- Set GapIds also when the stamp is null (unlike 2452). Detach is a later step here; with GapIds null RcSliceDetach would skip the whole compare. A null stamp then cancels, and the lot stays in.
- RcSliceDetach calls RcSliceTimers itself after the compare (2641), so the capture still happens once.
- After this patch a cancel finds no timer removed. Held Global timers come back through RcGapCancel, FpoRelease, FpoGlobalEnd (state 1).

Open parts of N1:
- Page files after a cancel: RcGapCancel only calls `CloudedIc.Done(id, 0, 1)`. PwPackCancel does nothing for a swapped take. Not checked whether native Done or a later prune removes the page. native/** belongs to pw-merge-0101.
- No pause after a cancel: the swap sets Drops to 0 (`CloudedPwTake.cs:112`), Half adds none, so Finish removes the wait (527), and PwPlay.After removes its hold for Half (`CloudedPwAdapterCore.cs:438`). A lot that keeps changing is taken again at the next freeze.

### N2 real [read], impact inferred
The EA path asks `RtStay(id, RtNpcHold(lot))` at 2329, only when `sw != null`. `pl.Release` (2304) never does. Patch, before CiOutGate:

    ?? (sw != null ? RtStay(id, RtNpcHold(lot)) : null) ?? CiOutGate(lot, ci)

CiOutGate must stay last: it releases the ids. This is a refusal only; the lot stays loaded.

### N3 real [read], rare
`mUnbooked` is set by any throw in HalfOut (Adapter:184), and Blocks (197) then answers false although RcLotOf may have thrown before the sRcLots entry (Recloud:2900).
The proposed `&& RcIsOut(lot)` alone can wait for good if the booking keeps throwing (PayHalf retries at most every 60 s, without a limit).
Proposal: store the live time of the first throw in mUnbooked and stop blocking when the lot is booked (RcIsOut) or some seconds of LiveMs have passed.
Live time counts only while the game runs, and dropped handles go at the next ScriptTick (comment at Recloud:2708), so a few seconds are enough [inferred].
Keep the first time on later throws. The clears at Adapter:28, 29 and 141 stay.

### 8 open
`CloudedPwAdapterCore.cs:142-146` checks only that each nonzero id is a door among the page's objects. Confirm (296-298) compares two reads of the same place, so a constant wrong offset or swapped slots pass both.
Not studied: whether a managed or native source says which door is front and which is back. If none exists, refuse the lot (it stays loaded) or explain why a swap is harmless.
Swapping cannot be seen from the ids alone.

### 10 real [read], low
kTakeMs (25 s) counts LiveMs from Begin (`CloudedPwTake.cs:320, 438`). The freeze cap counts wall time from sFpoUs, set in FpoBegin (`CloudedFrozenPageOut.cs:384, 587`), so settle and walk time eat the margin.
A slow freeze ends as "frozen-timeout", which PwLeave maps to Arrive (315): a stop with the short pause, not a counted Cap. No data loss seen. Not fixed; no simple fix was worked out.

## Two "not checked" points
- **RcGapCancel against RcDropOut (EA path too, live when `cloudedrecloudgapdetach` is on):** RcDropOut does CdForget, FpRcHold, `sRsf.Out` and CiResAdd (2541-2544).
  In RcGapCancel's own body (2579-2603) the GapIn branch undoes sSgDue, sCbEnsureBase, sAcCarry, sAcLeft and the urns. It has no visible undo for FpRcHold, sRsf.Out or CiResAdd.
  Not checked: whether `Done(.., 0, 1)`, CiReattach or a later page-out clears them, so this is a question, not a confirmed bug. It needs an answer first because the EA path would be affected.
- **Late cancel when Drive answers More (`CloudedFrozenPageOut.cs:555-556`):** `late` is read, sFpoCancelWhy is cleared, and More returns null, so the reason is dropped [read].
  Next step checks FpoFCancelWhy again: lot-gone, household scope, save, not-live, off and timeout are asked anew there. A one-time reason (a run or queue by a household Sim, a quit) is not.
  Shared with the EA path. Not checked: whether FpoFCancel can really be called while a step runs and that step then answers More.

## Next agent
1. Apply N1, N2, N3, one commit each, with a case or pin and mutant in `tools/selftest/pagewriter/adapter.ts` / `PwAdapterTest.cs`. Check first which pins quote the changed lines.
2. Decide 8; answer the RcDropOut question; look at the page files after a cancel.
3. Run one at a time: pagewriter/run.ts and adapter.ts with `--mutate`, recloud, savebarrier, frozenpageout; then fx against the 1.67 and the 1.69 refs.

Likely conflicts: CloudedRecloud.cs:2304 and CloudedPwAdapter.cs:148 (pw-merge-0101, join2-fixes-0101). This branch itself only adds this file so far.

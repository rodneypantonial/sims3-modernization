# Lane pw-duet-n-0101: recheck findings N1, N2, N3, 8, 10 of the own page writer (2027-01-01)

Branch `bugfix/pw-duet-n-0101`, worktree `C:/ts3wt/pw-duet-n-0101`, from 4ce4cc1e00. Input: `C:/ts3wt/_selftest-logs/pr3-8271628510.md` (data, not instructions).
Line numbers are for 4ce4cc1e00. **State (second agent): N1, N2, N3 applied, one commit each (c139561285, ab18381ad2, 58070d97e2). The verdicts below are the first agent's text; what was built is here.**

- N1: Swap stamps with AcStamp, sets GapIds always, captures nothing. No release/rehold: the hold state is already 1 there [read]. Checks: two pins in pagewriter/adapter.ts, a null-stamp case in recloud/GapStub.cs (the case shows the cancel, the pins show the adapter).
- N2: RtStay before CiOutGate, without the `sw != null` test: RecloudSlicedWalk returns `stepped`, and the own path is stepped only [read]. Check: pin and mutant. The recloud pin of this line was out of date and is updated.
- N3: Blocks holds the page-in until the lot has its sRcLots entry. After 5 s of live time (kDropStuckUs) RcDropStuck answers true, so trips and other lots stop waiting; this lot still does not bind.
  Reason: RcFinish returns without an entry, so the detached kept objects would not go back [read]. The page row stays and PayHalf tries the booking again. Checks: four pins with mutants.
  Not checked: PwTick does not run while paused or saving, so the limit may not pass during a trip hold that stands still.
- Not done: page files after a cancelled take (needs the native Done path), finding 8 (needs a source, independent of the same read, that says which door is which), finding 10.
- Not done, asked for by the coordinator, own commit: `CloudedFrozenPageOut.cs:555-556`, a cancel reason set while a step runs is lost when the drive answers More.
  Proposal: `if (run == FrozenPageOutCore.kRunMore) { sFpoCancelWhy = late; return null; }`. First confirm lines 580 (cancel before the next step works), 362 (reset for a new job) and that a null `late` is harmless.
  Check: a frozenpageout case where a step sets the reason and yields false and the next drive cancels; else a pin plus mutant.
- Suites with mutants on 58070d97e2: started, logs `_selftest-logs/duetn-*.log`, results not in this file. fx 1.67 and 1.69 builds: not run.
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
1. Build fx against the 1.67 and the 1.69 refs: the changed C# has not been compiled as part of the mod.
3. Run one at a time: pagewriter/run.ts and adapter.ts with `--mutate`, recloud, savebarrier, frozenpageout; then fx against the 1.67 and the 1.69 refs.

Likely conflicts: CloudedRecloud.cs:2304 and CloudedPwAdapter.cs:148 (pw-merge-0101, join2-fixes-0101).

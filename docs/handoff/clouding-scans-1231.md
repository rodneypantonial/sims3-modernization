# Handoff: clouding-scans-1231 (design only, NO code written, nothing compiled or tested)

State 2026-12-31: no worktree and no branch yet. The free-space gate had not passed (17 GB free, it refuses under 20 GB).
Base to use: merge/clouding-join-1231 @ 9fb9bab60b. Move this file to docs/handoff/clouding-scans-1231.md in the new worktree.
All paths are under mods/ts3fixes/src. "Read" = read in the code; the rest is a plan.

## A. RtNpcHold, CloudedRecloudTrigger.cs:591
- Local `Dictionary<Sim, bool> car = null;` before the loop, then `car ?? (car = VcCarriers(GetObjects<Sim>()))`.
- One map per call, not per whole check: a check goes on over several steps (m.At), and each call must read again.
- Leave CloudedVisitorClear.cs:74 alone: it runs after a removal and must be fresh.

## B. One read per scan slice
- Read: RtOccupied (:606) and VcOnlyLeavers (CloudedVisitorClear.cs:569) are called only from RtScanSlice (:353).
- Small pure class (own file, so the selftest compiles it): Open, Close, Get(make). Closed = Get always calls make. A make that throws stores nothing.
- Three of them: Sim[], carriers, rabbit-hole map. Open at the start of RtScanSlice, Close in finally.
- Split RkScanBegin into RkScanMap() (returns the map, or null when off or unreadable) and the assignment; its other callers stay as they are.
- Only the list and the maps are shared; LotCurrent and HasBeenDestroyed are still read live per Sim.
- VcClearNow (:598) stays a fresh read.
- To check: nothing called inside RtScanSlice yields.
- LotManager.Actors: not proven to be the same set, so keep the walk.
- Test: old and new answers equal on made-up worlds; red when Close is left out.

## C. Ft4Frame, FarSimT4.cs:259-335
- Read unloaddesimfarwake, unloaddesimhomewake and recloudrefusalrelease once before the loop.
- Add Ids(List<ulong> into) to FarSimT4Core (:105) and FarSimParkCore (:60, keep the Sort: one demote a frame in id order).
- Take the list out of its static field while looping and put it back in finally, so a nested call cannot refill it.
- tools/selftest/farsimt4/run.ts:45 and :53 match `foreach (ulong id in X.Ids())` as text: update them.
- Not checked: whether IsPlayerDesc, FwOccultOk or FchAgeOk allocate.

## D. 1 in 8, own switch, default OFF until the timing run passes
- Every frame for every held Sim: the CreatedSim test, IsPlayerDesc, and FsDistCm on a known position (managed maths over sFsViewers).
- Full check every frame when household or unknown scope, no known position, or within 2 x WakeCm. Others when ((folded id + frame) & 7) == 0; do not use the list index, it shifts when a Sim leaves.
- To check: that sFt4Pos holds the placeholder's place for every hold; else cache it at the full check and drop it in Forget.
- Left over: a Sim on screen beyond 2 x WakeCm can wake up to 7 frames late. The run must judge that.
- Timers exist already: switch farcost, FcbFrame (FarCbCensus.cs:45), slots 9651 us and 9656 frames. Add a line per arm: frames, us per frame, held, full checks, on-screen wakes, smallest distance. No new slot seems needed.
- Switch wiring to copy: unloaddesimfarwake in Instantiator.cs, Fixes.cs, PatchHandlers.cs:153, tools/setup/build-fixes.ts, tools/setup/far-on.json.

## E. CbStep early exit: recommend no change
- Read: the call order and the first 3-4 lines of each step, not the full bodies.
- Must run with no lot clouded: RcStep, RtStep, ScStep, EvrStep, StRcStep, Cb2Step, HlStep (they cloud lots or feed that), UdTick, FcL1LoadRepair, OsStep, MuStep, FevStageStep, FpoDirtyPoll, SpiModeGate, the save-barrier steps.
- Most of the rest already return on their own empty list or switch: MtSweep, CxPump, RhTick (after RhLjStep), PcMt, MpStep, SgStep, VnArrivalStep, CaStep, CiGhostTick, SpiPurgeStale, MrpLaterStep, BuSaveDetach, CdStep, RvStep. A shared exit saves only the calls and could strand work left after the last lot came in.
- Cost was not measured.

## Queue
- Not written. Model: repro of far-child-beeper-census-rerun1-1222 (repros.json near line 418485; it is a list), farcost on, the new switch ABBA, pins as placeholders, "needs quiet machine". Then tools/harness/test-audit.ts.

## Merge
- Edited bodies lose their row in native/ts3native/monojit-cloudwarm.h (matched by IL hash): refresh the hashes after the fold.

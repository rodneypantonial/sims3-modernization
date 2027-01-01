# Handoff: clouding-scans-1231

## State (built 2026-12-31): A, B, C, D committed on feature/clouding-scans-1231; E left alone

The design below is the original text; this section is what is true now.

- A c6468e6029, B 4f8eb87c6d, C 6a713d39f2, D 4f824a12ef, then the tuning XML rows. Test: tools/selftest/scanshare.
- Switches: `cloudedscanfull` (A, B, C; default OFF = shared reads; ON = the old reads, comparison arm only). `farwakeslice` (D; default OFF; on = one frame in 8).
- Compiled for Steam 1.67 only (build-fixes.ts and the registered cscan1231 builds, ts3agent included). EA 1.69 compile is the Lenovo's.
- Ran: scanshare, farsimt4, farsimpark, farsimbuffs, unloaddesim, recloudtrigger, recloud, rhcloud, visitorclear, visitorcount, householdexempt. No selftest-all, gate-check, mutants or game run.
- Not done: D's per-arm farcost line, game run, gate steps. Queue and builds: see the update section.

### Saving, counted from the code (nothing timed)
- A: V NPC visitors on a lot being checked: V Sim-list reads and V carrier passes per RtNpcHold call become 1 and 1.
- B: K ready occupied lots in one slice: K rabbit-hole map builds, up to 2K Sim-list reads and K carrier passes become at most 1, 2 and 1 (1 Sim list, 1 carrier map, 1 hole map). A gated lot makes the slice check its clock, so K can be 1 and the saving 0.
- C: per frame 2 new id lists become 0; up to 3 switch lookups per held Sim become 3 per frame (plus farwakeslice and cloudedscanfull).
- D: a far, non-household held Sim skips the full check (IsObjectOnScreen, MustWake, home-wake and release tests) 7 frames of 8. It still pays the CreatedSim test, position, IsPlayerDesc and FsDistCm every frame; a due frame computes the last two twice.

### Late answers
- A, B, C: none across slices or calls. Only lists and maps are shared; LotCurrent, HasBeenDestroyed and household are read live per Sim. The commit (RtNpcHold via RtScan, VcClearNow) reads fresh, so no page-out rests on a shared read.
- D: any wake of a far held Sim is at most 7 consecutive Ft4Frame calls late (about 0.12 s at 60 fps, 0.23 s at 30). It delays building a Sim back, never a page-out: a held Sim is on no lot.

### Static review (by the builder, not independent)
- Matches A to D. Differences: A uses the same ScanOnce holder as B, not a `??` local; the two car lines sit above RkScanBegin (rhcloud measures the distance from it). C hoists the switches in both arms.
- The shared-read tests drive the holder on a made-up world plus source-shape pins; they do not run VcOnlyLeavers or RtOccupied themselves.

### Pre-mortem and inferences (add to docs/51 at the merge)
- [inferred] Nothing inside RtScanSlice yields: no Simulator.Sleep/Yield in CloudedRecloudTrigger.cs, CloudedVisitorClear.cs or CloudedRabbitHoleLive.cs; gates in other files were not walked.
- At the merge with merge/othersims-port-1231: it adds OsActOn(lot) inside the scan slice (the occupied line of CloudedRecloudTrigger.cs; it also edits householdexempt/sites.json; git merge-tree reports no conflict). OsActOn reads its own Sim list; check that it neither removes a Sim nor yields, else B's shared read can be stale for the later lots of that slice (the commit still reads fresh).
- [inferred] A: RtNcCancel-style interaction cancels inside the RtNpcHold loop do not change Sim.Parent synchronously. If one did, only the collection would be stale; the removal reads fresh.
- [inferred] D: a lot takes more than 7 frames to go out and come back, so the out-then-in marks (sUhHomeOut, sUhFrom) are still seen. A miss would leave the Sim held until another wake.
- D: an on-screen Sim beyond twice the wake radius can appear up to 7 frames late: the timing run must judge it by eye.
- D: the one-approach-wake-per-second token now goes to a Sim due this frame, not the first in list order.

## Update 2026-12-31 (builds, queue)

- Builds (Steam 1.67, head 11dbbd74c2): ts3native.asi/ini.cscan1231, ts3fixes.package.cscan1231 (shipped), .cscanfull1231 (cloudedscanfull ON), .cscanslice1231 (farwakeslice ON), ts3agent.package.cscan1231; in builds.json, lineage cscan-1231. Native selftest.exe: one p5c timing assert with the machine busy, green on rerun. EA 1.69 still not compiled.
- Queue: tools/harness/queues/cscan-1231.json (test-audit and dry run clean). cost-* jobs need a quiet machine. Not run.
- Step lines: this lane writes none. The "clouding-step:" rule in the queue matches nothing until feature/clouding-steplimit-1231 (e759623f83: CloudedStep.cs, CloudedStepCore.cs) is in the build; then add logRequire "clouding-step summary:" to every job, or a job without the code passes silently. Until then only "recloud-auto: step max us" is judged against 200 ms.
- Not timed by any line today: visitor check (name sim-check has no caller on the steplimit branch), far-Sim frame and scans outside far-frame, far take and return, direct page-ins. farcbcensus "cost frames= ft4=" gives the far-frame average per arm only, not a maximum.
- Selftests rc 0 (2026-12-31, after the queue commit): scanshare, farsimt4, farsimpark, farsimbuffs, unloaddesim, recloudtrigger, recloud, rhcloud, visitorclear, visitorcount, householdexempt, reprostep, repro-order-check, builds --self-check, repro-wiring and queue-wiring --self-check.
- Mutants not run (lane runs are refused; the merger runs them at the fold).
- Left before the gate: builds.json rows are pinned to 11dbbd74c2; PLAN.md and docs/index.md check, gate-check, game run.
- At the join: after OsActOn(lot) in the scan slice reopen the three shared-read holders when cloudedscanfull is off (see "Open after review").

---

## Join prep (2026-12-31, later session)

- Added to tools/selftest/scanshare: 2 shapes (split scan map, CloudedRabbitHoleLive.cs) and 1 mutant (twice-the-radius boundary). rc 0, 21 shapes, 13 mutants killed. No product code change, so the cscan1231 builds still match this branch's sources; the run on the JOIN branch needs builds from the joined tree.
- Mutant runs are the merger's and were not run here:
  - `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarSimT4Core.cs --check "node tools/selftest/farsimt4/run.ts"`
  - `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarSimT4.cs --check "node tools/selftest/farsimt4/run.ts"`
  - `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarSimRebuild.cs --check "node tools/selftest/unloaddesim/run.ts"` (and Fixes.cs has 2 marker lines)
  - `node tools/selftest/{recloudtrigger,unloaddesim,visitorcount}/run.ts --mutate`
- `waitinglocals` built-IL check (dev 50457b4786, test/pagewriter-kill-1231): NOT run, no context left. To do: take run.ts, Planted.cs and tools/waiting-hook-locals.ts from that commit into a scratch copy, run on this lane's built Ts3Fixes.dll, do not commit the pick here.
- cloudedcensus is red (FAIL §220.4: movie-set parents and the mark tables); the step-limit handoff lists it as open. Not rechecked on the base.

### Scan steps and the step API (feature/clouding-steplimit-1231, e97185c9c2)
All are synchronous, so each can be wrapped. Lines are this branch's.

| step | file:line | path | lot | objects |
|---|---|---|---|---|
| scan slice (B, visitor check inside) | CloudedRecloudTrigger.cs:261 (def :320) | scan-slice (new) | no, many lots | lots looked at |
| pre-check Sim check (A) | CloudedRecloudTrigger.cs:478 | sim-check | yes | p.Movers.L.Count |
| every RtNpcHold(lot,m,..) incl. npc-cancel, visitorclear | def :580 | sim-check | yes | m.L.Count |
| commit check with its Sim list read | def :541 (callers CloudedRecloud.cs:1870, :1958) | sim-check | yes | sRtFresh count or 0 |
| far frame (C, D) | FarSimShadow.cs:263, wrapped on that branch | far-frame | no | 0 (sFt4.Count available) |

Trial merge with e97185c9c2 and with 95e8b9879b: no conflicts (repros.json falls back to a text merge). With dev/merge/clouding-join-1231 8e7c178333: PLAN.md, docs/index.md, ts3agent PatchHandlers.cs (keep both name lists). With othersims-port 8dc6149377: repros.json. pagewriter-join 8e4c7e00e5: clean.

### Edits after the join (not compiled or tested)
1. CloudedStepCore.cs: add `kScanSlice = 13` and `"scan-slice"` at the end of Names; rerun the costlines selftest.
2. CloudedRecloudTrigger.cs:261 becomes
   `if (p.Order == null) { int cs = CsBegin(), at0 = p.At; try { RtScanSlice(p, now, until); } finally { CsEnd(cs, CloudedStepCore.kScanSlice, 0, p.At - at0); } return; }`
3. Do NOT edit the call sites (recloudtrigger, visitorcount and recloud selftests pin their text). Rename the two existing bodies and add wrappers:
   - `static string RtNpcHold(Lot lot, RtMovers m, long until, string over)` to `RtNpcHoldAsk`; new `RtNpcHold` with the same signature: `int cs = CsBegin(); try { return RtNpcHoldAsk(lot, m, until, over); } finally { CsEnd(cs, CloudedStepCore.kSimCheck, lot.LotId, m.L.Count); }`
   - `static string RtNpcHold(Lot lot)` to `RtNpcHoldCommit`; new `RtNpcHold(Lot lot)`: `int cs = CsBegin(); try { return RtNpcHoldCommit(lot); } finally { CsEnd(cs, CloudedStepCore.kSimCheck, lot.LotId, sRtFresh == null ? 0 : sRtFresh.L.Count); }`
4. tools/harness/queues/cscan-1231.json: add `clouding-step summary:` to logRequire of all 8 jobs, with its regexCases.
5. Reopen the shared reads after OsActOn(lot) (with merge/othersims-port-1231). Keep that line as it is (othersims selftests pin it) and add right after it, inside the same loop body:
   `if (occupied && VcOn() && !ShortcutOn("cloudedscanfull")) { sSliceSims.Open(); sSliceCar.Open(); sSliceRk.Open(); }`

## Original design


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

## Open after review

- Not done: game run, EA 1.69 compile. Needed before the fold.
- Merge with merge/othersims-port-1231: after `OsActOn(lot)` in the scan slice the merger must reopen the three shared-read holders when `cloudedscanfull` is off, so no read from before that call is used after it. The review saw no Sim destroyed or moved by `OsActOn` (inferred).
- With `farwakeslice` on, `sUhHomeOut`, `VisitorOut` and the `kUhWakeHomeNoOut` count (FarSimT4.cs:298) are sampled 1 frame in 8: a shorter home out-and-in is missed and the count reads about 8 times lower (inferred).
- `WakeSlice.Due` (ScanOnce.cs) keeps household Sims out of the slicing (`player ||`). Whether that exemption stays is a question for Rodney; the switch stays off until then.
- The game run must show: the same lot verdicts in both `cloudedscanfull` arms; no household or occupied lot clouded; no script errors; visitors with carried Sims handled.

## Queue audit fixes (2027-01-01)

- recloud-auto-out-sv, recloud-auto-visits-sv and recloud-auto-visits-sv-scanfull: the reload `recloud-status` read now polls (every 5 s, up to 240 s) until nothing is pending. It ends at once on a differing lot, because a status read consumes the lots it checked and a later read would say `differs 0` again. The old `mustMatch` still judges the answer that ended the poll.
- cscan-visitor-shared: the note says that it turns on cloudedvisitorcount and cloudedvisitorclear, which ship off.
- The newer audit rules (pending-once, off-unsaid) are on merge/clouding-join-1231, not on this branch; run that tree's `tools/harness/test-audit.ts`.

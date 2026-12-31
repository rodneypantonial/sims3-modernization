# recloud-gap-1231 (branch bugfix/recloud-gap-1231, base merge/clouding-final-1231 @ 69f7842983)

Code commit 94de7226bb. Static and offline only; no game run, no gate, not pushed.

## Findings (verified by reading code)
- A, partly refuted: the in-play trigger uses kCloudedRecloudDistance 370 / CamDistance 390, read live and raised to page-in ring + 20 m (CloudedRecloudTrigger.cs RtDistM). Confirmed for the other game-started ops (born second pass, stone, houseboat feeds): the op refused only under 250 m (CloudedCensus.cs:401) while preload joins under 310 m, camera 330 m (CloudedPreloadCore.cs:24).
- B, confirmed: CloudedSecondMark.cs:216, CloudedStoneRecloud.cs:241, CloudedHouseboatsLive.cs:134 called RcHarness, which sets sRtHarnessAt (120 s silence). The trigger itself did not.

## Fix
- RecloudTriggerCore.RingHold + RtRingGate: every game-started op (RtGameOp) keeps a lot within RingM + kRingGapM (330 m) of a household-scope Sim or route end, or CamRingM + 20 of the camera. Unreadable anchors keep it.
- RcGame (no stamp) for game feeds; RcHarness = stamp + RcGame.
- Harness `recloud:` keeps 250 m (deviation from the brief): harness lot pickers choose by 250 m, so the wider rule needs a game run to check.

## Static review / pre-mortem
- Op slot: trigger starts only with sRcJob == null; the feeds check the same, so no overlap. The trigger can now take the slot between feeds, and the feed waits.
- A second-pass lot refused by the ring stays loaded until the trigger takes it.
- Repros for second pass or houseboat feeds with a household Sim or camera 250-350 m from the lot can now refuse.

## Tests
- tools/selftest/recloudtrigger/run.ts exit 0 (112 shape checks); --mutate 252 killed, 0 survived.

## Left
- The two new `// mutant:` lines: run `node tools/harness/run-mutants.ts mods/ts3fixes/src/RecloudTriggerCore.cs`.
- Selftests of the other touched files (46 run.ts mention them): cloudedcensus hit a 200 s timeout in the batch, rerun it alone; read the batch result.
- ts3fixes compile for EA 1.69.

## PR #3 comment 8248520362 (run data, cvl-census-mark-1229)
1. 250/310 m gap (lots at 296, 269, 277 m): fixed, not run.
2. 120 s silence from the born second pass: fixed, not run; real harness ops keep it.
3. Lot 0xF59000346014B4A0, preload start at 142 m: left. At decide time the op refuses under 250 m for active-household actors (CloudedCensus.cs:401), now 330 m for all RtAnchors. The distance is not read again after the later slices, so a Sim moving in or routed there afterwards is still possible (inferred). Next step: re-run RtRingGate right before the native write in RcOutIter.

## State at stop
- ts3fixes compiles against assemblies-ea169: build/ea169/ts3fixes.package (not registered in builds.json).
- cloudedpreload selftest fails "native cap op before the mode gate": it reads native source this branch does not touch (not checked on the base).
- The batch over the other selftests was stopped unfinished; only cloudedcensus (200 s timeout) and cloudedpreload had reported non-zero.

## Commit gate (d41a97bf8d)
- Verified by reading code: the decide-to-write span crosses sim steps (yields: walk slices, route wait, freeze steps, catalogue walk). RcStale's stamp holds only a near/far flag at the trigger radius RtOutM (370 m or more), so a Sim moving inside that radius leaves it unchanged; RtNpcHold has no distance rule. No later check covered the 330 m ring.
- Fix: RtRingGate again for RtGameOp ops after the last yield, before OhRefusal and CloudedIc.OutBegin; uses the existing refusal path. Harness ops unchanged (250 m). RtReset, RtNpcHold, RtNcCancelNow, RtCheckWhole untouched.
- That this gap is what produced the 142 m run case stays inferred (no run).
- Pre-mortem: an NPC de-simmed by ClearArea before a commit refusal stays de-simmed (as with other commit refusals).
- cloudedpreload "native cap op before the mode gate" also fails on base 69f7842983: its regex expects the 0x20100 line first in CpOp, compaction.cpp now has 0x20200 first. Not ours, left.
- run-mutants not run: the selftest scope guard denies lane agents; the merger runs them at the fold.
- Selftests (44 run.ts naming a changed file): cloudedcensus 0 (536 s), recloud 0 (456 s), recloudtrigger 0 (113 shape checks). After updating the shapes to RcGame and listing the two RtRingGate sites: cloudinggates 0, rhcloud 0.
- Still 1 on this branch, not ours: cloudedpreload, frozenpageout (stale pin without !StRcKeepLot; passes with that one string fixed), savebarrier (SgUnsureWritten), householdexempt (only CloudedCatchUp/CatchUpCoop/ResortGuests sites). All four tests exit 0 or are updated on merge/clouding-final-1231 @ 957c1c97f1, which moved past the base: bring the branch onto it at the fold and rerun.

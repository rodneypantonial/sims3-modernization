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

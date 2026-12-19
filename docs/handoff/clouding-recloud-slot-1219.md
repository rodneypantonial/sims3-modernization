# Re-cloud job slot: handoff (2026-12-19)

Branch `bugfix/clouding-recloud-slot-1219`, base `dev/merge/rc1219d-prep-1219` @1990709c5. State: **fix written, not compiled as a package, not run in game.** The second agent stopped at its context limit.

## Status after the second agent

Done: answers per op, read by every queue and the trigger; slot order; give-back with a maximum; `sEvrDue` cleared for a missing lot; counter 9580; docs/405 section 10. Selftest rows replay the gap2-epvenue order. Passed: `cloudinggates --quick`, `savecomplete --quick`, `recloudtrigger`, `cloudedalarmcarry`.

Not done, in this order:

1. Compile ts3fixes for EA 1.69 (`TS3_REF_DIR` on the EA files, not Steam), fix compile errors, register `ts3fixes.package.clouding-recloud-slot-1219-ea169` in builds.json. The focused tests compile only the pure cores, so the shell edits (CloudedBorn, Recloud, SaveAll, SecondMark, HouseboatsLive, StoneRecloud, RecloudTrigger, FrozenPageOut) have never been compiled.
2. Focused tests not run: `recloud`, `householdexempt` (sites.json), `keepkinds`, `cloudedhouseboats`, `frozenpageout`, `rhcloud`, `savebarrier`. The five new core mutants and the four new source mutants were not run (`--quick` skips the core ones).
3. repros.json entry and the gap2-epvenue forbid change (see "Left to do").
4. Full selftest-all, gate, repro run.

The sections below are the original design notes; "Left to do" is replaced by this list except for the repro details.

Code was read in the `clouding-gap-rerun-1219` worktree, not in this base. Compare the four `Cloud*.cs` files named below before editing.

## Cause

Seen in code and log (gap2-epvenue, kit rc1219d, EA 1.69, ts3native.log lines 2980 to 3269):

- `sRcJob` / `sRcJobAnswer` (CloudedRecloud.cs) are one shared slot and one shared answer, with no owner.
- `CbStep` runs `EvrStep`, `ScStep`, `RcStep`, `RtStep`, `Cb2Step` in that order. `RcStep` ends the venue lot's job and writes its answer. `Cb2FeedStep` (CloudedSecondMark.cs) then runs in the same step, sees the slot free and begins its next lot, which clears the answer. `EvrStep` only looks in the next step and finds another job there.
- The log shows this twice for 0x7D6F001A00D62480. Both times the answer was a normal `(retry)` refusal (Justine Keaton, then Claire Ursine routes to the lot), printed as the answer of a second-pass lot: `born-second-pass recloud lot=0x6C11001BA7277F80 answer ... lot=0x7D6F001A00D62480`. Next came `recloud begun recloud:0x6C11001C82372890`, and the second time `recloud:0x6C11001D738A2AE0`.
- `CloudedReentryCore.EpAfter` returns 1 (stays in) on the second lost answer. `SaveAllCore.After` would have returned 2 (hand again) for a `(retry)` answer inside `kRetryUs`.
- The reverse also happens: `EvrStep` took the slot before `Cb2FeedStep` had read the answer for 0x6C11001BA7277F80, so the second pass logged the wrong lot's answer. That lot was really out.

The same final `answer lost to recloud:` line is in 12 logs under C:/ts3wt (10 of them rc1219 sweep and mailbox runs). Only the gap2-epvenue log was traced step by step.

`ScStep`, `HlStep` and `StRcStep` read the shared answer the same way, so they can read another lot's answer too (from code; not seen in a log). `RtStep` runs right after `RcStep`, so it normally reads its own.

## Proposed fix (not built)

1. Keep the answer per op: a small map from op string to answer, written where a job ends (`RcStep`, `RcSliceStep`, `RcSliceFlush`, `FpoFCancel`), cleared for that op in `RcBegin` / `RcHand`, and cleared where `sRcJobAnswer` is reset for a world. `EvrStep`, `ScStep`, `Cb2FeedStep`, `HlStep` and `StRcStep` take their own op's answer.
2. `EpAfter` then judges the real answer. Keep the lost-once path only for a job that ended with no answer (`RcSliceQuitCancel`).
3. Slot order: `Cb2FeedStep` does not begin a lot while a venue lot is queued and its retry gap is over. During the gap the second pass may use the slot. The wait is bounded by the venue lot's own retry limit (`SaveAllCore.kRetryUs`).
4. Open choice: time the venue lot spends behind another lot's job counts toward that limit today. If it is given back (as `RecloudCore.UnheldT0` does for a save), add a hard maximum.
5. `EvrStep` returns on `GetLot(next) == null` without clearing `sEvrDue`, so the next lot would start with the old lot's `sEvrFirst`. Clear it there.

Nothing here touches the `RcOut` / `RecloudDecide` refusals, so the household, selected and unknown-scope exemptions stay as they are. Keep it that way.

The fix stops the lost answer. It does not prove the lot goes out: it can still be refused until the limit while a tied Sim routes there.

## Left to do

- Reserve one counter through `tools/registry.ts` (answers kept for an owner after another job took the slot). 6271 to 6274 are taken.
- Tests: `tools/selftest/cloudinggates` (GatesTest.cs rows 230 to 239 and run.ts line 138 pin the current behaviour), `tools/selftest/recloud/run.ts` (line 408 mutant anchor), `householdexempt/sites.json` if lines move.
- `tools/harness/repros.json`: entry `clouded-epvenue-recloud-run-sv` exists and reproduces this; add a second-pass variant or extend it. Job gap2-epvenue forbids `world-builder data (unknown|none in world)`; `none in world` is normal for Sunset Valley, so forbid only `unknown`.
- Update docs/405 section 10, which describes the lost-answer rule.
- Build for EA 1.69 with `TS3_REF_DIR` set to the EA files and register it. In builds.json `ts3fixes.package.rc1219d-fold-1219-ea169` and `-steam167` have the same sha256 (382a51f56654); whether that is expected was not checked.
- Full `node tools/selftest-all.ts` when no other is running, then the gate and a run of the repro.

## Existing fixes

Commit subjects on `dev` since 12-15 (`answer lost`, `job slot`, `recloud`), and PR #3 comments since 12-18: none found. Older comments and branch contents were not searched.

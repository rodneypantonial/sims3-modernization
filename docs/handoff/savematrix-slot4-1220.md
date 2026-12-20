# Handoff: savematrix-slot4-1220 (triage of save-matrix-recloud-slot-rerun4-1220, sv-save-epvenue-pending-slot)

Branch `bugfix/savematrix-slot4-1220` from dev `bugfix/savematrix-slot3-1220` @96ece575a, worktree C:\ts3wt\savematrix-slot4-1220 (game-copy junction NOT made yet).
Run data: C:\ts3wt\savematrix-slot3-1220\probe-out\queue\save-matrix-recloud-slot-rerun4-1220-2026-12-20-sv-save-epvenue-pending-slot*. Build 96ece575a, fixes gap2-rerun2-1219-ea169 (commit 7d1bcbb4a). sv-travel-in-recloud-slot PASSED.

## Verdict: our bug (not hollow, not the festival window)
The condition under test happened: the venue lot was handed (6272 0->1), done/refused 0 at 08:00 paused, `recloud-poll` = `running recloud:0x7D6F001A00D62480`. The save then cancelled the frozen re-cloud and EvrStep counted it as a final refusal:
- ts3native.log:2785-2786 `recloud: frozen cancel lot=0x7D6F001A00D62480 step=pre-write ms=9253.2 max-slice-ms=0.0 why=save`
- ts3native.log:2881 `cloudedborn: ep-venue recloud lot=0x7D6F001A00D62480 stays in: recloud: REFUSED frozen lot cancelled (save)`
- job log 01:44:36 step 19 `value_check refused: change 1 (0 -> 1)`.
No `festival window` line in this log, so the worldquit-reset2 repro change (cd95ad215: clock 0:00, festival-state gate) is NOT the cause here; not cherry-picked.
Design says the opposite: CloudedFrozenPageOut.cs FpoFCancelWhy `return "save";   // decision 3: cancel, restart after the save`, and the repro's bug text (docs/405 §10) "the waiting re-cloud must go on after the save". But `SaveAllCore.After` (CloudedSaveAll.cs:24) returns 1 (final) for any answer without `(retry)`, so EvrStep (CloudedBorn.cs:2584-2590) never hands the lot again.

## Fix to make (not written yet)
Scoped to EvrStep (switch kCloudedEpVenueRecloud; ScStep / trigger also use After, left alone):
1. CloudedReentryCore.cs: `public static bool EpSaveCut(string ans) { return ans != null && ans.EndsWith("frozen lot cancelled (save)"); }` + mutant comment line; cloudinggates GatesTest.cs rows (save cut true; `(household)`/`(off)`/null false).
2. CloudedBorn.cs EvrStep after the EpAfter line: `if (a == 1 && CloudedReentryCore.EpSaveCut(ans)) { a = 2; DiagLine("cloudedborn: ep-venue recloud lot=0x..X16 cut by the save, handed again after it"); }` (a==2 re-queues at the front; EpHand waits for !saving). No household effect: RcOut still refuses household lots; `(household)` cancel stays final.
3. Build new ts3fixes `game-copy/ts3fixes.package.savematrix-slot4-1220-ea169` (builds.json entry, not reused); EA 1.69 refs like gap2-rerun2.
4. Queue tools/harness/queues/save-matrix-recloud-slot-rerun5-1220.json: only job sv-save-epvenue-pending-slot copied from rerun4 (timeoutMin 75 already), fixesPackage -> new build, gateBranch bugfix/savematrix-slot4-1220; optional logRequire `cut by the save, handed again` is NOT deterministic (only if the job is in F at the save): leave it out, check it in the verdict. regexCases for any new key. fix-ledger row, dry run exit 0.
5. Alienware `bugfix/epvenue-pending-mark-1220` (41f5e08a8/555e249d1): same mark move as slot3 + control-arm/queue-key changes for recloud-slot-cand; it does not cover this cancel. Its timeout 75 is already in rerun4.
6. selftest-all (one at a time machine-wide, waitfor), gate-check, push, chain (tail rule from the brief), autoshare from C:/ts3wt/_selftest-logs/chain-autoshare-gap2r4.ts in a unique folder, rc4-ea-handoff.md top line, PR #3 post.

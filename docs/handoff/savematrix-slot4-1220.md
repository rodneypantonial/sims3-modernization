# Handoff: savematrix-slot4-1220

## STATUS 12-20 (agent 1 stopped at the context cap; next agent continues here)
Done (WIP commit on this branch, NOT pushed, selftest-all NOT run):
- Fix: `CloudedReentryCore.EpSaveCut(ans, cuts)` (answer ends with `frozen lot cancelled (save)` and cuts < kSaveCutMax=3) + CloudedBorn.cs EvrStep: a==1 and EpSaveCut -> a=2, sEvrCuts++, sEvrFirst reset (the frozen slice + save do not use up the 60 s retry window), counter 9586 (`kEvrSaveCut`, reserved fixes-9586 via tools/registry.ts), DiagLine `cut by the save, handed again after it`; sEvrCuts reset on a fresh lot. `(household)`/`(off)` cancels stay final; RcOut household refusals untouched.
- Tests: GatesTest.cs 7 EpSaveCut rows; run.ts 3 VEN mutant rows + 1 wiring pin; 2 `// mutant:` markers in CloudedReentryCore.cs. `node tools/selftest/cloudinggates/run.ts`: 176/176 core, 25/25 shape killed, ok.
- game-copy junction made in this worktree.
- Build: `TS3_REF_DIR=<wt>/game-copy/assemblies-ea169 TS3_BUILD_DIR=<wt>/build-ea169 node tools/setup/build-fixes.ts --tag savematrix-slot4-1220-ea169`; refs-resolve-check --game game-copy/assemblies-ea169: 0. Copied to game-copy/ts3fixes.package.savematrix-slot4-1220-ea169, sha256 691b5d5fbcb2eca06190865d01677794f4bd2716854c967e87691d4b6838bdc3. NOT yet in builds.json.
- Queue tools/harness/queues/save-matrix-recloud-slot-rerun5-1220.json (only sv-save-epvenue-pending-slot, gateBranch this lane, 7D6F lot must log `out`, logForbid `stays in: ... REFUSED frozen lot cancelled (save)`, regexCases for both). Dry run exit 2 only for the unregistered pin.
- Shipped: kCloudedEpVenueRecloud defaults ON (Instantiator.cs:914, all 105 builds true): rc5 must carry this fix, else a save during a pending EP-venue re-cloud leaves the venue lot loaded for the session (no data loss, the lot just stays in).
Next agent: (1) `node tools/builds.ts add game-copy/ts3fixes.package.savematrix-slot4-1220-ea169 --name ts3fixes.package.savematrix-slot4-1220-ea169 --commit <WIP commit>` ; (2) dry run exit 0; (3) optional repro step: value_check counter 9586 atLeast 1 is NOT deterministic (only when the save finds the job frozen), so it is a verdict check, not a gate; (4) fix-ledger row, docs/405 §10 note, PLAN.md line; (5) selftest-all (one at a time machine-wide, waitfor) + gate-check, commit, push, chain, autoshare, rc4-ea-handoff.md top line, PR #3 post, per the original brief.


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

## 12-20 rerun5 triage (HOLLOW, harness/repro)
- verdict.ts (TS3_REPO=C:/ts3wt/savematrix-slot4-1220, arg = queue name): sv-save-epvenue-pending-slot HOLLOW: `value_check kept2: change 0 (11 -> 11)`, plus `ep-venue recloud lot=0x7D6F001A00D62480 out` 0 lines.
- Fix worked: `cloudedborn: ep-venue recloud lot=0x7D6F001A00D62480 cut by the save, handed again after it`. The re-handed park (busy Sunday 9:00) then retried 19x (tied/route/situation refusals) and ended on its own final `stays in: recloud: recloud refused lot=0x7D6F001A00D62480: a Sim is on the lot`; AEE894380 (kept2 owner) only began after that, past the 240 s window.
- Repro: the fixed 130 s wait is now a log_match wait (600 s, progress = census lines of the park) for the park's answer before the slot tests. Queue rerun6: logRequire takes out or the lot's own refusal, requires the cut line; REFUSED frozen lot cancelled (save) stays forbidden. Dry run exit 0.
- Still to do (context cap): selftest-all under heavy-turn.lock (detached waiter, yield to armwait/privacyshoo), gate --base master, push dev, chain --after live tail, autoshare, PR #3 post.

## 12-21 rerun7 triage (HOLLOW, repro)
- verdict: `FAIL: hollow repro: no other job took the slot before 0x6C11001AEE894380 read its answer; value_check kept2: change 0 (17 -> 17)`. kept1 passed; the venue answered (`stays in: ... a Sim is on the lot`, after `cut by the save, handed again after it`).
- Cause: the second pass fed ~30 born lots (`born-second-pass recloud lot=... answer`) during the 600 s venue wait and re-clouded both round owners first (`born-second-pass recloud lot=0x6C11001AEE894380 answer recloud: recloud out`), so the round-2 owner job found the lot out (`ep-venue recloud lot=0x6C11001AEE894380 out`, no job, no slot race); the round competitors were appended behind the natural feed and never began in the owner's last step.
- Fix (repros.json only): the owners leave sCb2Feed before the wait; each round clears sCb2Feed and checks RcIsOut(owner) false (hollow otherwise). Queue save-matrix-recloud-slot-rerun8-1221.json (gateWaived, Rodney 12-21 test-only rule), dry run exit 0.
- Still to do: selftest-all result (log C:/ts3wt/_selftest-logs/scratch-slot4/selftest.txt), push dev, chain rerun8 (--after any running chain, autoshare), PR #3 comment.

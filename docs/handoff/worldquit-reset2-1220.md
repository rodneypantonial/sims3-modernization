# Handoff: worldquit-reset2-1220 (2026-12-20)

Branch bugfix/worldquit-reset2-1220 (from dev/bugfix/lotlimit-takeout-1220 @1a0828d4e), worktree C:\ts3wt\worldquit-reset2-1220 (has a game-copy junction: unlink it before any worktree removal).

## Verdict run 1 (clouding-worldquit-reset-1220, job worldquit-reset): hollow repro
- `recloud-poll`: "recloud: recloud refused lot=0x7D6F001A00D62480: festival window (markers=1 sub=kEP8_Festival)"; refused 6274 0->1, done 6273 0, handed 6272 1.
- Clock at the hand: Sunday 08:00 (new game start), inside the festival window (default 8-23, 1 h lead). The refusal is final in EvrStep (a==1), so no in-world retry exists.

## Done (committed)
- repros.json clouding-worldquit-reset-sv: `test_env {hour:0}` in the family picker (before the hand at live), `festival-state:any` gate (window=0 kick=0, hollow otherwise), recloud-poll now an until gate `^recloud: running recloud:0x...` (hollow when refused/ended). regexCases added and tested. fix-repro-check ok.
- Queue tools/harness/queues/clouding-worldquit-reset2-1220.json (gateBranch bugfix/lotlimit-takeout-1220, builds reused), dry run exit 0. fix-ledger row.

## Not done (context cap)
- selftest-all, gate-check, push (verify ls-remote), chain start (`TS3_PROPAGATE=0 node tools/harness/chain.ts start worldquit-reset2-1220 --after <tail> <full queue path>` from this worktree), autoshare (copy C:/ts3wt/_selftest-logs/chain-autoshare-gap2r4.ts to a unique folder), rc4-ea-handoff.md top line, PR #3 post.
- Overlap: bugfix/wqdiag-hook-1220 (queue clouding-worldquit-rerun1-1220) is the first-load fall-to-menu diag, not this reset test: no duplication.

## Unproven
- test_env/AddOneHour in the family picker (no live-mode gate on test_env, but never used before Play); if it throws, move the jump after Play with the speed paused.
- A pending festival notice (FestivalTNS) also refuses; festival-state does not show it; the new recloud-poll gate reports it as hollow.

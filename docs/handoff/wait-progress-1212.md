# Handoff: progress guards for the 1212b backlog (audit rule 22), 2026-12-12

Branch `bugfix/wait-progress-guards-1212` (worktree `.claude/worktrees/wait-progress-1212`), based on bd5323e43. Not merged.

Scope: 30 queues, 28 affected, 73 distinct repros, 189 waits, 37 distinct wait conditions. All 189 are guarded; the caps (`maxS`) are unchanged.
Rule 22 lines with the date after PROMOTE_AT: 86 in 28 queues before, 0 after [verified, `check()` of lint-repro.ts on all 30].

## Runner (tools/harness/repro-loop.ts, repro.ts)
- `until.progress {cmd, args?, path?, maxS}`: fails when neither the wait's own answer nor the signal moved for maxS. No answer restarts the clock.
  Host signals: `native_log {match}` (matching lines since the wait began), `saves_mark` (the two newest save folders). A bad entry fails the step.
- `sameMaxS`: no answer now restarts its clock too (more lenient for all existing users). `untilMet` (profile runs) now honours it; it refuses `progress`.

## Limits (measured = 21 days of repro logs, until met)
| Wait (count) | Signal | Limit s | Measured s |
|---|---|---|---|
| menu dialog (70) | game_state sub_state | 150 | 566 met, max 46 |
| re-cloud job (40), teleport gate result (3) | `recloud` log lines | 75 | whole job 536, max 147; the op's own quiet wait is 60 |
| save done (18) | saves_mark | 120 | 105 met, max 18 |
| CloudedBornLeft cap 120 (11) / 1200 (2) | `recloud` log lines / own value | 100 / 660 | 284 met, max 808; 660 = docs/370 sec. 210 |
| RecloudPending (8) | own value | 150 | 129 met, max 78 |
| live mode (6) | game_state sub_state | 150, 100 where the cap is 120 | max 74 |
| second pass (4) | own answer (feed count, lot) | 300 | 8 met, max 95 |
| born status (3) / checks 0 (1) | own answer | 75 / 200 | max 23 |
| spawn (2), tpgate pick (1) | own answer (skip reasons) | 90 | 0 / 3 |
| markworld (3) | own answer | 75 | 2 met, 0 |
| rhwork (1) | own sample count | 120 (6 samples) | none |
| liveness 2 sim days (2) | sim minutes | 180 | none |
| sim-time events: portal (2), hbsail (7), hbdock status out (1), rhplayer, rhnpc, NRaas held (2) | sim clock | 120 | portal 60 met, max 61; others none |

Weak: the sim-time events wait for EA or the live feed to act. Nothing shows "nearer"; the guard only catches a stopped clock. An event that never
comes still runs to maxS.
Gaps between `recloud` log lines were not measured (the log has no timestamps).

## Open
1. Mutants: 6 of 6 printed KILLED, but another run-mutants process started during the run, so this is no data (record deleted). Rerun
   `run-mutants.ts tools/harness/repro-loop.ts` with no other run alive before and after; then `git status` must be clean.
2. test-audit and dry-run per queue: only clouded-rabbithole-1211 had a dry run (rc 0). test-audit before/after comparison incomplete.
3. Other rules also become violations at the same date, see the V lines of `TS3_AUDIT_NOW_MS=1797307200000 node tools/harness/test-audit.ts <queue> --at start`
   (seen on the first 11 queues: lane-gate, clouded-group, rewind, smoke-stop, superseded). Not from this branch; they refuse a start as well.
4. `untilMet` has no `delta`: the world-liveness repros run as profiles, so `minutes_total atLeast 2880` is compared as an absolute value there [from code].
5. bugfix/lenovo-merge-mutants-1212 changes the same three files.

## Apply
Hold at a job boundary (`hold.ts on`, `hold.ts wait-job-end`), merge this branch into merge/integration-1212, rerun the audits and dry runs, `hold.ts off`.
It reaches master with the merge of merge/integration-1212. Before 2026-12-15 12:00 PHT.
Proof job first: `clouded-rabbithole-1211 --only sv-rh-on` (~45 min): menu, born fill, job, pending, rhplayer / rhnpc and rhwork guards. It has no save wait:
add one desimsave-fix-1211 job with a save. No `no progress` or `sameMaxS` FAIL may appear in a wait that would have been met.

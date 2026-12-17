# Handoff: RC lane C2, rc1219-saves (2026-12-17)

Branch `bugfix/rc1219-saves`, worktree `.claude/worktrees/rc1219-saves`, base `dev/integration/clouding-1216-main` a13e7c886f.
The first agent stopped at the context hook (about 111k). State: task 1 coded and its selftest pins written (WIP commit); tasks 2-7 open.
No counters reserved, no build, no builds.json entry, no queues, no PLAN line yet.

## Evidence (read with log-lines.ts, never raw)
- `node tools/harness/log-lines.ts --dir .claude/worktrees/clouding-1215-steam/probe-out/queue --job <job> --match '<re>' --max 40`
- Jobs in that dir: `sv-mbx-guid-1215-0306-ts3native`, `bp-savematrix-1215-steam` (the line is in `...-0233-matrix-ts3native.log`), `bp-vacation-saves-1215` (4 ScriptError xml files, the new one is `...09-11-52__9D24D586.xml`).
- Older chain dir `.claude/worktrees/clouded-save-fix-steam-1214/probe-out/queue`: `sv-mbx-npchome-1730-ts3native`, `sv-workday-resave-on-1655-ts3native` (+ its ScriptError xml), `sv-mbx-guid-1646`. A `triage-pack-...-sv-mbx-npchome-1730.md` exists there.

## Task 1, `lot-limit: queued-take-out lot=0x0 ms~193000` (FIXED in code, [verified] by reading the code and the log order)
Root cause: `RcStep` (CloudedRecloud.cs) measures the 60 s "in flight" retry window as `CbNowUs() - sRcNpcT0`. Only the harness begin
and the trigger begin (`RtStart`) reset `sRcNpcT0`. Two other job owners start `sRcJob` without it: the ep-venue re-cloud queue
(`CloudedBorn.cs` docs/405 §10, `sRcJob = sEvrJob = ...`) and the save-complete queue (`CloudedSaveAll.cs`). So the first
"in flight" answer of their job saw a stale clock (0, i.e. time since the first CbNowUs: 155-208 s) and was refused at once with the
never-allowed limit line. The lot was `sRtPending`, which is 0 for every non-trigger job. Log proof: in sv-mbx-guid-1215 and
sv-mbx-npchome the two limit lines come right after `cloudedborn: ep-venue recloud queued=1` and before the first harness `recloud begun`.
Fix: `RcBegin(job)` in CloudedRecloud.cs resets the clock and retry state; all four owners call it. The limit line names the job's
lot via new `RecloudCore.JobLot(op)`. Tests: RecloudTest.cs JobLot checks, 4 core mutants in run.ts MUTATIONS, W2 text pins for the
4 call sites, and a check that no file starts a `recloud:` job outside RcBegin. Next agent: confirm `node tools/selftest/recloud/run.ts`
is green (first run was in flight at the stop), record the mutant result with gate-check `--record-mutation`.

## Task 5, npchome regex (open)
Emitter `CloudedSaveLoad.cs:656` answers `npc-digest marked homes N` for `npc-digest-mark`, and `...homes N equal N differs 0` for
the check; repros.json steps (lines ~272069, ~272500, ~347904) match those. So the regex matches the code; the FAIL means the mark step
got the check line. Check in the npchome probe log which step's reply was the check line (step order or a reflect_call reply read from
a stale ring line) before changing any regex. If the harness reads the last DiagLine, that is the fault, not the regex.

## Tasks 2, 3, 4, 6, 7 (open, not started)
See the brief: 2 Lenovo EA rc=-24 log via dev PR #3 comment 7686672038; 3 sv-workday-resave-on rc=-21 objects=3 vs 2 (check with
travelhome `cloudedborn: differs ... rc=-21` row); 4 bp-vacation-saves new ScriptError; 6 OwnWait.Sleep pending path
(`SleepQueue597b.cs` ~253-263); 7 PR #1155 import (other lane handoff says valid separate fix; check `CbWorldLoaded` runs on every load).

## Still to do for the gate
Reserve counters only if a new one is added (task 1 adds none). builds.json `managed.rc1219-saves-1217`, docs entry (static review,
pre-mortem), PLAN line, queues rc1219-C-mbxguid (EA), rc1219-C-workday, rc1219-C-bpvacsave with version read-back + regexCases +
est. minutes, dry-run, selftest-all, gate-check, push to dev.

## Pass 2 (2026-12-17)
- Task 1 selftest green (recloud run.ts rc=0, 41 wiring pins + 49 pinned, RecloudCore mutants killed 3, survived 0; JobLot comma mutant equivalent, removed).
- bp-savematrix ms=155287 line: queue `clouding-1215-steam`, job `bp-savematrix-1215-steam` (matrix-ts3native.log); [verified] the limit line follows a `recloud begun` of the same job, so a second job owner (ep-venue or save-complete queue) started after it; the RcBegin fix covers both. Not further split without raw logs.
- Task 5 FIXED [verified]: npchome ts3native.log holds only `npc-digest homes 24 equal 24 differs 0`. The mark path returned its line to the step reply without `DiagLine`, so the log-count regex `npc-digest marked homes [1-9][0-9]*$` never matched. Fix: `DiagLine(mk)` in `CslNpcDigest` mark (CloudedSaveLoad.cs); pin in recloud run.ts. No regex change (regexCases already exist in the queues).
- Task 6: `OwnWait*` code is not on this base (only on other branches), so nothing to fix here; fold first.
- Tasks 2, 3, 4, 7: not started (need Lenovo EA log from dev PR #3, travelhome/sv-workday evidence, ScriptError xml, PR #1155 diff).
- Still open for the gate: build + builds.json `managed.rc1219-saves-1217`, docs entry, PLAN line, 3 queues, selftest-all, gate-check, queue dry-run.

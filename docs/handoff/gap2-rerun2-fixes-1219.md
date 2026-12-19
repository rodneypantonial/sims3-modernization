# Handoff: gap2 rerun2 fixes (12-19, EA 1.69)

Branch `bugfix/gap2-rerun2-fixes-1219`, worktree `C:\ts3wt\gap2-rerun2-fixes-1219`.
Base dev `bugfix/gapb2-recskip-homesat-1219` 17bfc6d90 (has FpIdle fix e271d3961) + merge of
`test/clouding-gap2-rerun-1219` 89e78070b (66462217a). Triage done, fixes NOT written yet (agent hit its context cap).

## Triage (chain clouding-gap2-rerun-1219, logs in C:\ts3wt\clouding-gap2-rerun-1219\probe-out\queue)
- **gap2-destroy-gate: hollow repro (not a job-order leak).** Same session, second world load:
  release-default kCloudedEpVenueRecloud re-clouds Central Park 0x7D6F001A00D62480 at Play and keeps retrying
  (`recloud refused lot=0x7D6F001A00D62480: route cancel in flight 1/4/7 (retry)`, ts3native.log 2998-3449),
  so the single re-cloud slot is held; the repro's `recloud_free recloud:0x6C11001B8B52BB30` gets
  `recloud: REFUSED busy with recloud:0x7D6F001A00D62480` (job log l.36). Fresh game per job; the first load's
  ep-venue recloud (l.2371) is the same job. Fix: repro waits for / frees the slot (or test switch off for
  ep-venue recloud in this job, e.g. iniBase/test-switch), then recloud_free.
- **gap2-festival: hollow repro.** `festival-state: ... Central Park ... kick=1 window=0` at hour 0, then
  `recloud: recloud refused lot=0x7D6F001A00D62480: festival notice pending (markers=1 sub=kEP8_Festival)`
  (job log l.31-34). The repro must let the festival notice fire/clear (advance past the kick hour or force
  the notice) before recloud-kind:festival. Check against clouded-festival-followups-1209 steps.
- **gap2-claims-tied: likely our bug, already fixed.** Build ts3fixes clouding-gap2-rerun-1219-ea169 is built from
  89e78070b, which contains 401741db5 but NOT e271d3961 (`git merge-base --is-ancestor` checked) = live
  IdleHook without FpIdle(me): far Sims never parked -> `far repro check: WRONG: Fiona McIrish body True, lot loaded Tr...`.
  Still to confirm in gap2-claims-tied.log / -1509-ts3native.log: `farsim: hour ... goFar=0` lines.

## Remaining steps
1. Fix repros.json entries clouded-destroy-gate-run-sv and clouded-festival-sv (print only those entries).
   PR #3 7869347351 audit: check mustMatch on adjacent JSON fields and logRequire/logForbid text vs source log text
   for these three repros/jobs.
2. Mod code changed by the merge (CloudedRecloud.cs RcRandom, CloudedSaveGuard.cs): build ts3fixes
   `gap2-rerun2-1219-ea169` (EA 1.69 refs), register in builds.json (note naming lane), agent package stays
   `ts3agent.package.clouding-gap2-rerun-1219-ea169` unless mods/ts3agent changes.
3. Queue `tools/harness/queues/clouding-gap2-rerun2-1219.json` = the 3 failed jobs of clouding-gap2-rerun-1219.json,
   fixesPackage repinned, regexCases for new regexes, `node tools/harness/queue.ts <file> --dry-run` exit 0.
4. fix-ledger, docs/405 pre-mortem + static review section, PLAN.md resume line.
5. selftest-all --base 75a37317a, gate same base, chain --after the newest chain (gapb2-rerun), autoshare, PR #3 verdict.

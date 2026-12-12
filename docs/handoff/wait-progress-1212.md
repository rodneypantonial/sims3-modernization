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

## Review round 2 (2026-12-12 ~17:00 PHT), supersedes the rows above where they differ
Not ready to apply: no valid mutant run, no after-audit of all 30 queues, no dry runs on this head.

- Found and fixed: the 54 `native_log` guards matched `^ts3fixes: recloud ` and so missed every `recloud: ...` line (slicing, frozen F steps). They now
  match `^ts3fixes: recloud`. A sliced drop logs nothing between its first and last slice (RcSliceTick, from code); jobs of 133 and 147 s were met on a
  726-object lot (1207r2 builds), so 75 s could fail a good wait under the 120-180 s caps. The limit is now cap - 5 s, at most 150 s; born fill stays 100 s.
- Restart of the `sameMaxS` clock: cannot pass `maxS` (its clock t0 is separate and checked each poll, repro.ts and untilMet); stallGuard still runs in repro.ts.
  All 131 older users poll CloudedBornLeft (limits 660, 300, 120). [verified in code]
- rhwork: the sample count rises on every poll (CloudedRabbitHoleLive.cs:553), so 120 s is generous, but the guard hardly ever fires. Sim-time waits: a pause
  over 120 s fails them. Limits still to prove live: sim-time events except portal, the two liveness waits, the re-cloud limits above.
- Merge of 694d32ec7: resolved on `bugfix/wait-progress-merge-wip-1212` (6aab2f8c7), kept off this branch. It brings the whole pipeline-guards batch, and
  `builds.ts --self-check` is red there: 822 set builds since 2026-11-28 have no lineage (367 derivable, 455 not). Run the mutants from that branch
  after merging this one into it, or wait until integration takes master.
- Liveness (open point 4) confirmed: `untilMet` calls condMet without `delta`; the Baseline-BP logs seen show minutes_total ~20350-20870, so `atLeast 2880` is met on
  the first poll. Only world-liveness-bp and world-liveness-party-bp use delta. The run goes on to its profile cap (12 or 45 min), so data is still logged, but
  nothing proves 2 sim days. No liveness run was found: no livecensus hour/end line in probe-out/queue, docs/1002 says NOT run.
- bugfix/lenovo-merge-mutants-1212: real conflicts in repro.ts and repros.json among ~40 files (it carries the Lenovo EA merge). repro-loop.ts merges
  by itself. Merge it after this branch: repros.json by id, repro.ts keep both sides.

### Refusals from 2026-12-15 12:00 PHT, besides rule 22 (audit-start-1212b.txt, integration branch, 30 of 30 queues rc 0, no V line for them today)
| Rule | Queues | Right? | Fix, estimate |
|---|---|---|---|
| clouded-group | 15 | right | snapshot-worlds.ts per queue, dry-run: ~45 min |
| rewind | 11 | right for correctness queues; timing queues not checked one by one | `"rewind": "auto"` or false with a reason: ~20 min |
| lane-gate | 7 (28 lines) | right: the 1212b set is registered on the integration branch only | gateBranch plus a gate stamp, or merge to master: ~10 min edits, gate run apart |
| smoke-stop | 1, direct-sim-save-1211 | right | `"stopQueueOnFail": true` on bp-dsave-smoke: ~2 min |
| superseded | 1, clouded-hbsail-live-1211 | looks like a rule bug [inferred]: integration-1212b-on is a variant of the same set | let the rule skip variants of the set: ~15 min |
wait-progress: 84 lines in 28 queues there. After: only clouded-rabbithole-1211 was audited on this head (0 wait-progress; rewind and clouded-group remain).

## Audit refusals, build round 3 (2026-12-12), supersedes the refusal table and open point 4 above
Stopped at the context limit: rewind and clouded-group are NOT built, only analysed.

| Fix | State |
|---|---|
| `delta` in profile runs | 61159031a. `untilAll()` in repro-loop.ts, used by untilMet and both until loops of repro.ts. Only world-liveness-bp and -party-bp use delta. Two new mutants, not run |
| superseded | 7356e2eef. Rule bug confirmed: -on and the plain set share srcDigest, the plain one was built 12 s later. Two new mutants in audit/pins.ts, not run |
| smoke-stop | direct-sim-save-1211: job-level stopQueueOnFail on bp-dsave-smoke |
| rewind (11 queues) | open |
| clouded-group (15 queues) | open |

delta: 2 sim days take about 5 min at ultra (~11 sim minutes per s in other logs), so the 12 min window is long enough [inferred, not run
on these repros]. An until cut by the window end now logs "until NOT met: the window ended"; it is not a FAIL.

Facts for the two open fixes [from code unless marked]:
- None of the 11 rewind queues is a timing queue by its own note (clouded-query-ls and clouding-apex-ls say CORRECTNESS ONLY, the liveness ones a
  ratio gate). `"rewind": "auto"` fits all of them, with one open question: in world-liveness-abba/-s4 the second ON arm would start from a rewind of
  the first, the same start state. Decide whether the repeats may share a start state before setting auto there.
- queue.ts accepts only "auto" or "off" at queue level; `"rewind": false`, which the rule text offers, makes it throw. The opt-out is "off" plus
  `rewindReason`. The rule does not ask a reason for "off" (hole, not fixed: it would flag more queues).
- carrysave-a/-b/-e have "rewind": "off" without a stated reason. Every job there has a load_save step, so rewindBlock keeps it cold and in place:
  auto changes neither order nor start. carrysave-b is not independent (b2 and b3 load the save of b1): no independentJobs there,
  although snapshot-worlds.ts --out would add it.
- movieset-diag: two of three jobs have a job-level rewind false, the third then has no partner; auto changes nothing.
- clouded-query-ls: queue-level stopQueueOnFail true stays (the tool does not add independentJobs then).
- snapshot-worlds.ts --out rewrites the file with 1-space indent. The queue files are CRLF with their own layout: set the keys by hand and
  check that the parsed JSON equals the tool's output, to keep merges with the integration branch small.
- Reordering by rewindGroupBySave can change run order: 1208v-rerun1, careers-settle-rerun2. Note it per queue after the dry run.

Also seen: `repro.ts list` throws on a repro without `save` (line 45), before this branch's change. Not fixed.

### For the verification agent
Run mutants with run-mutants.ts of 694d32ec7 only: tools/harness/repro-loop.ts (8) and tools/harness/audit/pins.ts (7, check
`node tools/harness/test-audit.ts --self-check`). Then the 30 audits with TS3_AUDIT_NOW_MS=1797307200000 and the dry runs, after the two open fixes.

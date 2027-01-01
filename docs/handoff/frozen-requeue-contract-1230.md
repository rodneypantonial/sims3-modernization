# Frozen requeue: the lot must go out (branch bugfix/frozen-requeue-contract-1230)

Done:
- Born second pass requeues every `(retry)` answer, cap kWalkRetries per lot over all reasons; a drop logs `born-second-pass drop lot= tries= why=`. No new switch (follow-up of the requeue under the born second pass). savecomplete selftest PASS, mutants 17/17.
- Sim check budget starts after RtScan (commit check, route-cancel check, visitor clear). Nothing bounds the scan: a check costs scan time plus at most 8 ms; read `scan-ms=` in the run. The commit check logs `recloud: sim-check over lot= asked= of= scan-ms=`.
- Test: queue tools/harness/queues/clouded-frozen-requeue-contract-1230.json requires `recloud out`, forbids the drop line; repros.json and tools/selftest/frozenrequeue updated, selftest ok. No HOLLOW refusal kept: only "no timeout" is HOLLOW.

Cause [verified in code]: the retry went through the commit check `RtNpcHold(lot)` after the sliced walk (CloudedRecloud.cs:1822), which started the 8 ms before RtScan. RtNcCancelNow (the line in the triage) is the trigger pre-check, same shape, not on the feed's path [inferred from the call path]. Scan time never measured: if the walk alone exceeds 8 ms, every retry still fails [inferred]; the new line shows it.

Save [verified in code]: a queued retry is a live loaded lot, saved as such; SecondFeedDue holds the feed while a save runs; a running freeze is cancelled with `save` and requeued (counts one try). Shape check in savecomplete/run.ts.

Done since: 10 s wait per requeued lot (other candidates first), build `ts3fixes.package.frozen-requeue-contract-1230`, doc 416, gate and chain. State: docs/416 last section.

Open: queue not run. Born-lot mark-list bug untouched (bugfix/stereo-keep-1229).

## r2 (2026-12-30, branch `bugfix/frozen-requeue-contract-r2-1230`)

Master 6465db8bd5 merged in (road-ask fix f29f7f5d00, SimNoTexture e33f6c2e92). Builds `*.frozen-requeue-contract-r2-1230` and queue `clouded-frozen-requeue-contract-r2-1230` replace the 1230 ones above. NOT RUN, needs fold.

Run 1 of clouded-frozen-requeue-contract-r2-1230 did not start the game: queue.ts refused, the asi row in builds.json had no `commit`. Fixed on `bugfix/frozen-requeue-asi-commit-1230` (commit 23c24ddc added; queue gateBranch moved). No product result yet.

## r5 (12-31): quiet-town precondition, branch bugfix/frozen-requeue-quiet-town-1231 (from 22e906ad31)

- r4 harness fault: passing Sims' planned routes used up tries 2 and 3. 3-try cap unchanged (product behaviour).
- Agent: `autonomy {sim:"all", enabled:false}` (reports `count`; `enabled:true` gives back ours), new `routing_now`. Counter rule: `AutonomyCore`, selftest `tools/selftest/autonomyall`.
- Repro: all autonomy off before settle and again after page-in; freeze armed only when `routing_now` count is 0 (no Sim walking, no vehicle driving), 300 s, else HOLLOW. Sims spawned after the freeze can still cross.
- Build `ts3agent.package.frozen-requeue-quiet-town-1231`; queue `clouded-frozen-requeue-contract-r5-1231` (one job). NOT RUN.
- Known cause `passing-sim-uses-requeue-tries` added (cases built from the code's line format, not copied from the r4 log).
- Dry run 0. test-audit `--at gate`: exit 2, `V save-matrix` (branch diff vs master touches CloudedSaveAll.cs / DesimSave.cs), `P flake`. No gate, no selftest-all yet.
- Save matrix: "not this change" is true of the r5 test part only. The requeue fix itself edits CloudedSaveAll.cs (df1aa7102c, 6625b5c19d, 2e0df2881a: requeue helpers only); the DesimSave.cs changes are carried from other lanes. Before the fold, a saveMatrix job on this branch's builds is needed (`tools/harness/audit/lint-save.ts` rule 25, gate only). If that job fails or aborts, autonomy stays off in the running game, so never save by hand in a game it left open.
- Save matrix queue `tools/harness/queues/clouding-savematrix-frozen-requeue-quiet-town-1231.json`: the 1229 matrix (smoke reload case, then all cases + `--travel`, BP) on the r5 builds, version read-back 0.36.377-v037into. NOT RUN; run before the fold. About 55 min (10 + 45, estimates, not measured; limits 40 + 120). It forces no frozen timeout. `test-audit --at gate` with this queue: exit 0, `P flake` only (a proposal, does not block). Open: a save matrix of another set crashed in Build mode; this branch's save-matrix.ts also lacks the stricter census checks added on other lanes on 12-31.

- 2027-01-01: queues r2, r3, r4 moved to `tools/harness/queues/archive/` (superseded by r5; the lane gate failed on them with `V superseded`). `tools/selftest/frozenrequeue/run.ts` now reads r5.

## r6 (01-01): branch head after bfed180859

- r5 job ended HOLLOW at the quiet-town step: Matilda Smart, Odine Perry and a LightweightTaxi still had routes after 300 s [verified: probe log]; that they are one stuck taxi ride is inferred.
- `routing_now {reset:true}` resets every router; the repro polls with it. Build `ts3agent.package.frozen-requeue-quiet-town-0101`, queue `clouded-frozen-requeue-contract-r6-0101` (dry run 0). NOT RUN, no gate or selftest-all on this head yet; whether the reset empties the list is not measured. Gate pass (01-01): the job now needs three zero readings over 10 s (two plain `routing_now` steps after the poll), else HOLLOW. Open for rule review: the reset also covers household Sims (test save only, nothing saved).

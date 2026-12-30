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

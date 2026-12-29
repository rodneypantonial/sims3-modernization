# Frozen requeue: the lot must go out (branch bugfix/frozen-requeue-contract-1230)

Done:
- Born second pass requeues every `(retry)` answer, cap kWalkRetries per lot over all reasons; a drop logs `born-second-pass drop lot= tries= why=`. No new switch (follow-up of the requeue under the born second pass). savecomplete selftest PASS, mutants 17/17.
- Sim check budget starts after RtScan (commit check, route-cancel check, visitor clear). Worst case per check +scan time, at most 8 ms. The commit check logs `recloud: sim-check over lot= asked= of= scan-ms=`.
- Test: queue tools/harness/queues/clouded-frozen-requeue-contract-1230.json requires `recloud out`, forbids the drop line; repros.json and tools/selftest/frozenrequeue updated, selftest ok. No HOLLOW refusal kept: only "no timeout" is HOLLOW.

Cause [verified in code]: the retry went through the commit check `RtNpcHold(lot)` after the sliced walk (CloudedRecloud.cs:1822), which started the 8 ms before RtScan. RtNcCancelNow (the line in the triage) is the trigger pre-check, same shape, not on the feed's path [inferred from the call path]. Scan time never measured: if the walk alone exceeds 8 ms, every retry still fails [inferred]; the new line shows it.

Save [verified in code]: a queued retry is a live loaded lot, saved as such; SecondFeedDue holds the feed while a save runs; a running freeze is cancelled with `save` and requeued (counts one try). Shape check in savecomplete/run.ts.

Left to do, in order:
1. Build ts3fixes (tools/setup/build-fixes.ts), copy to game-copy/ts3fixes.package.frozen-requeue-contract-1230, register with tools/builds.ts, lineage clouded-lot-visitors (check that register's repin does not touch the running save matrix).
2. node tools/selftest-all.ts; doc (static review, pre-mortem), PLAN.md, fix ledger; queue dry-run.
3. gate-check --branch (main checkout's tool), push, ts3-rule-reviewer on 6625b5c19d and b39996553d.
4. Chain: TS3_PROPAGATE=0 chain.ts start <name> --after farwalk-force-1229-rerun1, or quit-sim-reset-proof-rerun2-1230 if started; check nothing else waits on it.

Open: retries run back to back when the lot is the only candidate, so a Sim standing on it can use all 3 in seconds. Born-lot mark-list bug untouched (bugfix/stereo-keep-1229).

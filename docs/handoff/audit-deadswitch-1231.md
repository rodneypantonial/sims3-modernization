# audit-deadswitch-1231 handoff

Done: test-audit rule 481 `dead-switch`; self-checks pass. Not pushed, not gate-checked.
selftest-all (incremental, head bd71f464e7): 695 PASS, 4 FAIL (builds.ts, cloudedpreload, frozenpageout, reprostep; this branch changes none of their inputs, not run on base), 1 UNLISTED left (tools/harness/final-repin-1231.js).
Left: error for a logRequire / logForbid key `^<managed line>` without the `ts3fixes: ` prefix; warning when timeoutMin < sum of the repro's until.maxS + waitS.

## Second pass (head before this commit 2380ea9c3a)

Done: recloud-auto reads repro steps, offOnPurpose.cloudedrecloudauto keeps it off (helper, queue.ts, dead-switch); rule 481 message names both ways out;
queue.ts --self-check (line moved to clouded-sliced-ops.inl), cloudedpreload, reprostep, builds.ts self-checks pass.
frozenpageout not touched: O1-a pin is stale (source has `!StRcKeepLot(lot)`), already updated on merge/clouding-import2-1231.

Left:
- New rule for unmatched `^` keys. audit/regex-freshness.ts `regex-anchor` exists; gap: managed `"recloud: ..."` literals count as line starts although
  ts3native writes them as `ts3fixes: <line>` (userdiag.cpp:743-831). Decide per logger which literals get the prefix.
- Warning when timeoutMin < sum of waitS + timeoutS + until.maxS (loops counted); queue.ts fixedStepMin only covers profile.repro fixed waits.
- Mutants of recloud-auto.ts and audit/dead-switch.ts: run-mutants.ts refuses without TS3_SELFTEST_FULL=1 (merger only). Markers are in, never run.
- Untracked nothing; scratch files are in /tmp/audit-deadswitch-1231.

## Third pass
Both open rules are done: regex-anchor extended (audit/regex-freshness.ts), new audit/time-limit.ts. Hits (136 queues): anchor 9 violations, 292 warns; time-limit 0 violations, 299 warns (100 of them matrix skip lines). List: _selftest-logs/audit-rules2-1231-hits.txt.
Left: anchor warns are mostly "diag" 139, "sync" 46, "release" 42, "host" 42 (no format string found; not looked into, maybe noise worth an allow list). Self-checks of time-limit, regex-freshness, dead-switch, recloud-auto, queue.ts, test-audit: exit 0.

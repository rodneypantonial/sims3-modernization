# Queue unseen-bands-1122 2026-11-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/unseen-bands-1122-2026-11-22.jsonl`.

## 2026-11-22T05:45 UTC, build bd13321c1, jobs bp-bands-smoke, bp-bands, ip-bands, sv-bands

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-bands-smoke | 05:45 (13:45) | 4.5 | PASS | PASS: profile 2 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: owchain_alarms 0->1, owspread_types_run 0->20, stuckcheckasync_queued 0->37, stuckcheckasync_run 0->37, etspread_passes 0->1, stuckcheck_noplan 0->24, stuckcheck_notstuck 0->5, stuckcheck_rearmed 0->6, stuckcheck_reset 0->2<br>PASS: repro events fired<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 0 | 1786.5/1695.8/1711.9 -> 1936.1/1830.4/1699.7 | - | timing: invalid (job VOID: runInvalid: noisy machine (others 34.5% of game CPUs); noise high); build: asi 9194251ec5d3 ts3native.asi.unseen-distance-probe-1122 ts3native 0.36.299-uband1 (log ok); ts3fixes tuning e267e4a28d61 ts3fixes.package.unseen-distance-probe-1122 (expected game-copy/ts3fixes.package.unseen-distance-probe-1122); noise: high (other apps 33.1% of game CPUs) [cut: full row in the jsonl]<br>sim ms/s 176.1; p99 66 ms, p99.9 112, max 146, >=300 0, >=1000 0 (0.6 min) |

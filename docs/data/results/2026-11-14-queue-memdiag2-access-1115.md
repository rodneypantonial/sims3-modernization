# Queue memdiag2-access-1115 2026-11-14

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/memdiag2-access-1115-2026-11-14.jsonl`.

## 2026-11-14T23:11 UTC, build 5e853290, jobs bp-memdiag2-access

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-memdiag2-access | 23:11 (07:11) | 13.9 | **FAIL** | PASS: profile 10 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: owchain_alarms 0->4, owspread_types_run 0->80, stuckcheckasync_queued 0->262, stuckcheckasync_run 0->262, etspread_passes 0->1, stuckcheck_noplan 0->199, stuckcheck_notstuck 0->28, stuckcheck_rearmed 0->35, stuckcheck_reset 0->10<br>FAIL: events not fired: log /^diag: memaccess #\d+ load win=\d+ rc get=\d+ hit=[\d.]+ miss=\d+  | 0 | 2202.8/1878.6/1552.6 -> 2328.9/2084/1312 | - | timing: invalid (job FAIL: FAIL: events not fired: log /^diag: memaccess #\d+ load win=\d+ rc get=\d+ hit=[\d.]+ miss=\d+ keys=\d+ anim get=\d+ .* ; noise medium; heavy tool samplers); build: asi c0cb6d2bb70e ts3native.asi.memdiag2-1115 ts3native 0.36.257-memdiag2 (log ok); ts3fixes tuning 0373884c6b0f ts3fixes.package.rc1111e/ts3fixes.package.rel0211b/ts3fixes.package.replanlog-1114 (expected gam |

Stopped: bp-memdiag2-access failed (stopQueueOnFail): FAIL: events not fired: log /^diag: memaccess #\d+ load win=\d+ rc get=\d+ hit=[\d.]+ miss=\d+ keys=\d+ anim get=\d+ .* rd n=\d+ MB=[\d.]+ rawMB=[\d.]+ maxMB=[\d.]+ flyMaxMB=[\d.]+ big=\d+ ms=\d+ main.

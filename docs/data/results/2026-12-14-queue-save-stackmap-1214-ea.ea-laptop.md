# Queue save-stackmap-1214-ea 2026-12-14

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/save-stackmap-1214-ea-2026-12-14.jsonl`.

Machine: ea-laptop

## 2026-12-14T19:05 UTC, build 7fff24382, jobs ssm-make-off-ea, ssm-load-off-removed-ea, ssm-make-van-ea, ssm-load-van-ea, ssm-load-off-kept-ea, ssm-make-on-ea, ssm-load-on-removed-ea, ssm-load-on-kept-ea

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note | machine |
|---|---|---|---|---|---|---|---|---|---|
| ssm-make-off-ea | 19:05 (03:05) | 5.5 | **FAIL** | FAIL: hollow repro: no usable point drawn on @household.LotHome (24 draws, first error: no overload of Sims3.Gameplay.Core.Lot.GetRandomPosition takes 3 convertible argument(s))<br>FAIL: events not fired: log /savestackdump: #\d+ .*(?:static/instance) Ts3Fixes\.\S+::/ 0 lines (want >= 8)<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 1 | 2067.5/1748.8/1724.6 -> 2078.5/1783.6/1715.9 | - | timing: invalid (job FAIL: FAIL: hollow repro: no usable point drawn on @household.LotHome (24 draws, first error: no overload of Sims3.Gameplay.Co; noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 5308923c5fcf ts3native-ea169.asi.earc-v035-1212/ts3native-ea169.asi.earc-v035-1213/ts3native-ea169.asi.earc-v035-1213b ts3native 0.36.350-v035rc1 (log ok) [cut: full row in the jsonl] | ea-laptop |

Stopped: ssm-make-off-ea failed (stopQueueOnFail): FAIL: hollow repro: no usable point drawn on @household.LotHome (24 draws, first error: no overload of Sims3.Gameplay.Core.Lot.GetRandomPosition takes 3 convertible argument(s)) | FAIL: events not fired: log /savestackdump: #\d+ .*(?:static|instance) Ts3Fixes\.\S+::/ 0 lines (want >= 8).

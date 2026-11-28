# Queue atlas-pan-stall-1128 2026-11-28

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/atlas-pan-stall-1128-2026-11-28.jsonl`.

## 2026-11-28T05:26 UTC, build 32c540701, jobs pan-stitched-stall

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| pan-stitched-stall | 05:26 (13:26) | 6.4 | **FAIL** | PASS: profile 4 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: etspread_passes 0->1; ts3fixes stuckcheckasync: not reached (easpread_lots_passes rose 0: the 3 AM venue cleanup had not armed the stuck checks yet)<br>FAIL: self check: ts3fixes overwatchchain on but owchain_alarms+owspread_types_run rose 0 although sim time 00:00+1611 min covered 03:00: fix idle, run void [cut: full row in the jsonl] | 0 | 1459.6/1312.9/1543.4 -> 2204.2/2118.6/1375 | lotAdds +16895, lotAddUs +35275, lotAddObjs +3784586, lotAddMaxObjs +575, pumpCalls +15184, pumpUs +88070, pumpMaxUs +1065, pumpLotPasses +74, pumpMaxLots +3, lotScoreCalls +2917, lotScoreUs +334875, lotScoreMaxUs +2310 | timing: invalid (job VOID: FAIL: self check: ts3fixes overwatchchain on but owchain_alarms+owspread_types_run rose 0 although sim time 00:00+1611 m; noise high; heavy tool taskstall); build: asi 01f6a20d5ab5 ts3native.asi.m1126c ts3native 0.36.307-m1126c (log ok); ts3fixes tuning b6584d9dc058 ts3fixes.package.m1126c (expected game-copy/ts3fixes.package.m1126c) [cut: full row in the jsonl]<br>sim ms/s 374.1; p99 195 ms, p99.9 4755, max 4877, >=300 15, >=1000 15 (0.3 min) |

Stopped: pan-stitched-stall failed (stopQueueOnFail): FAIL: self check: ts3fixes overwatchchain on but owchain_alarms+owspread_types_run rose 0 although sim time 00:00+1611 min covered 03:00: fix idle, run void.

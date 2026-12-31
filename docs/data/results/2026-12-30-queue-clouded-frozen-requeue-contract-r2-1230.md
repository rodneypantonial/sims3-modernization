# Queue clouded-frozen-requeue-contract-r2-1230 2026-12-30

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clouded-frozen-requeue-contract-r2-1230-2026-12-30.jsonl`.

## 2026-12-30T06:58 UTC, build 4685bfb936, jobs clouded-frozen-requeue-bp-rerun2-1230

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|

## 2026-12-30T10:44 UTC, build 06e430fb75, jobs clouded-frozen-requeue-bp-rerun2-1230

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| clouded-frozen-requeue-bp-rerun2-1230 | 10:51 (18:51) | 3.7 | PASS | clouded-frozen-requeue-bp: PASS: steps done (no watch) (expected: lot 0xF59000345CBEAE40: cancel (frozen-timeout), requeue, then recloud out within the requeue cap; a drop FAILs with its reason; no timeout on it = HOLLOW)<br>PASS: repro events fired<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 0 | 1837.6/1760.5/1774.5 -> 1895.9/1815.4/1758.5 | - | timing: invalid (noise high; correctness-only tool ProbeSnap.CallSites); build: asi 040bda343a27 ts3native.asi.frozen-requeue-contract-r2-1230/ts3native.asi.frozen-requeue-asi-commit-1230 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
